using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BON
{
    public class PlayerInventory : MonoBehaviour
    {
        private PlayerWeaponSlotManager weaponSlotManager;

        [Header("Weapon Slots")]
        public Spell currentSpell;
        public WeaponItem rightWeapon;
        public WeaponItem leftWeapon;
        public WeaponItem unarmedWeapon;

        public bool equipNextWeaponToRightHand;

        public WeaponItem[] weaponsInRightHandSlots = new WeaponItem[1];
        public WeaponItem[] weaponsInLeftHandSlots = new WeaponItem[1];

        public int currentRightWeaponIndex;
        public int currentLeftWeaponIndex;

        public List<WeaponItem> weaponsInventory = new List<WeaponItem>();
        [Header("Other inventory items")]
        public List<InventoryStack> itemsInventory = new List<InventoryStack>();
        [Min(0)] public float carryCapacity = 100f;
        public event System.Action InventoryChanged;

        public void AddItem(Item item, int quantity = 1)
        {
            if (item == null || quantity <= 0) return;
            if (item is WeaponItem weapon && item.MaxStack == 1)
                for (int i = 0; i < quantity; i++) weaponsInventory.Add(weapon);
            else InventoryStacks.Add(itemsInventory, item, quantity);
            InventoryChanged?.Invoke();
        }

        public List<InventoryStack> GetAllItems()
        {
            var result = new List<InventoryStack>();
            foreach (var weapon in weaponsInventory)
                if (weapon != null && !weapon.isUnarmed) result.Add(new InventoryStack(weapon));
            // Equipment is owned even in older scenes where it was not also in the bag.
            if (rightWeapon != null && !rightWeapon.isUnarmed && !weaponsInventory.Contains(rightWeapon))
                result.Add(new InventoryStack(rightWeapon));
            if (leftWeapon != null && !leftWeapon.isUnarmed && leftWeapon != rightWeapon && !weaponsInventory.Contains(leftWeapon))
                result.Add(new InventoryStack(leftWeapon));
            foreach (var stack in itemsInventory)
                if (stack != null && stack.item != null && stack.quantity > 0)
                    InventoryStacks.Add(result, stack.item, stack.quantity);
            if (currentSpell != null && !result.Exists(stack => stack.item == currentSpell))
                result.Add(new InventoryStack(currentSpell));
            return result;
        }

        public List<InventoryStack> GetItems(InventoryCategory category) => InventoryStacks.Sorted(GetAllItems(), category);
        public bool Owns(Item item) => GetAllItems().Exists(stack => stack.item == item);
        public float CarriedWeight
        {
            get
            {
                float total = 0;
                foreach (var stack in GetAllItems()) total += Mathf.Max(0, stack.item.weight) * stack.quantity;
                return total;
            }
        }

        public void EquipSpell(Spell spell)
        {
            if (spell == null || !Owns(spell)) return;
            currentSpell = spell;
            InventoryChanged?.Invoke();
        }

        public void UnequipSpell()
        {
            if (currentSpell == null) return;
            var previous = currentSpell;
            currentSpell = null;
            if (!Owns(previous)) InventoryStacks.Add(itemsInventory, previous, 1);
            InventoryChanged?.Invoke();
        }

        public HandEquipment GetHandEquipment(WeaponItem weapon)
        {
            if (weapon == null || weapon.isUnarmed || weapon == unarmedWeapon) return HandEquipment.Empty;
            if (weapon.isTwoHand) return HandEquipment.TwoHanded;
            if (weapon.isShield) return HandEquipment.Shield;
            if (weapon.isBow) return HandEquipment.Bow;
            return weapon.isMeleeWeapon ? HandEquipment.OneHanded : HandEquipment.Other;
        }

        public bool IsDualWielding => CombatInputRules.IsDualWielding(
            GetHandEquipment(rightWeapon), GetHandEquipment(leftWeapon));

        private void Awake()
        {
            weaponSlotManager = GetComponentInChildren<PlayerWeaponSlotManager>();
        }

        private readonly Dictionary<WeaponItem, bool> leftHandPreferences = new Dictionary<WeaponItem, bool>();

        public bool UsesLeftHand(WeaponItem weapon)
        {
            if (weapon.isTwoHand || rightWeapon == weapon) return false;
            if (leftWeapon == weapon) return true;
            return leftHandPreferences.TryGetValue(weapon, out bool left) ? left : weapon.isOffHand;
        }

        public void ChooseHand(WeaponItem weapon, bool left)
        {
            if (weapon == null || weapon.isTwoHand || weapon.isUnarmed || weapon.isAmmunition || !Owns(weapon)) return;
            if (UsesLeftHand(weapon) == left) return;
            if (weapon == rightWeapon || weapon == leftWeapon) EquipWeapon(weapon, left);
            else leftHandPreferences[weapon] = left;
        }

        public void EquipWeapon(WeaponItem weapon, bool offHand)
        {
            if (weapon == null) return;
            if (!weapon.isTwoHand) leftHandPreferences[weapon] = offHand;
            EquipmentSelectionRules.Resolve(rightWeapon, leftWeapon, unarmedWeapon, weapon, offHand,
                weapon.isTwoHand, rightWeapon != null && rightWeapon.isTwoHand, out WeaponItem main, out WeaponItem off);
            if (rightWeapon != main) StoreWeapon(main, false);
            if (leftWeapon != off) StoreWeapon(off, true);
            RefreshEquipmentModels();
        }

        public void UnequipWeapon(WeaponItem weapon)
        {
            if (weapon == null || weapon.isUnarmed || (rightWeapon != weapon && leftWeapon != weapon)) return;
            if (!weapon.isTwoHand) leftHandPreferences[weapon] = leftWeapon == weapon;
            if (!weaponsInventory.Contains(weapon)) weaponsInventory.Add(weapon);
            if (rightWeapon == weapon) StoreWeapon(unarmedWeapon, false);
            if (leftWeapon == weapon) StoreWeapon(unarmedWeapon, true);
            RefreshEquipmentModels();
        }

        private void StoreWeapon(WeaponItem weapon, bool offHand)
        {
            if (offHand)
            {
                if (weaponsInLeftHandSlots == null || weaponsInLeftHandSlots.Length == 0)
                    weaponsInLeftHandSlots = new WeaponItem[1];
                currentLeftWeaponIndex = Mathf.Clamp(currentLeftWeaponIndex, 0, weaponsInLeftHandSlots.Length - 1);
                weaponsInLeftHandSlots[currentLeftWeaponIndex] = leftWeapon = weapon;
            }
            else
            {
                if (weaponsInRightHandSlots == null || weaponsInRightHandSlots.Length == 0)
                    weaponsInRightHandSlots = new WeaponItem[1];
                currentRightWeaponIndex = Mathf.Clamp(currentRightWeaponIndex, 0, weaponsInRightHandSlots.Length - 1);
                weaponsInRightHandSlots[currentRightWeaponIndex] = rightWeapon = weapon;
            }
        }

        private void RefreshEquipmentModels()
        {
            // Both inventory references have been resolved before either hand is reloaded.
            if (weaponSlotManager != null)
            {
                weaponSlotManager.LoadWeaponOnSlot(rightWeapon, false);
                weaponSlotManager.LoadWeaponOnSlot(leftWeapon, true);
            }
            InventoryChanged?.Invoke();
        }

        private void Start()
        {
            //rightWeapon = unarmedWeapon;
            //leftWeapon = unarmedWeapon;
        
            // Declare Weapons
            rightWeapon = weaponsInRightHandSlots[currentRightWeaponIndex];
            leftWeapon = weaponsInLeftHandSlots[currentLeftWeaponIndex];

            // Load Weapons
            weaponSlotManager.LoadWeaponOnSlot(rightWeapon, false);
            weaponSlotManager.LoadWeaponOnSlot(leftWeapon, true); 

            equipNextWeaponToRightHand = true;
        }

        public void ChangeRightWeapon()
        {
            currentRightWeaponIndex += 1;

            if (currentRightWeaponIndex < weaponsInRightHandSlots.Length && weaponsInRightHandSlots[currentRightWeaponIndex] != null)
            {
                LoadRightWeapon(weaponsInRightHandSlots[currentRightWeaponIndex]);
            }
            else
            {
                LoadRightWeapon(unarmedWeapon);
                currentRightWeaponIndex = -1;
            }
        }

        public void ChangeLeftWeapon()
        {
            currentLeftWeaponIndex += 1;

            if (currentLeftWeaponIndex < weaponsInLeftHandSlots.Length && weaponsInLeftHandSlots[currentLeftWeaponIndex] != null)
            {
                LoadLeftWeapon(weaponsInLeftHandSlots[currentLeftWeaponIndex]);
            }
            else
            {
                LoadLeftWeapon(unarmedWeapon);
                currentLeftWeaponIndex = -1;
            }
        }

        private void LoadRightWeapon(WeaponItem weapon)
        {
            rightWeapon = weapon;
            weaponSlotManager.LoadWeaponOnSlot(weapon, false);
        }

        private void LoadLeftWeapon(WeaponItem weapon)
        {
            leftWeapon = weapon;
            weaponSlotManager.LoadWeaponOnSlot(weapon, true);
        }
    }
}

