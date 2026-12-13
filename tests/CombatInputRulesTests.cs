using System;
using BON;

public static class CombatInputRulesTests
{
    public static void Main()
    {
        var cases = new[]
        {
            (HandEquipment.OneHanded, HandEquipment.Empty, false, true, BlockingHand.Right),
            (HandEquipment.OneHanded, HandEquipment.Empty, true, false, BlockingHand.None),
            (HandEquipment.OneHanded, HandEquipment.Empty, true, true, BlockingHand.Right),
            (HandEquipment.Empty, HandEquipment.OneHanded, true, false, BlockingHand.Left),
            (HandEquipment.Empty, HandEquipment.OneHanded, false, true, BlockingHand.None),
            (HandEquipment.Empty, HandEquipment.OneHanded, true, true, BlockingHand.Left),
            (HandEquipment.OneHanded, HandEquipment.Shield, false, true, BlockingHand.Left),
            (HandEquipment.Shield, HandEquipment.OneHanded, true, false, BlockingHand.Right),
            (HandEquipment.OneHanded, HandEquipment.Shield, true, true, BlockingHand.Left),
            (HandEquipment.Shield, HandEquipment.OneHanded, true, true, BlockingHand.Right),
            (HandEquipment.OneHanded, HandEquipment.OneHanded, true, true, BlockingHand.None),
            (HandEquipment.Empty, HandEquipment.Empty, true, true, BlockingHand.None),
            (HandEquipment.TwoHanded, HandEquipment.Empty, false, true, BlockingHand.None),
            (HandEquipment.Empty, HandEquipment.TwoHanded, true, false, BlockingHand.None),
            (HandEquipment.Bow, HandEquipment.Empty, false, true, BlockingHand.None),
            (HandEquipment.Empty, HandEquipment.Bow, true, false, BlockingHand.None),
            (HandEquipment.Shield, HandEquipment.Shield, true, true, BlockingHand.Left),
            (HandEquipment.Shield, HandEquipment.Empty, true, false, BlockingHand.Right),
            (HandEquipment.Empty, HandEquipment.Shield, false, true, BlockingHand.Left)
        };
        int count = 0;
        foreach (var c in cases)
        {
            var actual = CombatInputRules.ResolveBlock(c.Item1, c.Item2, c.Item3, c.Item4);
            if (actual != c.Item5) throw new Exception($"Case {count}: expected {c.Item5}, got {actual}");
            count++;
        }
        // Release must drop guarding for every possible equipment pairing.
        foreach (HandEquipment right in Enum.GetValues(typeof(HandEquipment)))
        foreach (HandEquipment left in Enum.GetValues(typeof(HandEquipment)))
        {
            if (CombatInputRules.ResolveBlock(right, left, false, false) != BlockingHand.None)
                throw new Exception($"Release left a guard active: {right}/{left}");
            count++;
        }
        Console.WriteLine($"PASS: {count} combat-input routing cases (production implementation).");
    }
}