using UnityEngine;

namespace BON
{
    // Built-in-pipeline image-effect source is reliable even when post-processing uses
    // intermediate camera targets. Never modify the image delivered to the game view.
    [RequireComponent(typeof(Camera))]
    public class UIFrostedGlassCapture : MonoBehaviour
    {
        public UIFrostedGlass owner;

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            try
            {
                if (owner != null && owner.isActiveAndEnabled) owner.RenderWorld(source);
            }
            finally { Graphics.Blit(source, destination); }
        }
    }
}