using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UIColours = BON.ColourCodes.Interface;

namespace BON
{
    public class InventoryMenuUI : MonoBehaviour
    {
        private static Color Muted => UIColours.Muted;
        private static Color Paper => UIColours.Text;
        private static readonly string[] Pages = { "Journal", "Inventory", "Skills", "System" };
        private static readonly InventorySymbol.Kind[] CategorySymbols =
        {
            InventorySymbol.Kind.Sword, InventorySymbol.Kind.Bow, InventorySymbol.Kind.Spellbook,
            InventorySymbol.Kind.Chest, InventorySymbol.Kind.Potion, InventorySymbol.Kind.Materials
        };
        private UIManager manager;
        private PlayerInventory inventory;
        private PlayerStats stats;
        private RectTransform layout, listPage, systemPage, detailStats, attributesPanel;
        private TextMeshProUGUI playerSummary;
        private RectTransform header, body, footer;
        private const float ListLeft = 64, ScrollCenter = 744;
        internal const float CornerRadius = 6;
        private InventoryRowScroll scroll;
        private RectTransform focusPrompt;
        private Image dpadLeft, dpadRight;
        private int returnRow = -1;
        private bool ModelFocused => EventSystem.current != null && EventSystem.current.currentSelectedGameObject == preview.gameObject;
        private InventoryPlayerPreview preview;
        private InventoryLoadoutUI loadout;
        private Button loadoutToggle;
        private RectTransform toggleKnob;
        private Image toggleTrack;
        private InventorySymbol toggle2D, toggle3D;
        private static float ToggleKnobX(bool twoDimensional) => twoDimensional ? 4 : 64;
        public float LoadoutKnobTargetX => ToggleKnobX(showLoadout);
        private bool showLoadout;
        private const float ListWidth = ListLeft + 728;
        public bool IsLoadout2D => showLoadout;
        private TextMeshProUGUI title, empty, currency, weight, healthText, manaText;
        private Image healthFill, manaFill;
        private readonly List<Button> mainTabs = new List<Button>();
        private readonly List<Button> categoryTabs = new List<Button>();
        private readonly List<Graphic> categoryGraphics = new List<Graphic>();
        private float lastLayoutHeight = -1;
        private readonly List<Button> rows = new List<Button>();
        private List<InventoryStack> entries = new List<InventoryStack>();
        private InventoryCategory category;
        private int mainTab = 1, selected = -1;
        private bool refreshPending;
        private float refreshHeaderAt;
        private CursorLockMode previousLock;
        private InputAction navigationAction;
        private readonly List<(int index, InputBinding original)> suppressedBindings = new List<(int, InputBinding)>(12);
        private bool previousCursor;
        public int CurrentTab => mainTab;
        public bool DetailsVisible => detailStats.gameObject.activeSelf;

