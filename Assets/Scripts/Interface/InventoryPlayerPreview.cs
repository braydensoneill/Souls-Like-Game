using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BON
{
    // Independent render-only rig: never clone gameplay scripts, colliders or audio.
    public class InventoryPlayerPreview : MonoBehaviour, IDragHandler, IScrollHandler
    {
        private PlayerInventory inventory;
        private Transform stage;
        private Transform model;
        private Transform itemRoot;
        private Light itemLight;
        private Item displayedItem;
        private Graphic fallback;
        private Camera previewCamera;
        private RenderTexture texture;
        private readonly Dictionary<Camera, int> cameraMasks = new Dictionary<Camera, int>();
        private float yaw;
        private float zoom = 1f;
        private float fittedSize = 1f;
        private float fittedCenter = 1f;
        public float ZoomFactor => zoom;
        private bool dirty;
        private int refreshAfterFrame;
        // Reserved in TagManager; never reuse this layer for world geometry.
        private int PreviewLayer => LayerMask.NameToLayer("InventoryPreview");

        public void Initialize(PlayerInventory source)
        {
            inventory = source;
            texture = new RenderTexture(800, 900, 24, RenderTextureFormat.ARGB32) { name = "Inventory portrait" };
            texture.Create();
            GetComponent<RawImage>().texture = texture;
            stage = new GameObject("Inventory preview stage").transform;
            stage.position = new Vector3(10000, 10000, 10000);
            stage.gameObject.hideFlags = HideFlags.DontSave;
            previewCamera = new GameObject("Portrait camera", typeof(Camera)).GetComponent<Camera>();
            previewCamera.transform.SetParent(stage, false);
            previewCamera.enabled = false;
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = Color.clear;
            previewCamera.cullingMask = 1 << PreviewLayer;
            previewCamera.targetTexture = texture;
            previewCamera.orthographic = true;
            previewCamera.nearClipPlane = 0.01f;
            previewCamera.farClipPlane = 30;
            previewCamera.allowHDR = false;
            AddLight(new Vector3(2, 4, 4), new Color(1f, 0.94f, 0.85f), 0.7f);
            AddLight(new Vector3(-3, 2, -2), new Color(0.72f, 0.84f, 1f), 0.5f);
            itemLight = new GameObject("Item key light", typeof(Light)).GetComponent<Light>();
            itemLight.enabled = false;
            itemLight.transform.SetParent(stage, false);
            itemLight.transform.localRotation = Quaternion.Euler(35, -30, 0);
            itemLight.type = LightType.Directional;
            itemLight.cullingMask = 1 << PreviewLayer;
            itemLight.intensity = 1.25f;
            stage.gameObject.SetActive(isActiveAndEnabled);
            RefreshEquipment();
        }

        private void AddLight(Vector3 position, Color color, float intensity)
        {
            var light = new GameObject("Portrait light", typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(stage, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.range = 12;
            light.intensity = intensity;
            light.color = color;
            light.cullingMask = 1 << PreviewLayer;
            light.shadows = LightShadows.None;
        }

        public void RefreshEquipment() { dirty = true; refreshAfterFrame = Time.frameCount + 1; }

        public void ShowItem(Item item)
        {
            if (displayedItem == item) return;
            displayedItem = item;
            if (itemRoot != null)
            {
                itemRoot.gameObject.SetActive(false);
                Destroy(itemRoot.gameObject);
                itemRoot = null;
            }
            var image = GetComponent<RawImage>();
            if (fallback != null)
            {
                fallback.gameObject.SetActive(false);
                Destroy(fallback.gameObject);
                fallback = null;
            }
            image.enabled = true;
            if (model != null) model.gameObject.SetActive(item == null);
            if (item == null)
            {
                if (isActiveAndEnabled) { ApplyZoom(); Rotate(0); }
                return;
            }

            var prefab = item.previewModel;
            if (prefab == null && item is WeaponItem gear) prefab = gear.modelPrefab;
            if (prefab != null)
            {
                // Never instantiate a live pickup, script, physics component or effect.
                var map = new Dictionary<Transform, Transform>();
                itemRoot = CopyTransforms(prefab.transform, stage, map, false);
                itemRoot.name = "Inspected item";
                itemRoot.localPosition = Vector3.zero;
                if (item.previewModel == null && item is WeaponItem weapon)
                {
                    // The holder pivot aligns art to a character's palm, not the inspection camera.
                    var pivot = itemRoot.Find("WeaponPivot");
                    if (pivot != null) pivot.localRotation = Quaternion.identity;
                    itemRoot.localRotation = weapon.isShield ? Quaternion.Euler(8, 202, 0) : Quaternion.Euler(0, 0, -38) * Quaternion.Euler(0, 25, 0);
                }
                CopyRenderers(prefab.transform, map, false);
                var bounds = BoundsOf(itemRoot);
                if (bounds.size.sqrMagnitude > .000001f)
                {
                    itemRoot.position += stage.position - bounds.center;
                    previewCamera.transform.localRotation = Quaternion.identity;
                    previewCamera.transform.localPosition = Vector3.back * (bounds.extents.z + 5);
                    previewCamera.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x / previewCamera.aspect) * 1.34f;
                    itemLight.enabled = true;
                    try { RenderPortrait(); }
                    finally { itemLight.enabled = false; }
                    return;
                }
                itemRoot.gameObject.SetActive(false);
            }
            image.enabled = false;
            var rect = InventoryMenuUI.Rect(transform, "Item artwork", 0, 0, 320, 320);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            if (item.itemIcon != null)
            {
                var art = rect.gameObject.AddComponent<Image>();
                art.sprite = item.itemIcon; art.preserveAspect = true;
                fallback = art;
            }
            else
            {
                var glyph = rect.gameObject.AddComponent<InventorySymbol>();
                glyph.symbol = InventoryMenuUI.TypeIcon(item); glyph.color = ColourCodes.Interface.Accent;
                fallback = glyph;
            }
            fallback.raycastTarget = false;
        }

        public void SetViewportAspect(float aspect)
        {
            if (previewCamera == null || aspect <= 0 || Mathf.Approximately(previewCamera.aspect, aspect)) return;
            previewCamera.aspect = aspect;
            if (displayedItem != null)
            {
                Item item = displayedItem;
                ShowItem(null); ShowItem(item);
            }
            RefreshEquipment();
        }

        private void LateUpdate()
        {
            if (inventory == null || stage == null || displayedItem != null) return;
            // Equipment models are replaced in the same frame; capture after Destroy has settled.
            if (dirty && Time.frameCount >= refreshAfterFrame) { Rebuild(); dirty = false; }
            if (Gamepad.current != null)
            {
                Vector2 stick = Gamepad.current.rightStick.ReadValue();
                if (Mathf.Abs(stick.x) > 0.15f) Rotate(-stick.x * 150 * Time.unscaledDeltaTime);
                if (Mathf.Abs(stick.y) > 0.15f) Zoom(-stick.y * .7f * Time.unscaledDeltaTime);
            }
        }

        private void Rebuild()
        {
            ClearModel();
            model = new GameObject("Equipped player").transform;
            model.SetParent(stage, false);
            Animator sourceAnimator = inventory.GetComponentInChildren<Animator>();
            if (sourceAnimator == null || sourceAnimator.avatar == null) return;
            var map = new Dictionary<Transform, Transform>();
            Transform rig = CopyTransforms(sourceAnimator.transform, model, map, true);
            rig.localPosition = Vector3.zero; rig.localRotation = Quaternion.identity;
            rig.localScale = sourceAnimator.transform.lossyScale;
            CopyRenderers(sourceAnimator.transform, map, true);
            var pose = rig.gameObject.AddComponent<Animator>();
            pose.avatar = sourceAnimator.avatar;
            pose.runtimeAnimatorController = sourceAnimator.runtimeAnimatorController;
            pose.applyRootMotion = false; pose.fireEvents = false;
            pose.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            pose.Rebind();
            for (int i = 1; i < pose.layerCount; i++) pose.SetLayerWeight(i, 0);
            pose.Play("Locomotion", 0, 0);
            var slots = inventory.GetComponentInChildren<PlayerWeaponSlotManager>();
            int crouchLayer = pose.GetLayerIndex("Crouch Locomotion");
            if (crouchLayer >= 0 && slots != null && slots.HasOneHandEquipment)
            {
                pose.SetLayerWeight(crouchLayer, .5f);
                int upper = pose.GetLayerIndex("Crouch Upper Body");
                if (upper >= 0) pose.SetLayerWeight(upper, .5f);
            }
            bool twoHanded = inventory.rightWeapon != null && inventory.rightWeapon.isTwoHand;
            int readyLayer = pose.GetLayerIndex("Ready Arms");
            if (readyLayer >= 0)
            {
                pose.SetLayerWeight(readyLayer, 1);
                pose.Play(twoHanded ? "Ready Arms.Ready_TwoHand" : "Ready Arms.Ready_OneHand", readyLayer, 0);
            }
            pose.Update(0);
            Transform leftFoot = pose.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightFoot = pose.GetBoneTransform(HumanBodyBones.RightFoot);
            Vector3 feet = leftFoot != null && rightFoot != null
                ? model.InverseTransformPoint((leftFoot.position + rightFoot.position) * .5f) : Vector3.zero;
            Bounds bodyBounds = BoundsOf(rig);
            // Pivot and camera are centred on the feet, never the asymmetric weapon bounds.
            rig.localPosition = new Vector3(-feet.x, -(bodyBounds.min.y - stage.position.y), -feet.z);
            if (slots != null)
            {
                CopyWeapon(inventory.rightWeapon, slots.rightHandSlot, map, false);
                if (!twoHanded) CopyWeapon(inventory.leftWeapon, slots.leftHandSlot, map, true);
            }
            pose.enabled = false; // Freeze the authored ready pose, not the live player's last frame.
            Bounds bounds = BoundsOf(rig);
            float low = Mathf.Min(0, bounds.min.y - stage.position.y);
            float high = Mathf.Max(2, bounds.max.y - stage.position.y);
            float halfWidth = Mathf.Max(Mathf.Abs(bounds.min.x - stage.position.x), Mathf.Abs(bounds.max.x - stage.position.x));
            fittedSize = Mathf.Max((high - low) * .54f, halfWidth / previewCamera.aspect * 1.08f);
            fittedCenter = (high + low) * .5f;
            ApplyZoom();
            Rotate(0);
        }

        private Transform CopyTransforms(Transform source, Transform parent, Dictionary<Transform, Transform> map, bool skipHeldModels)
        {
            var copy = new GameObject(source.name).transform;
            copy.gameObject.layer = PreviewLayer; copy.SetParent(parent, false);
            copy.localPosition = source.localPosition; copy.localRotation = source.localRotation; copy.localScale = source.localScale;
            map.Add(source, copy);
            if (!skipHeldModels || source.GetComponent<WeaponHolderSlot>() == null)
                foreach (Transform child in source) CopyTransforms(child, copy, map, skipHeldModels);
            return copy;
        }

        private void CopyRenderers(Transform source, Dictionary<Transform, Transform> map, bool skipHeldModels)
        {
            foreach (var original in source.GetComponentsInChildren<Renderer>(true))
            {
                if (skipHeldModels && original.GetComponentInParent<WeaponHolderSlot>() != null) continue;
                if (!map.TryGetValue(original.transform, out Transform target)) continue;
                Renderer copy = null;
                if (original is SkinnedMeshRenderer skin)
                {
                    var renderer = target.gameObject.AddComponent<SkinnedMeshRenderer>();
                    renderer.sharedMesh = skin.sharedMesh; renderer.localBounds = skin.localBounds;
                    renderer.updateWhenOffscreen = true;
                    var bones = new Transform[skin.bones.Length];
                    for (int i = 0; i < bones.Length; i++) if (skin.bones[i] != null) map.TryGetValue(skin.bones[i], out bones[i]);
                    renderer.bones = bones;
                    if (skin.rootBone != null && map.TryGetValue(skin.rootBone, out Transform root)) renderer.rootBone = root;
                    for (int i = 0; skin.sharedMesh != null && i < skin.sharedMesh.blendShapeCount; i++) renderer.SetBlendShapeWeight(i, skin.GetBlendShapeWeight(i));
                    copy = renderer;
                }
                else if (original is MeshRenderer && original.TryGetComponent<MeshFilter>(out var filter))
                {
                    target.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    copy = target.gameObject.AddComponent<MeshRenderer>();
                }
                if (copy == null) continue;
                copy.sharedMaterials = original.sharedMaterials;
                copy.enabled = original.enabled;
                copy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void CopyWeapon(WeaponItem item, WeaponHolderSlot slot, Dictionary<Transform, Transform> rigMap, bool left)
        {
            if (item == null || item.isUnarmed || item.modelPrefab == null || slot == null) return;
            Transform attachment = slot.GetMount(item.isShield);
            // CopyTransforms stops at holder slots to avoid copying live equipment.
            // Recreate only the selected child mount, not its equipped descendants.
            if (!rigMap.TryGetValue(attachment, out Transform hand))
            {
                if (attachment.parent == null || !rigMap.TryGetValue(attachment.parent, out var holder)) return;
                hand = new GameObject(attachment.name).transform;
                hand.gameObject.layer = PreviewLayer;
                hand.SetParent(holder, false);
                hand.SetLocalPositionAndRotation(attachment.localPosition, attachment.localRotation);
                hand.localScale = attachment.localScale;
            }
            var weaponMap = new Dictionary<Transform, Transform>();
            Transform weapon = CopyTransforms(item.modelPrefab.transform, hand, weaponMap, false);
            weapon.name = left ? "Off-hand equipped weapon" : "Main-hand equipped weapon";
            WeaponHolderSlot.ResetModelTransform(weapon);
            CopyRenderers(item.modelPrefab.transform, weaponMap, false);
        }

        private static Bounds BoundsOf(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            var bounds = new Bounds(root.position, Vector3.zero);
            bool first = true;
            foreach (var renderer in renderers)
                if (renderer.enabled) { if (first) bounds = renderer.bounds; else bounds.Encapsulate(renderer.bounds); first = false; }
            return bounds;
        }

        public void OnDrag(PointerEventData data)
        {
            if (displayedItem != null || data.button != PointerEventData.InputButton.Left) return;
            // Horizontal rotates; dragging up zooms in, down zooms out.
            if (Mathf.Abs(data.delta.x) > 0) Rotate(-data.delta.x * 0.5f);
            if (Mathf.Abs(data.delta.y) > 0) Zoom(-data.delta.y * DragZoomPerPixel);
        }

        public const float DragZoomPerPixel = .004f;

        public void OnScroll(PointerEventData data)
        {
            if (Mathf.Abs(data.scrollDelta.y) > .01f) Zoom(-Mathf.Sign(data.scrollDelta.y) * .1f);
        }

        public void Zoom(float amount)
        {
            if (displayedItem != null) return;
            zoom = Mathf.Clamp(zoom + amount, .45f, 1.4f);
            ApplyZoom();
            if (model != null) previewCamera.Render();
        }

        private void ApplyZoom()
        {
            if (previewCamera == null) return;
            previewCamera.transform.localRotation = Quaternion.Euler(0, 180, 0);
            previewCamera.orthographicSize = fittedSize * zoom;
            float lift = Mathf.Clamp01((1 - zoom) / .55f) * fittedSize * .45f;
            previewCamera.transform.localPosition = new Vector3(0, fittedCenter + lift, 6);
        }

        private void Rotate(float degrees)
        {
            yaw += degrees;
            if (model == null) return;
            model.localRotation = Quaternion.Euler(0, yaw, 0);
            RenderPortrait();
        }

        private void RenderPortrait()
        {
            // Reserve the preview layer only while the menu is visible, restore on close.
            foreach (var camera in Camera.allCameras)
                if (camera != previewCamera && !cameraMasks.ContainsKey(camera))
                {
                    cameraMasks.Add(camera, camera.cullingMask);
                    camera.cullingMask &= ~(1 << PreviewLayer);
                }
            previewCamera.Render();
        }

        private void OnEnable() { if (stage != null) stage.gameObject.SetActive(true); RefreshEquipment(); }
        private void OnDisable()
        {
            ShowItem(null);
            if (stage != null) stage.gameObject.SetActive(false);
            foreach (var pair in cameraMasks) if (pair.Key != null) pair.Key.cullingMask = pair.Value;
            cameraMasks.Clear();
        }
        private void ClearModel()
        {
            if (model != null) { model.gameObject.SetActive(false); Destroy(model.gameObject); }
        }
        private void OnDestroy()
        {
            OnDisable();
            ClearModel();
            if (stage != null) Destroy(stage.gameObject);
            if (texture != null) { texture.Release(); Destroy(texture); }
        }
    }
}