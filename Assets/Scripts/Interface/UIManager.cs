using UnityEngine;
using UnityEngine.InputSystem;

namespace BON
{
    public class UIManager : MonoBehaviour
    {
        public PlayerInventory playerInventory;
        public EquipmentWindowUI equipmentWindowUI;

        [Header("UI Windows")]
        public GameObject hudWindow;
        public GameObject selectWindow;
        public GameObject leftPanel;
        public GameObject equipmentWindow;
        public GameObject inventoryWindow;

        [Header("Equipment Window Slot Selected")]
        public bool rightHandSlot01Selected;
        public bool rightHandSlot02Selected;
        public bool leftHandSlot01Selected;
        public bool leftHandSlot02Selected;

        [Header("Weapon Inventory")]
        public GameObject weaponInventorySlotPrefab;
        public Transform weaponInventorySlotsParent;
        WeaponInventorySlot[] weaponInventorySlots;
        private InventoryMenuUI inventoryMenu;
        public bool IsChoosingHand => inventoryMenu != null && inventoryMenu.IsChoosingEquipmentSlot;
        public bool IsInterfaceOpen => inventoryMenu != null && inventoryMenu.gameObject.activeSelf;

        // Run before gameplay input, avoiding a frame of movement when opening a page.
        public void HandleInterfaceInput(bool toggleRecent)
        {
            if (inventoryMenu == null) return;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.kKey.wasPressedThisFrame) { ToggleInterfacePage(2); return; }
                if (keyboard.iKey.wasPressedThisFrame) { ToggleInterfacePage(1); return; }
                if (keyboard.cKey.wasPressedThisFrame)
                {
                    if (!IsInterfaceOpen) OpenLeftPanelWindow();
                    inventoryMenu.SwitchTab(1);
                    inventoryMenu.SetLoadoutMode(!inventoryMenu.IsLoadout2D);
                    return;
                }
                if (keyboard.jKey.wasPressedThisFrame) { ToggleInterfacePage(0); return; }
            }
            if (toggleRecent)
            {
                if (IsInterfaceOpen) CloseLeftPanelWindows(); else OpenLeftPanelWindow();
                return;
            }
            if (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame)
            {
                if (IsChoosingHand) CancelEquipmentHandChoice();
                else if (IsInterfaceOpen) CloseLeftPanelWindows();
            }
        }

        public void ToggleInterfacePage(int tab)
        {
            if (IsInterfaceOpen && inventoryMenu.CurrentTab == tab) { CloseLeftPanelWindows(); return; }
            CancelEquipmentHandChoice();
            if (!IsInterfaceOpen) OpenLeftPanelWindow();
            inventoryMenu.SwitchTab(tab);
        }

        private void Start()
        {
            weaponInventorySlots = weaponInventorySlotsParent != null
                ? weaponInventorySlotsParent.GetComponentsInChildren<WeaponInventorySlot>(true) : new WeaponInventorySlot[0];
            equipmentWindowUI.LoadWeaponsOnEquipmentScreen(playerInventory);
            leftPanel.SetActive(false);
            inventoryMenu = InventoryMenuUI.Create(this);
            leftPanel = inventoryMenu.gameObject;
            Cursor.visible = false;
        }

        public void UpdateWeaponInventorySlots()
        {
            if (inventoryMenu != null) { inventoryMenu.Refresh(); return; }
            for (int i = 0; i < weaponInventorySlots.Length; i++)
            {
                if (i < playerInventory.weaponsInventory.Count)
                {
                    if (weaponInventorySlots.Length < playerInventory.weaponsInventory.Count)
                    {
                        Instantiate(weaponInventorySlotPrefab, weaponInventorySlotsParent);
                        weaponInventorySlots = weaponInventorySlotsParent.GetComponentsInChildren<WeaponInventorySlot>();
                    }

                    weaponInventorySlots[i].AddItem(playerInventory.weaponsInventory[i]);
                }
                else
                {
                    weaponInventorySlots[i].ClearInventorySlot();
                }
            }
        }

        public void OpenLeftPanelWindow()
        {
            if (inventoryMenu != null) inventoryMenu.Show();
            else { leftPanel.SetActive(true); Cursor.visible = true; }
            var input = playerInventory.GetComponent<InputManager>();
            if (input != null) input.flag_LeftPanel = true;
            hudWindow.SetActive(false);
            RefreshEquipmentUI();
        }

        public void CloseSelectWindow()
        {
            CancelEquipmentHandChoice();
            selectWindow.SetActive(false);
        }

        public void CloseLeftPanelWindows()
        {
            CancelEquipmentHandChoice();
            if (inventoryMenu != null) inventoryMenu.Hide();
            else { leftPanel.SetActive(false); Cursor.visible = false; }
            var input = playerInventory.GetComponent<InputManager>();
            if (input != null) { input.flag_LeftPanel = false; input.ClearMenuActionInputs(); }
            hudWindow.SetActive(true);
        }

        public void HighlightEquippedInventorySlots()
        {
            if (weaponInventorySlots == null) return;
            foreach (var slot in weaponInventorySlots)
            {
                slot.itemIsEquippedBackground.SetActive(slot.getIsEquipped());
            }
        }

        public void RefreshEquipmentUI()
        {
            HighlightEquippedInventorySlots();
            equipmentWindowUI.LoadWeaponsOnEquipmentScreen(playerInventory);
            if (inventoryMenu != null) inventoryMenu.Refresh();
        }

        public void ShowEquipmentHandChoice(WeaponItem weapon)
        {
            // Legacy inventory-slot entry point; no modal is created.
            if (weapon != null && IsInterfaceOpen) inventoryMenu.RequestEquip(weapon);
        }

        public void CancelEquipmentHandChoice()
        {
            if (inventoryMenu != null) inventoryMenu.CancelEquipmentTargets();
        }

        private void Update()
        {
            if (leftPanel != null && !leftPanel.activeInHierarchy && IsChoosingHand) CancelEquipmentHandChoice();
        }

        private void OnDisable()
        {
            CancelEquipmentHandChoice();
        }

        private void OnDestroy()
        {
            if (inventoryMenu != null) Destroy(inventoryMenu.gameObject);
        }

        public void ClearEquippedStatusForItem(WeaponItem item)
        {
            foreach (WeaponInventorySlot slot in weaponInventorySlots)
            {
                if (slot.GetItem() == item)
                {
                    slot.itemIsEquippedInLeftHand = false;
                    slot.itemIsEquippedInRightHand = false;
                    slot.itemIsEquippedBackground.SetActive(false);
                }
            }
        }
    }
}
