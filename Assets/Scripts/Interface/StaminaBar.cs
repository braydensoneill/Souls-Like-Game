using UnityEngine;

namespace BON
{
    // Compatibility for existing scenes/prefabs. Stamina is no longer a resource;
    // old bar objects stay hidden even when their HUD parent is re-enabled.
    [AddComponentMenu("")]
    public class StaminaBar : MonoBehaviour
    {
        private void Awake()
        {
            gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            gameObject.SetActive(false);
        }

        public void SetCurrentBarValue(float value) { }
        public void SetMaxBarValue(float value) { }
        public void ResetHideBarTimer() { }
    }
}

