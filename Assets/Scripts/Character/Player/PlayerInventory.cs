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

        public List<WeaponItem> weaponsInventory;

        public HandEquipment GetHandEquipment(WeaponItem weapon)
        {
            if (weapon == null || weapon.isUnarmed || weapon == unarmedWeapon) return HandEquipment.Empty;
            if (weapon.isTwoHand) return HandEquipment.TwoHanded;
            if (weapon.isShield) return HandEquipment.Shield;
            if (weapon.isBow) return HandEquipment.Bow;
            return HandEquipment.OneHanded;
        }

        private void Awake()
        {
            weaponSlotManager = GetComponentInChildren<PlayerWeaponSlotManager>();
        }

        public void EquipWeapon(WeaponItem weapon, bool offHand)
        {
            if (weapon == null) return;
            EquipmentSelectionRules.Resolve(rightWeapon, leftWeapon, unarmedWeapon, weapon, offHand,
                weapon.isTwoHand, rightWeapon != null && rightWeapon.isTwoHand, out WeaponItem main, out WeaponItem off);
            if (rightWeapon != main) StoreWeapon(main, false);
            if (leftWeapon != off) StoreWeapon(off, true);
            RefreshEquipmentModels();
        }

        public void UnequipWeapon(WeaponItem weapon)
        {
            if (weapon == null) return;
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
            weaponSlotManager.LoadWeaponOnSlot(rightWeapon, false);
            weaponSlotManager.LoadWeaponOnSlot(leftWeapon, true);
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

