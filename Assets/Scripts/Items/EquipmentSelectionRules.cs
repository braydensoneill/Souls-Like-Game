using System.Collections.Generic;

namespace BON
{
    public static class EquipmentSelectionRules
    {
        public static void Resolve<T>(T main, T off, T empty, T selected, bool chooseOffHand,
            bool selectedTwoHanded, bool mainTwoHanded, out T newMain, out T newOff)
        {
            newMain = main;
            newOff = off;
            if (chooseOffHand && !selectedTwoHanded)
            {
                if (mainTwoHanded || EqualityComparer<T>.Default.Equals(main, selected)) newMain = empty;
                newOff = selected;
            }
            else
            {
                if (selectedTwoHanded || EqualityComparer<T>.Default.Equals(off, selected)) newOff = empty;
                newMain = selected;
            }
        }
    }
}