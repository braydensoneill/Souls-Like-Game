using System;
using UnityEngine;

namespace BON
{
    public sealed class PlayerComboLibrary : ScriptableObject
    {
        [Serializable]
        public sealed class Sequence
        {
            [Tooltip("Stable key: the item's original light 01 state, independent of step order.")]
            public string itemOpener;
            public bool loop = true;
            [Tooltip("A held right-hand attack continues this light combo instead of waiting for a heavy.")]
            public bool chainHeld = true;
            public AnimationClip[] steps;
        }

        [Serializable]
        public sealed class DualPair
        {
            public AnimationClip right;
            public AnimationClip left;
        }

        public Sequence[] sequences;
        [Tooltip("Each row is one combo step. Choose its right or left variant by the next hand, then advance one row.")]
        public DualPair[] dualPairs;

        // Keep the cursor on the player, never on the shared resource. Unmapped
        // items (including shields and fists) retain their own authored states.
        public readonly struct Route
        {
            private readonly Sequence sequence;
            private readonly string first, second, third;
            public readonly int Count;
            public readonly bool Loop, ChainHeld;

            public Route(PlayerComboLibrary library, WeaponItem item, bool left)
            {
                bool two = item.isTwoHand;
                first = two ? item.TH_Sword_Light_Attack_01 : left ? item.OH_Sword_Light_Attack_Left_01 : item.OH_Sword_Light_Attack_Right_01;
                second = two ? item.TH_Sword_Light_Attack_02 : left ? item.OH_Sword_Light_Attack_Left_02 : item.OH_Sword_Light_Attack_Right_02;
                third = two ? item.TH_Sword_Light_Attack_03 : null;
                sequence = null;
                if (library && !item.isShield && !item.isUnarmed && library.sequences != null)
                {
                    foreach (var candidate in library.sequences)
                    {
                        if (candidate == null || candidate.itemOpener != first || !(candidate.steps?.Length > 0)) continue;
                        sequence = candidate;
                        break;
                    }
                }
                Count = sequence?.steps.Length ?? (string.IsNullOrEmpty(second) ? 1 : string.IsNullOrEmpty(third) ? 2 : 3);
                Loop = sequence?.loop ?? (Count > 1);
                ChainHeld = sequence?.chainHeld ?? true;
            }

            public string State(int index)
            {
                if (index < 0 || index >= Count) return null;
                if (sequence == null) return index == 0 ? first : index == 1 ? second : third;
                var clip = sequence.steps[index];
                return clip ? clip.name : null;
            }

            public int Next(int current) => current + 1 < Count ? current + 1 : Loop ? 0 : -1;
        }

        // Keep the pre-installation player usable until the editor build runs.
        private static readonly (string right, string left)[] LegacyPairs =
        {
            ("DW_Right", "DW_Left"), ("DW_Right_02", "DW_Left_02")
        };

        public static int DualPairCount(PlayerComboLibrary library) =>
            library && library.dualPairs?.Length > 0 ? library.dualPairs.Length : LegacyPairs.Length;

        public static string DualState(PlayerComboLibrary library, int pair, bool left)
        {
            if (!library || !(library.dualPairs?.Length > 0))
            {
                var fallback = LegacyPairs[pair % LegacyPairs.Length];
                return left ? fallback.left : fallback.right;
            }
            var row = library.dualPairs[pair % library.dualPairs.Length];
            var clip = left ? row?.left : row?.right;
            return clip ? clip.name : null;
        }
    }
}