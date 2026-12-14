using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace BON.Editor
{
    /// <summary>
    /// Renders contact sheets of weapons mounted on a script-free copy of the scene's player, exactly the way
    /// WeaponHolderSlot.LoadWeaponModel mounts them (identity, plus the left-hand offset for left-hand slots).
    /// Used to check that every weapon sits correctly in the hand and in its sheath slot.
    /// </summary>
    public static class WeaponFitPreview
    {
        public enum Mount { Hand, Sheath }

        private const string ClipFolder = "Assets/Data/Animations/Humanoid/Movement/";

        [MenuItem("Tools/Items/Render Weapon Fit Sheets")]
        private static void RenderFromMenu()
        {
            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Temp", "WeaponFit");
            Directory.CreateDirectory(folder);
            List<WeaponItem> items = AssetDatabase.FindAssets("t:WeaponItem", new[] { WeaponForge.Root })
                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponItem>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(i => i != null && !i.isUnarmed && i.modelPrefab != null).OrderBy(i => i.name).ToList();
            Debug.Log(Render(Path.Combine(folder, "hand.png"), items, Mount.Hand, false) + "\n" +
                      Render(Path.Combine(folder, "sheath.png"), items, Mount.Sheath, false) + "\nSaved to " + folder);
        }

        /// <summary>Renders one cell per item into a grid PNG. Returns the cell order.</summary>
        public static string Render(string pngPath, IList<WeaponItem> items, Mount mount, bool closeUp, int columns = 6, int cell = 320)
        {
            if (Application.isPlaying) throw new InvalidOperationException("Render fit sheets outside Play Mode.");
            PlayerManager player = UnityEngine.Object.FindAnyObjectByType<PlayerManager>();
            if (player == null) throw new InvalidOperationException("Open a scene containing the player.");
            Animator source = player.GetComponentInChildren<Animator>();

            int layer = FreeLayer();
            int mask = 1 << layer;
            int rows = Mathf.CeilToInt(items.Count / (float)columns);
            Texture2D sheet = new Texture2D(columns * cell, rows * cell, TextureFormat.RGBA32, false);
            Color32[] clear = Enumerable.Repeat(new Color32(30, 33, 40, 255), sheet.width * sheet.height).ToArray();
            sheet.SetPixels32(clear);

            List<UnityEngine.Object> temporaries = new List<UnityEngine.Object>();
            SceneLightIsolation sceneLights = null;
            bool fog = RenderSettings.fog;
            RenderTexture rt = null;
            StringBuilder order = new StringBuilder();
            GameObject holder = new GameObject("Weapon fit preview") { hideFlags = HideFlags.HideAndDontSave };
            temporaries.Add(holder);
            try
            {
                sceneLights = new SceneLightIsolation(mask);
                RenderSettings.fog = false;

                // Script-free copy of the player rig (deactivated parent so no gameplay script ever wakes).
                holder.SetActive(false);
                GameObject rig = UnityEngine.Object.Instantiate(source.gameObject, holder.transform);
                Dictionary<string, Transform> mounts = new Dictionary<string, Transform>();
                foreach (WeaponHolderSlot slot in rig.GetComponentsInChildren<WeaponHolderSlot>(true))
                {
                    Transform t = slot.parentOverride != null ? slot.parentOverride : slot.transform;
                    if (slot.isRightHandSlot) mounts["RightHand"] = t;
                    if (slot.isLeftHandSlot) mounts["LeftHand"] = t;
                    if (slot.isSheathLightRight01) mounts["SheathLightRight01"] = t;
                    if (slot.isSheathHeavy02) mounts["SheathHeavy02"] = t;
                    if (slot.isSheathShield01) mounts["SheathShield01"] = t;
                }
                foreach (MonoBehaviour script in rig.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(script);
                foreach (Joint joint in rig.GetComponentsInChildren<Joint>(true)) UnityEngine.Object.DestroyImmediate(joint);
                foreach (Rigidbody body in rig.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(body);
                foreach (Collider collider in rig.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(collider);
                rig.transform.SetPositionAndRotation(new Vector3(0f, -5000f, 0f), Quaternion.identity);
                Animator animator = rig.GetComponent<Animator>();
                animator.runtimeAnimatorController = null;
                animator.enabled = false;
                holder.SetActive(true);
                SetLayer(rig, layer);

                GameObject camGo = new GameObject("Fit camera") { hideFlags = HideFlags.HideAndDontSave };
                temporaries.Add(camGo);
                Camera cam = camGo.AddComponent<Camera>();
                cam.enabled = false;
                cam.cullingMask = mask;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f, 1f);
                cam.fieldOfView = closeUp ? 30f : 34f;
                cam.nearClipPlane = 0.02f;
                cam.farClipPlane = 50f;
                AddLight(temporaries, mask, Quaternion.Euler(40f, -150f, 0f), 1.2f);
                AddLight(temporaries, mask, Quaternion.Euler(20f, 30f, 0f), 0.6f);
                AddLight(temporaries, mask, Quaternion.Euler(-10f, 100f, 0f), 0.35f);

                rt = new RenderTexture(new RenderTextureDescriptor(cell, cell, RenderTextureFormat.ARGB32, 24)
                {
                    msaaSamples = 4,
                    sRGB = QualitySettings.activeColorSpace == ColorSpace.Linear,
                }) { hideFlags = HideFlags.HideAndDontSave };
                rt.Create();
                cam.targetTexture = rt;

                for (int i = 0; i < items.Count; i++)
                {
                    WeaponItem item = items[i];
                    bool left = mount == Mount.Hand && item.isShield;
                    string mountName = mount == Mount.Hand
                        ? (left ? "LeftHand" : "RightHand")
                        : item.isShield ? "SheathShield01" : (item.isHeavy || item.isTwoHand) ? "SheathHeavy02" : "SheathLightRight01";
                    string clip = mount == Mount.Sheath || item.isShield ? "Idle" : item.isTwoHand ? "TH_Idle_01" : "OH_Idle_01";
                    AnimationClip pose = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipFolder + clip + ".anim");
                    pose.SampleAnimation(rig, 0f);
                    rig.transform.SetPositionAndRotation(new Vector3(0f, -5000f, 0f), Quaternion.identity);

                    // Mount exactly like WeaponHolderSlot.LoadWeaponModel.
                    Transform parent = mounts[mountName];
                    GameObject model = UnityEngine.Object.Instantiate(item.modelPrefab, parent);
                    model.transform.localPosition = left ? item.leftHandPositionOffset : Vector3.zero;
                    model.transform.localRotation = left ? Quaternion.Euler(item.leftHandRotationOffset) : Quaternion.identity;
                    model.transform.localScale = Vector3.one;
                    SetLayer(model, layer);

                    Vector3 chest = animator.GetBoneTransform(HumanBodyBones.Chest).position;
                    Vector3 target, offset;
                    if (closeUp)
                    {
                        target = parent.position;
                        offset = mount == Mount.Hand ? new Vector3(0.55f, 0.2f, 0.75f) : new Vector3(0.6f, 0.25f, -0.8f);
                    }
                    else
                    {
                        target = chest + Vector3.down * 0.25f;
                        offset = mount == Mount.Hand ? new Vector3(1.6f, 0.35f, 2.9f) : new Vector3(1.7f, 0.45f, -2.9f);
                    }
                    cam.transform.position = target + offset;
                    cam.transform.LookAt(target);
                    cam.Render();

                    RenderTexture previous = RenderTexture.active;
                    RenderTexture.active = rt;
                    int col = i % columns, row = rows - 1 - i / columns;
                    sheet.ReadPixels(new Rect(0, 0, cell, cell), col * cell, row * cell);
                    RenderTexture.active = previous;
                    UnityEngine.Object.DestroyImmediate(model);
                    order.Append(i == 0 ? "" : ", ").Append(item.itemName);
                }

                sheet.Apply();
                File.WriteAllBytes(pngPath, sheet.EncodeToPNG());
                return $"{Path.GetFileName(pngPath)} ({columns} cols): {order}";
            }
            finally
            {
                sceneLights?.Dispose();
                RenderSettings.fog = fog;
                foreach (UnityEngine.Object o in temporaries) if (o != null) UnityEngine.Object.DestroyImmediate(o);
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
                UnityEngine.Object.DestroyImmediate(sheet);
            }
        }

        private static void AddLight(List<UnityEngine.Object> temporaries, int mask, Quaternion rotation, float intensity)
        {
            GameObject go = new GameObject("Fit light") { hideFlags = HideFlags.HideAndDontSave };
            go.transform.rotation = rotation;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.cullingMask = mask;
            temporaries.Add(go);
        }

        private static void SetLayer(GameObject go, int layer)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        private static int FreeLayer()
        {
            for (int i = 31; i >= 8; i--)
                if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) return i;
            throw new InvalidOperationException("No unused layer available for preview rendering.");
        }
    }
}
