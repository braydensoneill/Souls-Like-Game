namespace BON
{
    public enum HandEquipment { Empty, OneHanded, Shield, TwoHanded, Bow, Other }
    public enum BlockingHand { None, Right, Left, Both, TwoHanded }
    public enum AttackHand { Right, Left }

    public static class CombatInputRules
    {
        public static bool IsDualWielding(HandEquipment right, HandEquipment left) =>
            right == HandEquipment.OneHanded && left == HandEquipment.OneHanded;

        public static AttackHand ResolveAttackHand(HandEquipment right, HandEquipment left)
        {
            // Prefer an actual weapon over a shield; dual weapons use the main hand.
            if (right != HandEquipment.Empty && right != HandEquipment.Shield) return AttackHand.Right;
            if (left != HandEquipment.Empty && left != HandEquipment.Shield) return AttackHand.Left;
            if (right == HandEquipment.Shield) return AttackHand.Right;
            if (left == HandEquipment.Shield) return AttackHand.Left;
            return AttackHand.Right; // Unarmed attack profile.
        }

        public static BlockingHand ResolveBlock(HandEquipment right, HandEquipment left, bool blockHeld)
        {
            if (!blockHeld || IsDualWielding(right, left)) return BlockingHand.None;
            if (right == HandEquipment.Shield && left == HandEquipment.Shield) return BlockingHand.Both;
            if (right == HandEquipment.Shield) return BlockingHand.Right;
            if (left == HandEquipment.Shield) return BlockingHand.Left;
            if (right == HandEquipment.TwoHanded || left == HandEquipment.TwoHanded) return BlockingHand.TwoHanded;
            if (right != HandEquipment.Empty && left != HandEquipment.Empty) return BlockingHand.Both;
            if (right != HandEquipment.Empty) return BlockingHand.Right;
            if (left != HandEquipment.Empty) return BlockingHand.Left;
            return BlockingHand.Both; // Empty hands can guard and use block+jump too.
        }
    }
}