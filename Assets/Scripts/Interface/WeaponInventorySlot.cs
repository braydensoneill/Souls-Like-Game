using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace BON
{
    public class WeaponInventorySlot : MonoBehaviour
    {
        private PlayerInventory playerInventory;
        private UIManager uiManager;

        private WeaponItem item;

        public bool itemIsEquippedInLeftHand;
        public bool itemIsEquippedInRightHand;

        public Image itemIcon;
        public TextMeshProUGUI itemName;

        public GameObject itemIsEquippedBackground;

        private void Awake()
        {
            playerInventory = FindObjectOfType<PlayerInventory>();
            uiManager = FindObjectOfType<UIManager>();
        }

        public void AddItem(WeaponItem newItem)
        {
            item = newItem;
            itemIcon.sprite = item.itemIcon;
            itemIcon.enabled = true;
            itemName.text = item.itemName;
            gameObject.SetActive(true);
        }

        public void ClearInventorySlot()
        {
            item = null;
            itemIcon.sprite = null;
            itemIcon.enabled = false;
            itemName.text = "null";
            gameObject.SetActive(false);
        }

        public bool getIsEquipped()
        {
            itemIsEquippedInLeftHand = item != null && playerInventory.leftWeapon == item;
            itemIsEquippedInRightHand = item != null && playerInventory.rightWeapon == item;
            return itemIsEquippedInLeftHand || itemIsEquippedInRightHand;
        }

        public WeaponItem GetItem()
        {
            return item;
        }

        // The method called by the Button's OnClick
        public void ToggleItemEquipped()
        {
            // Check if item is already equipped
            if (getIsEquipped())
                UnequipThisItem();
            else
                EquipThisItem();

        }

        public void EquipThisItem()
        {
            if (item == null) return;
            if (item.isTwoHand)
            {
                playerInventory.EquipWeapon(item, false);
                uiManager.RefreshEquipmentUI();
            }
            else
            {
                // Includes shields/casters: isOffHand is not a forced destination for one-handed gear.
                uiManager.ShowEquipmentHandChoice(item);
            }
        }

        public void UnequipThisItem()
        {
            playerInventory.UnequipWeapon(item);
            uiManager.RefreshEquipmentUI();
        }
    }
}
