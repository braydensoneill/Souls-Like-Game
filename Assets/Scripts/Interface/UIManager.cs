using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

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
        private GameObject handChoiceDialog;
        private TextMeshProUGUI handChoiceTitle;
        private TextMeshProUGUI handChoiceDescription;
        private Button mainHandChoice;
        private WeaponItem pendingEquipment;
        private GameObject previousSelection;

        private void Start()
        {
            weaponInventorySlots = weaponInventorySlotsParent.GetComponentsInChildren<WeaponInventorySlot>();
            equipmentWindowUI.LoadWeaponsOnEquipmentScreen(playerInventory);
            Cursor.visible = false;
        }

        public void UpdateWeaponInventorySlots()
        {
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
            leftPanel.SetActive(true);
            Cursor.visible = true;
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
            leftPanel.SetActive(false);
            Cursor.visible = false;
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
        }

        public void ShowEquipmentHandChoice(WeaponItem weapon)
        {
            if (weapon == null || !leftPanel.activeInHierarchy) return;
            if (handChoiceDialog == null) CreateHandChoiceDialog();
            pendingEquipment = weapon; // Capture the item, not a potentially recycled inventory row.
            previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            handChoiceTitle.text = "Equip " + weapon.itemName;
            handChoiceDescription.text = "Choose a hand. The item currently in that hand will be replaced.";
            handChoiceDialog.SetActive(true);
            handChoiceDialog.transform.SetAsLastSibling();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(mainHandChoice.gameObject);
        }

        private void ConfirmEquipmentHand(bool offHand)
        {
            WeaponItem chosen = pendingEquipment;
            CancelEquipmentHandChoice();
            if (chosen == null || !leftPanel.activeInHierarchy || !playerInventory.weaponsInventory.Contains(chosen)) return;
            playerInventory.EquipWeapon(chosen, offHand);
            RefreshEquipmentUI();
        }

        public void CancelEquipmentHandChoice()
        {
            pendingEquipment = null;
            if (handChoiceDialog == null || !handChoiceDialog.activeSelf) return;
            handChoiceDialog.SetActive(false);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null);
            previousSelection = null;
        }

        private void Update()
        {
            if (handChoiceDialog == null || !handChoiceDialog.activeSelf) return;
            if (!leftPanel.activeInHierarchy ||
                (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame))
                CancelEquipmentHandChoice();
        }

        private void OnDisable()
        {
            CancelEquipmentHandChoice();
        }

        private void CreateHandChoiceDialog()
        {
            Canvas root = leftPanel.GetComponentInParent<Canvas>().rootCanvas;
            handChoiceDialog = new GameObject("Equipment Hand Choice", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(Image));
            var overlay = handChoiceDialog.GetComponent<RectTransform>();
            overlay.SetParent(root.transform, false);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            var canvas = handChoiceDialog.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = root.sortingOrder + 100;
            handChoiceDialog.GetComponent<Image>().color = new Color(0, 0, 0, 0.7f);

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            panel.SetParent(overlay, false);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(420, 320);
            panel.GetComponent<Image>().color = new Color(0.075f, 0.085f, 0.105f, 1);
            handChoiceTitle = CreateDialogText(panel, "Title", new Vector2(0, 118), new Vector2(380, 45), 24);
            handChoiceDescription = CreateDialogText(panel, "Description", new Vector2(0, 65), new Vector2(370, 55), 16);
            handChoiceDescription.color = new Color(0.75f, 0.78f, 0.82f);
            mainHandChoice = CreateDialogButton(panel, "Main hand", 7, () => ConfirmEquipmentHand(false));
            Button offHand = CreateDialogButton(panel, "Off hand", -50, () => ConfirmEquipmentHand(true));
            Button cancel = CreateDialogButton(panel, "Cancel", -107, CancelEquipmentHandChoice);
            Button[] buttons = { mainHandChoice, offHand, cancel };
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnUp = buttons[(i + 2) % 3], selectOnDown = buttons[(i + 1) % 3] };
            handChoiceDialog.SetActive(false);
        }

        private static TextMeshProUGUI CreateDialogText(Transform parent, string name, Vector2 position, Vector2 size, float fontSize)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.rectTransform.SetParent(parent, false);
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            text.rectTransform.anchoredPosition = position;
            text.rectTransform.sizeDelta = size;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private static Button CreateDialogButton(Transform parent, string label, float y, UnityEngine.Events.UnityAction action)
        {
            var button = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<Button>();
            var rect = button.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0, y);
            rect.sizeDelta = new Vector2(365, 45);
            button.targetGraphic = button.GetComponent<Image>();
            var colors = button.colors;
            colors.normalColor = new Color(0.17f, 0.20f, 0.25f);
            colors.highlightedColor = colors.selectedColor = new Color(0.29f, 0.37f, 0.47f);
            colors.pressedColor = new Color(0.12f, 0.16f, 0.22f);
            button.colors = colors;
            button.onClick.AddListener(action);
            CreateDialogText(rect, "Label", Vector2.zero, new Vector2(345, 40), 20).text = label;
            return button;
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