        public static InventoryMenuUI Create(UIManager owner)
        {
            var go = new GameObject("Inventory Menu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.SetActive(false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 20;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var menu = go.AddComponent<InventoryMenuUI>();
            menu.manager = owner; menu.inventory = owner.playerInventory;
            menu.stats = owner.playerInventory.GetComponent<PlayerStats>();
            menu.Build();
            menu.inventory.InventoryChanged += menu.Refresh;
            return menu;
        }

        private void Build()
        {
            var backdrop = Box(transform, "Input blocker", 0, 0, 0, 0, Color.clear);
            backdrop.anchorMin = Vector2.zero; backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
            backdrop.GetComponent<Image>().raycastTarget = true;
            layout = Rect(transform, "Layout", 0, 0, 1600, 900);
            layout.anchorMin = new Vector2(.5f, 0); layout.anchorMax = new Vector2(.5f, 1);
            layout.pivot = new Vector2(.5f, .5f); layout.sizeDelta = new Vector2(1600, 0);
            layout.anchoredPosition = Vector2.zero;

            header = Rect(layout, "Header", 0, 0, 0, 114);
            header.anchorMin = new Vector2(0, 1); header.anchorMax = Vector2.one;
            body = Rect(layout, "Body", 0, 0, 0, 0);
            body.anchorMin = Vector2.zero; body.anchorMax = Vector2.one;
            body.offsetMin = new Vector2(0, 132); body.offsetMax = new Vector2(0, -114);
            footer = Rect(layout, "Footer", 0, 0, 0, 132);
            footer.anchorMin = Vector2.zero; footer.anchorMax = new Vector2(1, 0);
            footer.pivot = Vector2.zero;

            for (int i = 0; i < Pages.Length; i++)
            {
                int tab = i;
                mainTabs.Add(Button(header, Pages[i], 269 + i * 270, 28, 252, 56, () => SwitchTab(tab)));
                mainTabs[i].navigation = new Navigation { mode = Navigation.Mode.None };
                StyleTab(mainTabs[i]);
            }
            Arrow(header, "Previous page", 219, 28, "‹", () => SwitchTab(mainTab - 1));
            Arrow(header, "Next page", 1341, 28, "›", () => SwitchTab(mainTab + 1));
            // Anchor to the full canvas, not the centered 1600-unit content layout.
            var headerRule = Box(transform, "Header rule", 0, header.sizeDelta.y - 1, 0, 1, UIColours.Border);
            headerRule.anchorMax = Vector2.one;
            listPage = Rect(body, "Inventory page", ListLeft, 10, 752, 612);
            Arrow(listPage, "Previous category", 0, 0, "‹", () => CycleCategory(-1));
            Arrow(listPage, "Next category", 688, 0, "›", () => CycleCategory(1));
            var edge = Box(listPage, "Scroll border", ScrollCenter - .5f, 0, 1, 0, UIColours.Border);
            edge.anchorMin = Vector2.zero; edge.anchorMax = Vector2.up;
            edge.offsetMin = new Vector2(ScrollCenter - .5f, -20); edge.offsetMax = new Vector2(ScrollCenter + .5f, 10);
            string[] categories = { "Melee", "Range", "Magic", "Armour", "Consumables", "Materials" };
            for (int i = 0; i < categories.Length; i++)
            {
                int tab = i;
                var button = Button(listPage, categories[i], 42 + i * 108, 0, 104, 56, () => SwitchCategory((InventoryCategory)tab));
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                StyleTab(button);
                button.GetComponentInChildren<TextMeshProUGUI>().gameObject.SetActive(false);
                categoryGraphics.Add(Symbol(button.transform, "Category icon", CategorySymbols[i], 31, 3, 42));
                Box(button.transform, "Active category", 34, 51, 36, 2, Color.clear);
                categoryTabs.Add(button);
            }
            var viewport = Box(listPage, "List viewport", -ListLeft, 64, ListWidth, 544, Color.clear);
            viewport.GetComponent<Image>().raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<InventoryListFocus>().menu = this;
            scroll = viewport.gameObject.AddComponent<InventoryRowScroll>();
            scroll.viewport = viewport; scroll.content = Rect(viewport, "Items", 0, 0, ListWidth, 544);
            scroll.horizontal = false; scroll.vertical = true; scroll.inertia = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            CreateScrollbar();
            BuildFocusPrompt();
            empty = Text(viewport, "Empty category", 0, 0, 728, 60, 22, TextAlignmentOptions.Center);
            empty.rectTransform.anchorMin = empty.rectTransform.anchorMax = empty.rectTransform.pivot = new Vector2(.5f, .5f);
            empty.text = "This list is empty";
            empty.color = Muted;

            attributesPanel = BottomPanel("Attributes", 64, 752);
            // Two evenly spaced rows: [icon][bar][count] ... [count][icon], centred on the same lines.
            healthFill = ResourceBar("Hitpoints", AttributeRowTop, UIColours.Hitpoints, InventorySymbol.Kind.Heart, out healthText);
            manaFill = ResourceBar("Mana", AttributeRowBottom, UIColours.Mana, InventorySymbol.Kind.Mana, out manaText);
            var coins = Symbol(attributesPanel, "Coins", InventorySymbol.Kind.Coins, 0, AttributeRowTop - 14, 28);
            AnchorRight(coins.rectTransform, 18, AttributeRowTop - 14); coins.color = UIColours.Accent;
            currency = Text(attributesPanel, "Currency", 0, AttributeRowTop - 15, 140, 30, 20, TextAlignmentOptions.Right);
            AnchorRight(currency.rectTransform, 54, AttributeRowTop - 15);
            var carryWeight = Symbol(attributesPanel, "Carry weight", InventorySymbol.Kind.Weight, 0, AttributeRowBottom - 14, 28);
            AnchorRight(carryWeight.rectTransform, 18, AttributeRowBottom - 14); carryWeight.color = UIColours.Accent;
            weight = Text(attributesPanel, "Encumbrance", 0, AttributeRowBottom - 15, 140, 30, 20, TextAlignmentOptions.Right);
            AnchorRight(weight.rectTransform, 54, AttributeRowBottom - 15);

            var description = BottomPanel("Description", 866, 670);
            title = Text(description, "Title", 24, 14, 622, 40, 28, TextAlignmentOptions.Left);
            playerSummary = Text(description, "Player summary", 24, 64, 622, 32, 20, TextAlignmentOptions.Left);
            detailStats = Rect(description, "Item stats", 24, 64, 622, 32);
            detailStats.gameObject.SetActive(false);
            var footerRule = Box(transform, "Footer rule", 0, -footer.sizeDelta.y, 0, 1, UIColours.Border);
            footerRule.anchorMin = Vector2.zero; footerRule.anchorMax = Vector2.right;

            var portrait = Rect(body, "Equipped character", 872, 0, 664, 748);
            portrait.gameObject.AddComponent<RawImage>();
            preview = portrait.gameObject.AddComponent<InventoryPlayerPreview>();
            preview.Initialize(inventory);

            var loadoutRect = Rect(body, "Loadout 2D", 872, 0, 664, 748);
            loadout = loadoutRect.gameObject.AddComponent<InventoryLoadoutUI>();
            loadout.Initialize(inventory, this);
            loadoutToggle = Button(body, "Loadout toggle", 1432, 12, 104, 44, () => SetLoadoutMode(!showLoadout));
            loadoutToggle.GetComponentInChildren<TextMeshProUGUI>().gameObject.SetActive(false);
            loadoutToggle.navigation = new Navigation { mode = Navigation.Mode.None };
            // Day/night-style switch: square (2D) on the left, cube (3D) on the right.
            var track = Box(loadoutToggle.transform, "Track", 0, 0, 104, 44, UIColours.HeaderFooterGlass);
            toggleTrack = track.GetComponent<Image>();
            track.gameObject.AddComponent<UIRoundedCorners>().Radius = 22;
            var trackFrame = Box(track, "Frame", 0, 0, 104, 44, Color.white).gameObject.AddComponent<UIRoundedCorners>();
            trackFrame.Radius = 22; trackFrame.Border = 1;
            // Only the rim responds to the pointer; the fill always communicates the current mode.
            loadoutToggle.targetGraphic = trackFrame.GetComponent<Image>();
            var rim = loadoutToggle.colors;
            rim.normalColor = rim.selectedColor = UIColours.Border;
            rim.highlightedColor = UIColours.Accent;
            rim.pressedColor = Paper;
            rim.fadeDuration = .1f;
            loadoutToggle.colors = rim;
            toggleKnob = Box(track, "Knob", ToggleKnobX(showLoadout), 4, 36, 36, UIColours.Accent);
            toggleKnob.gameObject.AddComponent<UIRoundedCorners>().Radius = 18;
            toggle2D = Symbol(track, "2D icon", InventorySymbol.Kind.Square2D, 12, 12, 20);
            toggle3D = Symbol(track, "3D icon", InventorySymbol.Kind.Cube3D, 70, 10, 24);

            systemPage = Rect(body, "System page", 0, 0, 600, 60);
            systemPage.anchorMin = systemPage.anchorMax = systemPage.pivot = new Vector2(.5f, .5f);
            Text(systemPage, "Placeholder", 0, 0, 600, 60, 22, TextAlignmentOptions.Center).text = "System settings unavailable";
            systemPage.gameObject.SetActive(false);
            gameObject.AddComponent<UIFrostedGlass>().Initialize(Camera.main, header, body, footer, ListLeft + ScrollCenter);
            // The glass spans the screen edge to the scrollbar, including the widescreen gutter.
            var categoryRule = Box(body.Find("Frosted glass"), "Category rule", 0, 60 - listPage.anchoredPosition.y, 0, 1, UIColours.Border);
            categoryRule.anchorMax = Vector2.one;
            ApplyResponsiveLayout();
        }

        private void HandPair(Transform parent, WeaponItem weapon, float x, int index = -1)
        {
            if (weapon.isUnarmed || weapon.isAmmunition) return;
            var pair = Rect(parent, "Hands", x, 0, ListLeft, 40);
            pair.anchorMin = pair.anchorMax = pair.pivot = new Vector2(0, .5f);
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                var hit = Box(pair, left ? "Left" : "Right", side * 32, 0, 32, 40, Color.clear);
                var icon = Symbol(hit, "Palm", InventorySymbol.Kind.EmptyHand, 4, 8, 24);
                if (left) icon.rectTransform.localScale = new Vector3(-1, 1, 1);
                icon.rectTransform.pivot = new Vector2(.5f, .5f);
                icon.rectTransform.anchoredPosition = new Vector2(16, -20);
                if (index < 0 || weapon.isTwoHand) continue;
                var image = hit.GetComponent<Image>();
                image.raycastTarget = true;
                var button = hit.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => ChooseHand(index, left));
            }
            PaintHands(pair, weapon);
        }

