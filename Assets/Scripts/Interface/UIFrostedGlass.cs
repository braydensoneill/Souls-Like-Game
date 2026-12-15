using UnityEngine;
using UnityEngine.UI;

namespace BON
{
    /// <summary>
    /// One world capture with a subtle half-resolution body blur and a stronger
    /// quarter-resolution blur for navigation strips and footer. UI and portrait remain sharp.
    /// </summary>
    public class UIFrostedGlass : MonoBehaviour
    {
        private Camera sourceCamera;
        private Canvas canvas;
        private RawImage[] panels;
        private RawImage listGlass, categoryGlass;
        public RectTransform CategoryStrip => categoryGlass.rectTransform;
        private float listRight;
        private Material blurMaterial;
        private RenderTexture blurred, scratch;
        private RenderTexture bodyBlurred, bodyScratch;
        public const float BodyBlurRadius = .6f;
        public const float BandBlurRadius = 2.5f;
        private UIFrostedGlassCapture capture;
        private readonly Vector3[] corners = new Vector3[4];
        public bool IsCapturing => capture != null && capture.enabled;
        public RenderTexture BlurredTexture => blurred;
        public RenderTexture BodyBlurredTexture => bodyBlurred;

        public void Initialize(Camera source, RectTransform header, RectTransform body, RectTransform footer, float scrollbarX, float categoryHeight)
        {
            listRight = scrollbarX;
            sourceCamera = source;
            canvas = GetComponent<Canvas>();
            var bandTint = ColourCodes.Interface.HeaderFooterGlass;
            // Adjacent UV regions, not stacked translucent panels.
            listGlass = CreateGlass(body, ColourCodes.Interface.InventoryListGlass);
            listGlass.rectTransform.anchorMax = Vector2.up;
            listGlass.rectTransform.offsetMax = new Vector2(listRight, -categoryHeight);
            categoryGlass = CreateGlass(body, bandTint, "Category glass");
            CategoryStrip.anchorMin = CategoryStrip.anchorMax = Vector2.up;
            CategoryStrip.offsetMin = new Vector2(0, -categoryHeight);
            CategoryStrip.offsetMax = new Vector2(listRight, 0);
            panels = new[] { CreateGlass(header, bandTint), categoryGlass, listGlass, CreateGlass(footer, bandTint) };
            if (isActiveAndEnabled) StartCapture();
        }

