namespace BON
{
    public static class GuardPoseRules
    {
        public static bool UseSupportedGrip(BlockingHand hand, WeaponItem right, WeaponItem left)
        {
            return hand == BlockingHand.Right && IsOneHandMelee(right) && Empty(left) ||
                hand == BlockingHand.Left && IsOneHandMelee(left) && Empty(right);
        }

        private static bool Empty(WeaponItem item) => item == null || item.isUnarmed;
        private static bool IsOneHandMelee(WeaponItem item) => item != null && item.isMeleeWeapon &&
            !item.isUnarmed && !item.isTwoHand && !item.isShield && !item.isBow &&
            !item.isSpellCaster && !item.isFaithCaster && !item.isPyroCaster;
    }
}