        private void PaintHands(Transform pair, WeaponItem weapon)
        {
            bool left = inventory.UsesLeftHand(weapon);
            for (int side = 0; side < 2; side++)
            {
                var icon = pair.GetChild(side).GetComponentInChildren<InventorySymbol>(true);
                bool filled = weapon.isTwoHand || left == (side == 0);
                icon.symbol = filled ? InventorySymbol.Kind.FilledHand : InventorySymbol.Kind.EmptyHand;
                icon.color = filled ? Paper : Muted;
                icon.SetVerticesDirty();
            }
        }

        private void ChooseHand(int index, bool left)
        {
            if (index < 0 || index >= entries.Count || entries[index].item is not WeaponItem weapon ||
                weapon.isTwoHand || weapon.isAmmunition || weapon.isUnarmed) return;
            bool move = IsEquipped(weapon) && inventory.UsesLeftHand(weapon) != left;
            inventory.ChooseHand(weapon, left);
            PaintHands(rows[index].transform.Find("Hands"), weapon);
            SelectItem(index, true);
            if (move) manager.RefreshEquipmentUI();
        }

        private RectTransform BottomPanel(string name, float x, float width)
        {
            var panel = Rect(footer, name, 0, 0, width, 112);
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.zero;
            panel.anchoredPosition = new Vector2(x, 20);
            return panel;
        }

        private static void Arrow(Transform parent, string name, float x, float y, string glyph, UnityEngine.Events.UnityAction click)
        {
            var arrow = Button(parent, name, x, y, 40, 56, click);
            arrow.navigation = new Navigation { mode = Navigation.Mode.None };
            StyleTab(arrow);
            var label = arrow.GetComponentInChildren<TextMeshProUGUI>();
            label.text = glyph; label.enableAutoSizing = false; label.fontSize = 34; label.color = UIColours.Accent;
        }

        private static void StyleTab(Button button)
        {
            button.GetComponent<Image>().color = Color.white;
            button.gameObject.AddComponent<UIRoundedCorners>().Radius = CornerRadius;
            var colors = button.colors;
            colors.normalColor = colors.selectedColor = Color.clear;
            colors.highlightedColor = colors.pressedColor = UIColours.Selection;
            colors.fadeDuration = .08f;
            button.colors = colors;
        }

