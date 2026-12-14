using UnityEngine;

namespace BON
{
    // Loose objects (dropped items, ragdolled bodies) react to the player but never
    // move, carry or support the player. See PlayerLocomotion.PushLooseObjects.
    public static class LooseObject
    {
        public const string LayerName = "Loose Object";

        public static int Layer => LayerMask.NameToLayer(LayerName);

        public static int Mask
        {
            get
            {
                int layer = Layer;
                return layer < 0 ? 0 : 1 << layer;
            }
        }

        public static void Assign(GameObject target)
        {
            int layer = Layer;
            if (layer < 0)
            {
                Debug.LogWarning("Layer '" + LayerName + "' is missing; loose objects will still affect the player.");
                return;
            }
            target.layer = layer;
        }
    }
}
