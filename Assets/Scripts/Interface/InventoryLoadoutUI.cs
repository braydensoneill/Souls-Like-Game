using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static BON.InventoryMenuUI;
using UIColours = BON.ColourCodes.Interface;

namespace BON
{
    public class InventoryLoadoutUI : MonoBehaviour
    {
        private PlayerInventory inventory;
        private InventoryMenuUI menu;
        private Button mainHand, offHand;
        private Image mainIcon, offIcon;
        private InventorySymbol mainEmpty, offEmpty;
        private TextMeshProUGUI offStatus;
        private Selectable returnTarget;
        public bool OffHandLocked => offHand != null && !offHand.interactable;
        public void FocusMainHand() { if (mainHand.gameObject.activeInHierarchy) mainHand.Select(); }
        public void SetReturnTarget(Selectable target) { returnTarget = target; Refresh(); }

        public void Initialize(PlayerInventory source, InventoryMenuUI owner)
        {
            inventory = source; menu = owner;
            var slots = Rect(transform, "Equipment slots", 0, 0, 540, 556);
            slots.anchorMin = slots.anchorMax = slots.pivot = new Vector2(.5f, .5f);
            slots.anchoredPosition = new Vector2(0, -22);
            Placeholder(slots, "Helmet", InventorySymbol.Kind.Helmet, 230, 0);
            Placeholder(slots, "Left shoulder", InventorySymbol.Kind.LeftShoulder, 115, 95);
            Placeholder(slots, "Amulet", InventorySymbol.Kind.Amulet, 230, 95);
            Placeholder(slots, "Right shoulder", InventorySymbol.Kind.RightShoulder, 345, 95);
            Placeholder(slots, "Chest", InventorySymbol.Kind.Chest, 230, 190);
            Placeholder(slots, "Left hand", InventorySymbol.Kind.LeftHand, 115, 285);
            Placeholder(slots, "Legs", InventorySymbol.Kind.Legs, 230, 285);
            Placeholder(slots, "Right hand", InventorySymbol.Kind.RightHand, 345, 285);
            Placeholder(slots, "Boots", InventorySymbol.Kind.Boots, 230, 380);
            mainHand = Hand(slots, "Main-hand", 115, false, out mainIcon, out mainEmpty);
            offHand = Hand(slots, "Off-hand", 345, true, out offIcon, out offEmpty);
            offStatus = Text(offHand.transform, "Locked", 0, 57, 80, 20, 14, TextAlignmentOptions.Center);
            offStatus.text = "2H";
            mainHand.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = offHand };
            offHand.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = mainHand };
            Refresh();
        }

        private static void Placeholder(Transform parent, string name, InventorySymbol.Kind kind, float x, float y)
        {
            var slot = Box(parent, name, x, y, 80, 80, UIColours.Panel);
            Frame(slot, UIColours.Border);
            AddEmptyIcon(slot, kind, 14, 14, 52);
            var text = Text(slot, "Label", -8, 80, 96, 15, 11, TextAlignmentOptions.Center);
            text.text = name; text.color = UIColours.Muted;
        }

        private static void Frame(Transform slot, Color tint)
        {
            slot.gameObject.AddComponent<UIRoundedCorners>().Radius = CornerRadius;
            var frame = Box(slot, "Frame", 0, 0, 80, 80, tint).gameObject.AddComponent<UIRoundedCorners>();
            frame.Radius = CornerRadius; frame.Border = 1;
        }

        internal static InventorySymbol AddEmptyIcon(Transform parent, InventorySymbol.Kind kind, float x, float y, float size)
        {
            var icon = Rect(parent, "Empty slot icon", x, y, size, size).gameObject.AddComponent<InventorySymbol>();
            icon.symbol = kind; icon.color = UIColours.Muted; icon.raycastTarget = false;
            return icon;
        }

        private Button Hand(Transform parent, string name, float x, bool left, out Image icon, out InventorySymbol empty)
        {
            var button = Button(parent, name, x, 475, 80, 80, () =>
            {
                if (left && inventory.rightWeapon != null && inventory.rightWeapon.isTwoHand) return;
                WeaponItem equipped = left ? inventory.leftWeapon : inventory.rightWeapon;
                if (equipped != null && !equipped.isUnarmed) inventory.UnequipWeapon(equipped);
                else { menu.SwitchCategory(InventoryCategory.Melee); menu.FocusFirstItem(); }
                menu.Refresh();
            });
            button.GetComponent<Image>().color = UIColours.Selection;
            button.gameObject.AddComponent<InventorySlotHover>().menu = menu;
            button.GetComponentInChildren<TextMeshProUGUI>().gameObject.SetActive(false);
            Frame(button.transform, UIColours.Accent);
            empty = AddEmptyIcon(button.transform, left ? InventorySymbol.Kind.OffHand : InventorySymbol.Kind.MainHand, 14, 14, 52);
            icon = Box(button.transform, "Equipped icon", 6, 6, 68, 68, Color.white).GetComponent<Image>();
            icon.preserveAspect = true;
            return button;
        }

        public void Refresh()
        {
            if (inventory == null) return;
            SetIcon(mainIcon, inventory.rightWeapon);
            SetIcon(offIcon, inventory.leftWeapon);
            mainEmpty.gameObject.SetActive(inventory.rightWeapon == null || inventory.rightWeapon.isUnarmed);
            offEmpty.gameObject.SetActive(inventory.leftWeapon == null || inventory.leftWeapon.isUnarmed);
            bool locked = inventory.rightWeapon != null && inventory.rightWeapon.isTwoHand;
            mainHand.GetComponent<InventorySlotHover>().Bind(inventory.rightWeapon);
            offHand.GetComponent<InventorySlotHover>().Bind(locked ? null : inventory.leftWeapon);
            offHand.interactable = !locked; offStatus.gameObject.SetActive(locked);
            offIcon.enabled &= !locked;
            offEmpty.color = locked ? new Color(UIColours.Muted.r, UIColours.Muted.g, UIColours.Muted.b, .3f) : UIColours.Muted;
            offHand.GetComponent<Image>().color = locked ? new Color(.07f, .07f, .07f, .75f) : UIColours.Selection;
            offHand.transform.Find("Frame").GetComponent<Image>().color = locked ? UIColours.Muted : UIColours.Accent;
            mainHand.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = returnTarget, selectOnRight = locked ? null : offHand };
        }

        private static void SetIcon(Image image, WeaponItem item)
        {
            image.sprite = item != null && !item.isUnarmed ? item.itemIcon : null;
            image.enabled = image.sprite != null;
        }
    }
}