        private static void AnchorRight(RectTransform rect, float inset, float y)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-inset, -y);
        }

        private void ApplyResponsiveLayout()
        {
            float height = Mathf.Max(900, layout.rect.height);
            lastLayoutHeight = height;
            float listHeight = height - 340;
            scroll.visibleRows = Mathf.Max(1, Mathf.FloorToInt(listHeight / 68));
            scroll.rowHeight = listHeight / scroll.visibleRows;
            listPage.sizeDelta = new Vector2(752, 64 + listHeight);
            scroll.viewport.sizeDelta = new Vector2(ListWidth, listHeight);
            scroll.content.sizeDelta = new Vector2(ListWidth, Mathf.Max(listHeight, scroll.itemCount * scroll.rowHeight));
            var track = scroll.verticalScrollbar.GetComponent<RectTransform>();
            track.sizeDelta = new Vector2(16, listHeight);
            focusPrompt.anchoredPosition = new Vector2(ScrollCenter + 11, -64 - listHeight * .5f + 21);
            track.Find("Track").GetComponent<RectTransform>().sizeDelta = new Vector2(2, listHeight);
            track.Find("Sliding area").GetComponent<RectTransform>().sizeDelta = new Vector2(4, listHeight);
            LayoutRows(scroll.content);
            scroll.SetRow(scroll.FirstRow);
            var portrait = preview.GetComponent<RectTransform>();
            portrait.sizeDelta = new Vector2(664, height - 266);
            preview.SetViewportAspect(portrait.sizeDelta.x / portrait.sizeDelta.y);
            loadout.GetComponent<RectTransform>().sizeDelta = portrait.sizeDelta;
        }

        private void LayoutRows(Transform parent)
        {
            foreach (Transform child in parent)
            {
                var row = child.GetComponent<InventoryGridCell>();
                if (row == null) continue;
                var rect = child.GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2(ListLeft, -row.index * scroll.rowHeight);
                rect.sizeDelta = new Vector2(728, scroll.rowHeight);
                var label = child.Find("Label").GetComponent<RectTransform>();
                label.sizeDelta = new Vector2(440, scroll.rowHeight);
                child.Find("Thumbnail").GetComponent<RectTransform>().anchoredPosition = new Vector2(8, -(scroll.rowHeight - 60) / 2);
                var extra = child.Find("Quantity") ?? child.Find("Slot");
                if (extra != null) extra.GetComponent<RectTransform>().sizeDelta = new Vector2(164, scroll.rowHeight);
            }
        }

        private void LateUpdate()
        {
            if (!Mathf.Approximately(lastLayoutHeight, Mathf.Max(900, layout.rect.height))) ApplyResponsiveLayout();
            // Slide the switch knob towards the active mode.
            var knob = toggleKnob.anchoredPosition;
            knob.x = Mathf.Lerp(knob.x, ToggleKnobX(showLoadout), 1 - Mathf.Exp(-Time.unscaledDeltaTime * 18));
            toggleKnob.anchoredPosition = knob;
            bool visible = mainTab == 1 && !showLoadout && Gamepad.current != null;
            focusPrompt.gameObject.SetActive(visible);
            if (visible)
            {
                dpadLeft.color = ModelFocused ? UIColours.Accent : UIColours.PanelStrong;
                dpadRight.color = ModelFocused ? UIColours.PanelStrong : UIColours.Accent;
            }
        }

        private void BuildFocusPrompt()
        {
            focusPrompt = Rect(listPage, "D-pad focus", 0, 0, 42, 42);
            Box(focusPrompt, "Vertical", 14, 0, 14, 42, UIColours.PanelStrong);
            Box(focusPrompt, "Horizontal", 0, 14, 42, 14, UIColours.PanelStrong);
            dpadLeft = Box(focusPrompt, "Left", 0, 14, 14, 14, UIColours.PanelStrong).GetComponent<Image>();
            dpadRight = Box(focusPrompt, "Right", 28, 14, 14, 14, UIColours.Accent).GetComponent<Image>();
            Text(focusPrompt, "Inventory", 0, 9, 14, 24, 18, TextAlignmentOptions.Center).text = "‹";
            Text(focusPrompt, "Player", 28, 9, 14, 24, 18, TextAlignmentOptions.Center).text = "›";
            focusPrompt.gameObject.SetActive(false);
        }

        private void HandleInventoryFocus(Gamepad pad, Keyboard keyboard)
        {
            if (EventSystem.current == null) return;
            var target = EventSystem.current.currentSelectedGameObject;
            var cell = target != null ? target.GetComponent<InventoryGridCell>() : null;
            if (!showLoadout && pad != null && pad.dpad.right.wasPressedThisFrame && !ModelFocused)
            {
                returnRow = cell != null ? cell.index : selected;
                ClearHighlight(); // Remove the item preview so the right stick controls the character.
                Focus(preview.gameObject);
            }
            else if (ModelFocused && (pad == null || pad.dpad.left.wasPressedThisFrame))
            {
                if (returnRow >= 0 && returnRow < rows.Count) Focus(rows[returnRow].gameObject);
                else if (rows.Count > 0) FocusFirstItem();
                else Focus(scroll.gameObject);
            }
            else if (cell != null && entries[cell.index].item is WeaponItem weapon)
            {
                if (pad != null && pad.buttonWest.wasPressedThisFrame) ChooseHand(cell.index, !inventory.UsesLeftHand(weapon));
                else if (keyboard != null && keyboard.leftArrowKey.wasPressedThisFrame) ChooseHand(cell.index, true);
                else if (keyboard != null && keyboard.rightArrowKey.wasPressedThisFrame) ChooseHand(cell.index, false);
            }
        }

        private void CreateScrollbar()
        {
            var track = Box(listPage, "Scrollbar", ScrollCenter - 8, 64, 16, 544, Color.clear);
            track.GetComponent<Image>().raycastTarget = true;
            Box(track, "Track", 7, 0, 2, 544, UIColours.Border);
            var area = Rect(track, "Sliding area", 6, 0, 4, 544);
            var handle = Box(area, "Handle", 0, 0, 0, 0, UIColours.Accent);
            handle.anchorMin = Vector2.zero; handle.anchorMax = Vector2.one;
            handle.offsetMin = handle.offsetMax = Vector2.zero;
            var scrollbar = track.gameObject.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handle; scrollbar.targetGraphic = handle.GetComponent<Image>();
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        // Attribute row centre lines (from the panel top) and bar geometry.
        private const float AttributeRowTop = 36, AttributeRowBottom = 76, BarLeft = 54, BarWidth = 360, BarHeight = 8;

        private Image ResourceBar(string name, float centre, Color colour, InventorySymbol.Kind kind, out TextMeshProUGUI label)
        {
            var icon = Symbol(attributesPanel, name + " icon", kind, 18, centre - 12, 24);
            icon.color = colour;
            var back = Box(attributesPanel, name + " bar", BarLeft, centre - BarHeight * .5f, BarWidth, BarHeight, UIColours.ResourceTrack);
            back.gameObject.AddComponent<UIRoundedCorners>().Radius = BarHeight * .5f;
            var fill = Box(back, "Fill", 0, 0, BarWidth, BarHeight, colour);
            fill.gameObject.AddComponent<UIRoundedCorners>().Radius = BarHeight * .5f;
            label = Text(attributesPanel, name + " value", BarLeft + BarWidth + 12, centre - 12, 120, 24, 18, TextAlignmentOptions.Left);
            return fill.GetComponent<Image>();
        }

        private void OnEnable()
        {
            // Reserve WASD and both sticks for movement and preview, leaving arrows and D-pad for UI.
            var events = EventSystem.current;
            if (events == null || !events.TryGetComponent<InputSystemUIInputModule>(out var module) || module.move == null) return;
            navigationAction = module.move.action;
            if (navigationAction == null) return;
            for (int i = 0; i < navigationAction.bindings.Count; i++)
            {
                var binding = navigationAction.bindings[i];
                string path = binding.effectivePath?.ToLowerInvariant();
                if (string.IsNullOrEmpty(path)) continue;
                // Navigate can bind a whole stick or individual directions on a composite.
                if (path is not ("<keyboard>/w" or "<keyboard>/a" or "<keyboard>/s" or "<keyboard>/d" or
                    "<gamepad>/leftstick" or "<gamepad>/rightstick") &&
                    !path.StartsWith("<gamepad>/leftstick/") && !path.StartsWith("<gamepad>/rightstick/")) continue;
                suppressedBindings.Add((i, binding));
                binding.overridePath = string.Empty;
                navigationAction.ApplyBindingOverride(i, binding);
            }
        }

        private void OnDisable()
        {
            foreach (var binding in suppressedBindings)
                navigationAction.ApplyBindingOverride(binding.index, binding.original);
            suppressedBindings.Clear();
            navigationAction = null;
        }

        public void Show()
        {
            if (!gameObject.activeSelf) { previousLock = Cursor.lockState; previousCursor = Cursor.visible; }
            gameObject.SetActive(true); Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            Canvas.ForceUpdateCanvases(); ApplyResponsiveLayout();
            SwitchTab(mainTab); preview.RefreshEquipment(); RefreshHeader();
        }
        public void Hide()
        {
            if (!gameObject.activeSelf) return;
            gameObject.SetActive(false); Cursor.lockState = previousLock; Cursor.visible = previousCursor;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
        public void SwitchTab(int tab)
        {
            mainTab = (tab + Pages.Length) % Pages.Length;
            ClearHighlight();
            for (int i = 0; i < mainTabs.Count; i++)
            {
                bool active = i == mainTab;
                var text = mainTabs[i].GetComponentInChildren<TextMeshProUGUI>();
                text.enableAutoSizing = false; text.fontSize = active ? 34 : 23;
                text.color = active ? UIColours.Accent : Muted;
            }
            listPage.gameObject.SetActive(mainTab == 1);
            body.Find("Frosted glass").gameObject.SetActive(mainTab == 1);
            systemPage.gameObject.SetActive(mainTab == 3);
            SetLoadoutMode(showLoadout);
            if (mainTab == 1) RefreshItems();
            else Focus(null);
        }

        public void SetLoadoutMode(bool twoDimensional)
        {
            showLoadout = twoDimensional;
            preview.gameObject.SetActive(mainTab == 1 && !showLoadout);
            loadout.gameObject.SetActive(mainTab == 1 && showLoadout);
            loadoutToggle.gameObject.SetActive(mainTab == 1);
            toggleTrack.color = showLoadout ? UIColours.InventoryGlass : UIColours.HeaderFooterGlass;
            toggle2D.color = showLoadout ? UIColours.ToggleIconActive : Paper;
            toggle3D.color = showLoadout ? Paper : UIColours.ToggleIconActive;
            loadout.Refresh();
            ClearHighlight();
            if (showLoadout && mainTab == 1) loadout.FocusMainHand();
        }

        private void CycleCategory(int step)
        {
            int count = categoryTabs.Count;
            SwitchCategory((InventoryCategory)(((int)category + count + step) % count));
        }

        public void SwitchCategory(InventoryCategory next)
        {
            category = next; ClearHighlight(); scroll.SetRow(0); RefreshItems();
        }
        public void RefreshItems()
        {
            ClearRows(scroll.content);
            entries = inventory.GetItems(category);
            scroll.itemCount = entries.Count;
            scroll.content.sizeDelta = new Vector2(ListWidth, Mathf.Max(scroll.viewport.rect.height, entries.Count * scroll.rowHeight));
            for (int i = 0; i < categoryTabs.Count; i++)
            {
                categoryGraphics[i].color = i == (int)category ? UIColours.Accent : Muted;
                categoryTabs[i].transform.Find("Active category").GetComponent<Image>().color = i == (int)category ? UIColours.Accent : Color.clear;
            }
            empty.gameObject.SetActive(entries.Count == 0);
            for (int i = 0; i < entries.Count; i++)
            {
                int index = i;
                CreateRow(scroll.content, entries[i].item, i, entries[i].quantity, null, () => ActivateItem(index));
            }
            LayoutRows(scroll.content); WireRows(); scroll.SetRow(scroll.FirstRow);
            if (mainTab == 1) Focus(scroll.gameObject);
        }

        private void ClearRows(Transform parent)
        {
            ClearHighlight();
            foreach (Transform child in parent) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            rows.Clear();
        }
        internal static InventorySymbol.Kind TypeIcon(Item item)
        {
            if (item.isAmmunition) return InventorySymbol.Kind.Arrow;
            if (item is Spell) return InventorySymbol.Kind.Scroll;
            // Existing item assets encode the family in their stable asset name; custom items may only have a display name.
            bool Named(string type) => item.name.IndexOf(type, System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                (item.itemName != null && item.itemName.IndexOf(type, System.StringComparison.OrdinalIgnoreCase) >= 0);
            if (Named("scroll")) return InventorySymbol.Kind.Scroll;
            if (item is WeaponItem gear)
            {
                if (gear.isShield) return InventorySymbol.Kind.Shield;
                if (gear.isBow) return InventorySymbol.Kind.Bow;
                if (gear.isSpellCaster || gear.isFaithCaster || gear.isPyroCaster || Named("staff")) return InventorySymbol.Kind.Staff;
                if (Named("axe")) return gear.isTwoHand ? InventorySymbol.Kind.GreatAxe : InventorySymbol.Kind.Axe;
                if (Named("mace")) return gear.isTwoHand ? InventorySymbol.Kind.GreatMace : InventorySymbol.Kind.Mace;
                if (Named("shortsword") || Named("short sword")) return InventorySymbol.Kind.ShortSword;
                if (gear.inventoryCategory == InventoryCategory.Melee)
                    return gear.isTwoHand ? InventorySymbol.Kind.GreatSword : InventorySymbol.Kind.LongSword;
            }
            return CategorySymbols[(int)item.inventoryCategory];
        }

        private void CreateRow(Transform parent, Item item, int index, int quantity, string slot, UnityEngine.Events.UnityAction click)
        {
            var button = Button(parent, "Item " + index, ListLeft, index * scroll.rowHeight, 728, scroll.rowHeight, click);
            if (item is WeaponItem weapon) HandPair(button.transform, weapon, -ListLeft, index);
            button.transition = Selectable.Transition.None; // Row styles own the exact shared fill colour.
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.text = item != null ? item.itemName : "Empty";
            label.alignment = TextAlignmentOptions.Left;
            label.rectTransform.anchoredPosition = new Vector2(100, 0);
            label.rectTransform.sizeDelta = new Vector2(440, scroll.rowHeight);
            label.enableAutoSizing = false; label.fontSize = 22;
            var thumb = Box(button.transform, "Thumbnail", 8, 4, 60, 60, Color.clear);
            var glyph = Symbol(thumb, "Icon", TypeIcon(item), 10, 10, 40);
            glyph.color = Paper;
            if (item is WeaponItem gear && !gear.isShield && !gear.isBow && !gear.isAmmunition)
                glyph.rectTransform.localRotation = Quaternion.Euler(0, 0, -35);
            glyph.rectTransform.pivot = new Vector2(.5f, .5f);
            glyph.rectTransform.anchoredPosition = new Vector2(30, -30);
            bool equipped = item != null && IsEquipped(item);
            // Equipped and hovered rows share identical inset geometry.
            var highlight = Box(button.transform, "Equipped highlight", 0, 0, 0, 0, UIColours.EquippedRow);
            highlight.anchorMin = Vector2.zero; highlight.anchorMax = Vector2.one;
            highlight.offsetMin = new Vector2(0, 4); highlight.offsetMax = new Vector2(-12, -4);
            highlight.SetAsFirstSibling();
            var fill = highlight.gameObject.AddComponent<UIRoundedCorners>(); fill.Radius = CornerRadius; fill.RightAlpha = .2f;
            var frame = Box(highlight, "Frame", 0, 0, 0, 0, UIColours.EquippedFrame);
            frame.anchorMin = Vector2.zero; frame.anchorMax = Vector2.one; frame.offsetMin = frame.offsetMax = Vector2.zero;
            var outline = frame.gameObject.AddComponent<UIRoundedCorners>(); outline.Radius = CornerRadius; outline.Border = 1; outline.RightAlpha = .25f;
            highlight.gameObject.SetActive(equipped);
            button.GetComponent<Image>().color = Color.clear;
            if (slot != null)
            {
                var slotLabel = Text(button.transform, "Slot", 548, 0, 164, 76, 16, TextAlignmentOptions.Right);
                slotLabel.text = slot; slotLabel.color = Muted;
            }
            else if (item != null && item.MaxStack > 1)
                Text(button.transform, "Quantity", 550, 0, 162, 76, 20, TextAlignmentOptions.Right).text = "×" + quantity;
            var focus = button.gameObject.AddComponent<InventoryGridCell>(); focus.menu = this; focus.index = index;
            rows.Add(button);
        }
        private void WireRows()
        {
            for (int i = 0; i < rows.Count; i++)
                rows[i].navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnUp = rows[Mathf.Max(0, i - 1)], selectOnDown = rows[Mathf.Min(rows.Count - 1, i + 1)] };
                    loadout.SetReturnTarget(rows.Count > 0 ? rows[0] : null);
        }
        public void FocusFirstItem()
        {
            if (rows.Count > 0) Focus(rows[mainTab == 1 ? Mathf.Clamp(scroll.FirstRow, 0, rows.Count - 1) : 0].gameObject);
        }
        private bool IsEquipped(Item item) => item == inventory.rightWeapon || item == inventory.leftWeapon || item == inventory.currentSpell;
        private void SetFocusedRow(int index)
        {
            if (selected == index) return;
            StyleRow(selected, false);
            selected = index;
            StyleRow(selected, true);
        }

        private void StyleRow(int index, bool focused)
        {
            if (index < 0 || index >= rows.Count || rows[index] == null) return;
            var row = rows[index].transform;
            bool equipped = IsEquipped(entries[index].item);
            var highlight = row.Find("Equipped highlight");
            // Only idle equipment fades. Focus needs contrast all the way to the stack count.
            highlight.GetComponent<UIRoundedCorners>().RightAlpha = focused ? 1f : .2f;
            highlight.GetComponent<Image>().color = !focused ? UIColours.EquippedRow :
                equipped ? UIColours.EquippedRowSelected : UIColours.RowFocus;
            highlight.Find("Frame").gameObject.SetActive(equipped && !focused);
            highlight.gameObject.SetActive(equipped || focused);
            Color ink = focused ? UIColours.RowFocusInk : Paper;
            row.Find("Label").GetComponent<TextMeshProUGUI>().color = ink;
            row.Find("Thumbnail/Icon").GetComponent<InventorySymbol>().color = ink;
            var extra = row.Find("Quantity") ?? row.Find("Slot");
            if (extra != null) extra.GetComponent<TextMeshProUGUI>().color = !focused && extra.name == "Slot" ? Muted : ink;
        }
        public void SelectItem(int index, bool reveal)
        {
            if (index < 0 || index >= entries.Count) return;
            if (ModelFocused) Focus(scroll.gameObject);
            SetFocusedRow(index);
            if (reveal && mainTab == 1) scroll.Reveal(index);
            ShowDetails(entries[index].item);
        }
        public void ClearHighlight(int index = -1)
        {
            if (index >= 0 && selected != index) return;
            SetFocusedRow(-1);
            ShowDetails(null);
        }
        public void ActivateItem(int index)
        {
            if (index < 0 || index >= entries.Count) return;
            SelectItem(index, true);
            Item item = entries[index].item;
            if (IsEquipped(item))
            {
                if (item is WeaponItem equipped) inventory.UnequipWeapon(equipped);
                else if (item is Spell) inventory.UnequipSpell();
                manager.RefreshEquipmentUI();
                return;
            }
            if (item is WeaponItem weapon && !weapon.isUnarmed && !weapon.isAmmunition && inventory.Owns(weapon))
            {
                inventory.EquipWeapon(weapon, inventory.UsesLeftHand(weapon));
                manager.RefreshEquipmentUI();
            }
            else if (item is Spell spell) inventory.EquipSpell(spell);
        }
        internal void ShowSlotDetails(Item item)
        {
            if (mainTab != 1 || !showLoadout) return;
            if (item == null && selected >= 0 && selected < entries.Count) item = entries[selected].item;
            UpdateDescription(item);
        }

        private void ShowDetails(Item item)
        {
            preview.ShowItem(showLoadout ? null : item);
            UpdateDescription(item);
        }

        private void UpdateDescription(Item item)
        {
            playerSummary.gameObject.SetActive(item == null);
            detailStats.gameObject.SetActive(item != null);
            title.text = item == null ? "Player stats" : item.itemName;
            if (item == null) return;
            foreach (Transform child in detailStats) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            Stat(InventorySymbol.Kind.Weight, item.weight.ToString("0.##"), 0);
            if (item is WeaponItem weapon)
            {
                Stat(InventorySymbol.Kind.Sword, weapon.baseDamage.ToString(), 160);
                HandPair(detailStats, weapon, 320);
            }
            else if (item is Spell spell) Stat(InventorySymbol.Kind.Mana, spell.manaCost.ToString("0.#"), 160);
        }
        private void Stat(InventorySymbol.Kind symbol, string value, float x)
        {
            Symbol(detailStats, symbol.ToString(), symbol, x, 0, 28);
            Text(detailStats, "Value", x + 40, 0, 112, 30, 20, TextAlignmentOptions.Left).text = value;
        }
        public void Refresh() { refreshPending = true; preview.RefreshEquipment(); }
        private void Update()
        {
            if (refreshPending)
            {
                refreshPending = false;
                if (mainTab == 1) RefreshItems();
                loadout.Refresh();
            }
            if (Time.unscaledTime >= refreshHeaderAt) { RefreshHeader(); refreshHeaderAt = Time.unscaledTime + .2f; }
            var keyboard = Keyboard.current; var pad = Gamepad.current;
            if (pad != null && pad.leftShoulder.wasPressedThisFrame) SwitchTab(mainTab - 1);
            if (pad != null && pad.rightShoulder.wasPressedThisFrame) SwitchTab(mainTab + 1);
            if (pad != null && pad.rightStickButton.wasPressedThisFrame && mainTab == 1) SetLoadoutMode(!showLoadout);
            if (mainTab != 1) return;
            HandleInventoryFocus(pad, keyboard);
            if ((keyboard != null && keyboard.qKey.wasPressedThisFrame) || (pad != null && pad.leftTrigger.wasPressedThisFrame))
                CycleCategory(-1);
            if ((keyboard != null && keyboard.eKey.wasPressedThisFrame) || (pad != null && pad.rightTrigger.wasPressedThisFrame))
                CycleCategory(1);
        }
        private void RefreshHeader()
        {
            if (stats == null) return;
            playerSummary.text = $"Hitpoints level  {stats.health_Level:0.#}       Mana level  {stats.mana_Level:0.#}";
            healthFill.rectTransform.sizeDelta = new Vector2(BarWidth * Mathf.Clamp01(stats.getHealthCurrent() / Mathf.Max(1, stats.health_Max)), BarHeight);
            manaFill.rectTransform.sizeDelta = new Vector2(BarWidth * Mathf.Clamp01(stats.mana_Current / Mathf.Max(1, stats.mana_Max)), BarHeight);
            healthText.text = Counter(stats.getHealthCurrent(), stats.health_Max);
            manaText.text = Counter(stats.mana_Current, stats.mana_Max);
            currency.text = stats.gold_Current.ToString("N0");
            float carried = inventory.CarriedWeight;
            weight.text = carried.ToString("0.#") + " / " + inventory.carryCapacity.ToString("0.#");
            weight.fontStyle = carried > inventory.carryCapacity ? FontStyles.Bold : FontStyles.Normal;
            weight.color = carried > inventory.carryCapacity ? UIColours.Warning : Paper;
        }
        private static string Counter(float current, float max) =>
            Mathf.CeilToInt(current) + "<color=#" + ColorUtility.ToHtmlStringRGB(UIColours.Muted) + "> / " + Mathf.CeilToInt(max) + "</color>";
        private void OnDestroy() { if (inventory != null) inventory.InventoryChanged -= Refresh; }
        private static void Focus(GameObject target) { if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(target); }
        internal static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height); return rect;
        }
        internal static RectTransform Box(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            var rect = Rect(parent, name, x, y, width, height);
            var image = rect.gameObject.AddComponent<Image>(); image.color = color; image.raycastTarget = false; return rect;
        }
        private static InventorySymbol Symbol(Transform parent, string name, InventorySymbol.Kind kind, float x, float y, float size)
        {
            var symbol = Rect(parent, name, x, y, size, size).gameObject.AddComponent<InventorySymbol>();
            symbol.symbol = kind; symbol.color = UIColours.Accent; symbol.raycastTarget = false; return symbol;
        }
        internal static TextMeshProUGUI Text(Transform parent, string name, float x, float y, float width, float height, float size, TextAlignmentOptions alignment)
        {
            var text = Rect(parent, name, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = size; text.color = Paper; text.alignment = alignment; text.raycastTarget = false;
            text.overflowMode = TextOverflowModes.Ellipsis; return text;
        }
        internal static Button Button(Transform parent, string label, float x, float y, float width, float height, UnityEngine.Events.UnityAction click)
        {
            var rect = Box(parent, label, x, y, width, height, Color.clear);
            var image = rect.GetComponent<Image>(); image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            var text = Text(rect, "Label", 6, 0, width - 12, height, 19, TextAlignmentOptions.Center); text.text = label;
            text.enableAutoSizing = true; text.fontSizeMin = 14; text.fontSizeMax = 19;
            button.onClick.AddListener(click); return button;
        }
    }
}