        private static RawImage CreateGlass(RectTransform section, Color colour, string name = "Frosted glass")
        {
            var glass = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            Stretch(glass.rectTransform, section);
            glass.transform.SetAsFirstSibling();
            glass.texture = Texture2D.blackTexture;
            glass.raycastTarget = false;
            var tint = new GameObject("Tint", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            Stretch(tint.rectTransform, glass.transform);
            tint.color = colour;
            tint.raycastTarget = false;
            return glass;
        }

        private static void Stretch(RectTransform rect, Transform parent)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void OnEnable() { if (panels != null) StartCapture(); }
        private void LateUpdate()
        {
            if (panels == null || sourceCamera == null) return;
            int width = Mathf.Max(1, sourceCamera.pixelWidth / 4), height = Mathf.Max(1, sourceCamera.pixelHeight / 4);
            if (blurred != null && (blurred.width != width || blurred.height != height ||
                bodyBlurred.width != Mathf.Max(1, sourceCamera.pixelWidth / 2) || bodyBlurred.height != Mathf.Max(1, sourceCamera.pixelHeight / 2)))
            {
                StopCapture(); StartCapture();
            }
            // Full-bleed glass even on wider-than-reference windows, using only each band's
            // screen-space portion of the shared blur (never stretching a full scene per band).
            for (int i = 0; i < panels.Length; i++)
            {
                var panel = panels[i];
                var section = (RectTransform)panel.transform.parent;
                float extra = Mathf.Max(0, (Screen.width / canvas.scaleFactor - section.rect.width) * .5f);
                panel.rectTransform.offsetMin = new Vector2(-extra, panel.rectTransform.offsetMin.y);
                panel.rectTransform.offsetMax = new Vector2(panel == listGlass || panel == categoryGlass ? listRight : extra, panel.rectTransform.offsetMax.y);
                panel.rectTransform.GetWorldCorners(corners);
                Vector2 min = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
                Vector2 max = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
                panel.uvRect = new Rect(min.x / Screen.width, min.y / Screen.height,
                    (max.x - min.x) / Screen.width, (max.y - min.y) / Screen.height);
            }
        }

        private void StartCapture()
        {
            if (capture != null || sourceCamera == null) return;
            Shader shader = Resources.Load<Shader>("Interface/FrostedGlassBlur");
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("Frosted glass blur is unavailable; using the section tints instead.", this);
                return;
            }
            blurMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            // Normalize to unit luminance so the second blur pass doesn't darken the bands again.
            Color tint = ColourCodes.Interface.interface_background_tint_colour.linear;
            float luminance = .2126f * tint.r + .7152f * tint.g + .0722f * tint.b;
            Color hue = luminance > .0001f ? tint / luminance : Color.white;
            blurMaterial.SetVector("_GlassHue", Color.Lerp(Color.white, hue, .55f));
            int width = Mathf.Max(1, sourceCamera.pixelWidth / 4), height = Mathf.Max(1, sourceCamera.pixelHeight / 4);
            blurred = CreateTexture("Interface world blur", width, height);
            scratch = CreateTexture("Interface blur scratch", width, height);
            bodyBlurred = CreateTexture("Interface subtle body blur", Mathf.Max(1, sourceCamera.pixelWidth / 2), Mathf.Max(1, sourceCamera.pixelHeight / 2));
            bodyScratch = CreateTexture("Interface body blur scratch", bodyBlurred.width, bodyBlurred.height);
            // OnRenderImage supplies the real camera colour texture instead of an ambiguous
            // CameraTarget/CurrentActive identifier in the post-processing command stream.
            capture = sourceCamera.gameObject.AddComponent<UIFrostedGlassCapture>();
            capture.hideFlags = HideFlags.HideAndDontSave;
            capture.owner = this;
            foreach (var panel in panels) panel.texture = panel == listGlass ? bodyBlurred : blurred;
        }

        public void RenderWorld(RenderTexture source)
        {
            if (blurred == null || scratch == null || blurMaterial == null) return;
            Graphics.Blit(source, bodyBlurred);
            blurMaterial.SetFloat("_BlurRadius", BodyBlurRadius);
            Graphics.Blit(bodyBlurred, bodyScratch, blurMaterial, 0);
            Graphics.Blit(bodyScratch, bodyBlurred, blurMaterial, 1);
            Graphics.Blit(source, blurred);
            blurMaterial.SetFloat("_BlurRadius", BandBlurRadius);
            for (int i = 0; i < 2; i++)
            {
                Graphics.Blit(blurred, scratch, blurMaterial, 0);
                Graphics.Blit(scratch, blurred, blurMaterial, 1);
            }
        }

        private static RenderTexture CreateTexture(string name, int width, int height)
        {
            var texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
            {
                name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.Create();
            return texture;
        }

        private void StopCapture()
        {
            if (capture != null)
            {
                capture.enabled = false;
                capture.owner = null;
                Destroy(capture); capture = null;
            }
            if (panels != null) foreach (var panel in panels) if (panel != null) panel.texture = Texture2D.blackTexture;
            if (blurred != null) { blurred.Release(); Destroy(blurred); blurred = null; }
            if (scratch != null) { scratch.Release(); Destroy(scratch); scratch = null; }
            if (bodyBlurred != null) { bodyBlurred.Release(); Destroy(bodyBlurred); bodyBlurred = null; }
            if (bodyScratch != null) { bodyScratch.Release(); Destroy(bodyScratch); bodyScratch = null; }
            if (blurMaterial != null) { Destroy(blurMaterial); blurMaterial = null; }
        }

        private void OnDisable() { StopCapture(); }
        private void OnDestroy() { StopCapture(); }
    }
}