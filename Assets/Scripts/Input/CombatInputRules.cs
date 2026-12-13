namespace BON
{
    public enum HandEquipment { Empty, OneHanded, Shield, TwoHanded, Bow }
    public enum BlockingHand { None, Right, Left }

    public static class CombatInputRules
    {
        public static BlockingHand ResolveBlock(HandEquipment right, HandEquipment left, bool rightHeld, bool leftHeld)
        {
            // Dedicated shield controls take precedence. With two shields, left wins.
            if (left == HandEquipment.Shield && leftHeld) return BlockingHand.Left;
            if (right == HandEquipment.Shield && rightHeld) return BlockingHand.Right;

            // The empty hand's control guards using the only occupied, one-handed weapon.
            if (left == HandEquipment.Empty && right == HandEquipment.OneHanded && leftHeld)
                return BlockingHand.Right;
            if (right == HandEquipment.Empty && left == HandEquipment.OneHanded && rightHeld)
                return BlockingHand.Left;
            return BlockingHand.None;
        }
    }
}