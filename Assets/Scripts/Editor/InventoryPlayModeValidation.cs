using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace BON.Editor
{
    public static class InventoryPlayModeValidation
    {
        [MenuItem("Tools/Tests/Validate Inventory In Play Mode")]
        public static void Run()
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Enter Play mode first.");
            UIManager manager = UnityEngine.Object.FindFirstObjectByType<UIManager>();
            if (manager == null) throw new InvalidOperationException("Scene has no UIManager.");
            SessionState.SetString("InventorySmokeResult", "Running");
            manager.StartCoroutine(Guard(RunChecks(manager)));
        }

        private static IEnumerator Guard(IEnumerator checks)
        {
            // Simulated devices must reach the Game view even when the editor is not the foreground app.
            InputSettings settings = InputSystem.settings;
            var originalBackground = settings.backgroundBehavior;
            var originalEditorInput = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            try
            {
                while (true)
                {
                    bool next;
                    try { next = checks.MoveNext(); }
                    catch (Exception exception)
                    {
                        SessionState.SetString("InventorySmokeResult", "FAIL: " + exception);
                        Debug.LogException(exception);
                        yield break;
                    }
                    if (!next) yield break;
                    yield return checks.Current;
                }
            }
            finally
            {
                settings.backgroundBehavior = originalBackground;
                settings.editorInputBehaviorInPlayMode = originalEditorInput;
            }
        }

        private static IEnumerator RunChecks(UIManager manager)
        {
            PlayerInventory inventory = manager.playerInventory;
            List<WeaponItem> oldWeapons = inventory.weaponsInventory;
            List<InventoryStack> oldItems = inventory.itemsInventory;
            WeaponItem oldMain = inventory.rightWeapon, oldOff = inventory.leftWeapon;
            Spell oldSpell = inventory.currentSpell;
            var temporary = new List<Item>();
            Gamepad pad = null;
            Keyboard keyboard = null;
            int assertions = 0;
            Action<bool, string> check = (condition, name) =>
            {
                assertions++;
                if (!condition) throw new Exception(name);
            };
            manager.CloseLeftPanelWindows();
            int originalMask = Camera.main.cullingMask;
            bool originalForceIntoTexture = Camera.main.forceIntoRenderTexture;
            try
            {
                inventory.weaponsInventory = AssetDatabase.FindAssets("t:WeaponItem", new[] { "Assets/Data/Items" })
                    .Select(guid => AssetDatabase.LoadAssetAtPath<WeaponItem>(AssetDatabase.GUIDToAssetPath(guid)))
                    .Where(item => item != null && !item.isUnarmed).ToList();
                inventory.itemsInventory = new List<InventoryStack>();
                Item apple = ScriptableObject.CreateInstance<Item>(); temporary.Add(apple);
                apple.itemName = "Apple"; apple.inventoryCategory = InventoryCategory.Consumables;
                Item arrow = ScriptableObject.CreateInstance<Item>(); temporary.Add(arrow);
                arrow.itemName = "Arrow"; arrow.inventoryCategory = InventoryCategory.Range; arrow.isAmmunition = true;
                inventory.AddItem(apple, 42); inventory.AddItem(arrow, 100000);
                var worldCamera = UnityEngine.Object.FindFirstObjectByType<CameraManager>();
                Quaternion cameraRotation = worldCamera.cameraTransform.rotation;
                manager.OpenLeftPanelWindow();
                var menu = manager.leftPanel.GetComponent<InventoryMenuUI>();
                menu.SwitchTab(1); menu.SwitchCategory(InventoryCategory.Melee);
                menu.SetLoadoutMode(false);
                yield return null;
                yield return null;
                var scroll = menu.GetComponentInChildren<InventoryRowScroll>();
                check(scroll.itemCount > 7 && scroll.columns == 1, "one-item-per-row list exceeds viewport");
                check(scroll.viewport.GetComponent<RectMask2D>() != null, "list clipped by viewport");
                check(scroll.verticalScrollbar != null && scroll.verticalScrollbar.GetComponentsInChildren<Button>().Length == 0, "minimal scrollbar has no arrow buttons");
                check(menu.GetComponentsInChildren<InventorySymbol>().All(symbol => symbol.GetComponent<CanvasRenderer>() != null), "stat symbols have render components");
                check(scroll.visibleRows >= 8 && scroll.viewport.rect.height > 532, "list expands into the freed vertical space");
                if (Screen.width >= 2560 && Screen.height >= 1440)
                    check(scroll.visibleRows >= 11, "QHD and larger screens show at least eleven complete rows");
                var layout = menu.transform.Find("Layout");
                var header = layout.Find("Header");
                var body = layout.Find("Body");
                var footer = layout.Find("Footer");
                check(header != null && body != null && footer != null, "named Header, Body and Footer sections");
                var glass = menu.GetComponent<UIFrostedGlass>();
                check(glass != null && glass.IsCapturing && glass.BlurredTexture != null && glass.BlurredTexture.IsCreated(), "shared frosted-glass world capture is active");
                check(Camera.main.GetComponents<UIFrostedGlassCapture>().Count(effect => effect.enabled && effect.owner == glass) == 1,
                    "one blur capture shared by all three sections");
                foreach (var section in new[] { header, body, footer })
                    check(section.Find("Frosted glass").GetComponent<RawImage>().texture == (section == body ? glass.BodyBlurredTexture : glass.BlurredTexture),
                        section.name + " uses its intended blur level");
                check(glass.BodyBlurredTexture != glass.BlurredTexture && glass.BodyBlurredTexture.width > glass.BlurredTexture.width &&
                    UIFrostedGlass.BodyBlurRadius < UIFrostedGlass.BandBlurRadius, "body uses a higher-resolution, lighter blur than header/footer");
                var headerTint = header.Find("Frosted glass/Tint").GetComponent<Image>().color;
                var bodyTint = body.Find("Frosted glass/Tint").GetComponent<Image>().color;
                var footerTint = footer.Find("Frosted glass/Tint").GetComponent<Image>().color;
                check(headerTint == footerTint && headerTint.r > headerTint.g && headerTint.g > headerTint.b &&
                    ColorUtility.ToHtmlStringRGB(ColourCodes.Interface.interface_background_tint_colour) == "211F1C", "matching warm charcoal glass");
                check(ColorUtility.ToHtmlStringRGB(ColourCodes.Interface.Accent) == "C6A461", "aged brass accents");
                check(Mathf.Approximately(headerTint.a, .66f) && bodyTint == ColourCodes.Interface.InventoryListGlass && Mathf.Approximately(bodyTint.a, .45f), "header stays at 66% opacity and inventory list uses 45%");
                check(headerTint.r == bodyTint.r && headerTint.g == bodyTint.g && headerTint.b == bodyTint.b &&
                    headerTint.g < ColourCodes.Interface.interface_background_tint_colour.g, "shared charcoal tint mixed into black");
                check(body.Find("Frosted glass").GetComponent<RawImage>().texture == glass.BodyBlurredTexture,
                    "inventory list panel sits on the light body blur, not the strong header/footer blur");
                var leftCorners = new Vector3[4]; ((RectTransform)body.Find("Frosted glass")).GetWorldCorners(leftCorners);
                var trackCorners = new Vector3[4]; scroll.verticalScrollbar.GetComponent<RectTransform>().GetWorldCorners(trackCorners);
                var listEdge = new Vector3[4]; scroll.viewport.GetWorldCorners(listEdge);
                var portraitEdge = new Vector3[4]; menu.GetComponentInChildren<InventoryPlayerPreview>().GetComponent<RectTransform>().GetWorldCorners(portraitEdge);
                check(leftCorners[0].x <= 1 && Mathf.Abs(leftCorners[2].x - (trackCorners[0].x + trackCorners[2].x) * .5f) < 1 &&
                    leftCorners[2].x > listEdge[2].x && leftCorners[2].x < portraitEdge[0].x,
                    "list glass ends at the scrollbar with no overlay behind portrait");
                var resources = footer.Find("Attributes").GetComponent<RectTransform>();
                var details = footer.Find("Description").GetComponent<RectTransform>();
                check(footer.Find("Stats") == null && details != null, "description replaces Stats");
                foreach (var band in new[] { header, body, footer })
                    check(band.Find("Frosted glass").GetComponent<RawImage>().color == Color.white, "no additional exposure or tint on " + band.name);
                check(resources.anchorMin == Vector2.zero && resources.anchorMax == Vector2.zero && resources.anchoredPosition.y == 0,
                    "attributes section is anchored to the compact footer");
                check(details.anchoredPosition == new Vector2(866, 0) && details.rect.height == resources.rect.height && details.rect.width == 670,
                    "description occupies the entire former stats area");
                check(details.Find("Player summary").GetComponent<TMPro.TextMeshProUGUI>().text.Contains("Mana level"), "player levels shown by default");
                var resourceCorners = new Vector3[4]; resources.GetWorldCorners(resourceCorners);
                var listCorners = new Vector3[4]; scroll.viewport.GetWorldCorners(listCorners);
                check(listCorners[0].y > resourceCorners[1].y, "resource strip does not overlap the list");
                var red = resources.Find("Hitpoints bar/Fill").GetComponent<Image>().color;
                var blue = resources.Find("Mana bar/Fill").GetComponent<Image>().color;
                check(red.r > red.g * 2 && red.r > red.b * 2, "hitpoint bar is red");
                check(blue.b > blue.r * 2 && blue.b > blue.g, "mana bar is blue");
                Func<string, float> centreY = path =>
                {
                    var c = new Vector3[4]; resources.Find(path).GetComponent<RectTransform>().GetWorldCorners(c); return (c[0].y + c[1].y) * .5f;
                };
                Func<string, Vector3[]> cornersOf = path =>
                {
                    var c = new Vector3[4]; resources.Find(path).GetComponent<RectTransform>().GetWorldCorners(c); return c;
                };
                foreach (string bar in new[] { "Hitpoints", "Mana" })
                {
                    var iconC = cornersOf(bar + " icon"); var barC = cornersOf(bar + " bar"); var valueC = cornersOf(bar + " value");
                    check(iconC[2].x < barC[0].x && valueC[0].x > barC[2].x, bar + ": icon left of the bar, counter right of it");
                    check(Mathf.Abs(centreY(bar + " icon") - centreY(bar + " bar")) < 1 && Mathf.Abs(centreY(bar + " value") - centreY(bar + " bar")) < 1,
                        bar + ": icon, bar and counter share one centre line");
                    check(!resources.Find(bar + " value").GetComponent<TMPro.TextMeshProUGUI>().text.Contains(bar), bar + ": no title text above the bar");
                }
                check(resources.Find("Hitpoints icon").GetComponent<InventorySymbol>().symbol == InventorySymbol.Kind.Heart, "hitpoints uses a heart icon");
                check(Mathf.Abs(centreY("Coins") - centreY("Hitpoints bar")) < 1 && Mathf.Abs(centreY("Currency") - centreY("Hitpoints bar")) < 1,
                    "coins are inline with the hitpoints bar");
                check(Mathf.Abs(centreY("Carry weight") - centreY("Mana bar")) < 1 && Mathf.Abs(centreY("Encumbrance") - centreY("Mana bar")) < 1,
                    "weight is inline with the mana bar");
                var panelC = new Vector3[4]; resources.GetWorldCorners(panelC);
                check(Mathf.Abs((panelC[1].y - centreY("Hitpoints bar")) - (centreY("Mana bar") - panelC[0].y)) < 1,
                    "attribute rows have equal top and bottom padding");
                check(cornersOf("Hitpoints value")[2].x < cornersOf("Currency")[0].x, "hitpoint counter never overlaps the currency count");
                foreach (string[] pair in new[] { new[] { "Currency", "Coins" }, new[] { "Encumbrance", "Carry weight" } })
                {
                    var value = resources.Find(pair[0]).GetComponent<RectTransform>();
                    var icon = resources.Find(pair[1]).GetComponent<RectTransform>();
                    check(icon.anchorMin == Vector2.one && icon.anchorMax == Vector2.one && value.anchoredPosition.x < icon.anchoredPosition.x - icon.rect.width,
                        pair[1] + " is right-anchored beside its count");
                }
                check(bodyTint.a < .9f, "body retains a translucent glass tint");
                InventorySymbol.Kind[] expectedCategoryIcons = { InventorySymbol.Kind.Sword, InventorySymbol.Kind.Bow, InventorySymbol.Kind.Spellbook,
                    InventorySymbol.Kind.Chest, InventorySymbol.Kind.Potion, InventorySymbol.Kind.Materials };
                foreach (InventoryCategory category in Enum.GetValues(typeof(InventoryCategory)))
                {
                    var tab = body.Find("Inventory page/" + category);
                    var symbol = tab.Find("Category icon").GetComponent<InventorySymbol>();
                    check(symbol != null && symbol.symbol == expectedCategoryIcons[(int)category] && !tab.Find("Label").gameObject.activeSelf,
                        category + " shows its icon without a caption");
                    check(tab.Find("Category icon").GetComponent<Image>() == null, category + " has no sprite dependency");
                }
                foreach (var tab in new[] { header.Find("Skills"), body.Find("Inventory page/Materials") })
                    check(tab.GetComponent<Button>().colors.highlightedColor == ColourCodes.Interface.Selection &&
                        tab.GetComponent<UIRoundedCorners>().Radius == 6, "rounded tab hover");
                check(body.Find("Loadout label") == null, "icon-only loadout switch");
                Canvas.ForceUpdateCanvases();
                var meleeMesh = body.Find("Inventory page/Melee/Category icon").GetComponent<InventorySymbol>().canvasRenderer.GetMesh();
                var meleeColours = new List<Color32>(); meleeMesh.GetColors(meleeColours);
                check(meleeColours.Any(c => c.a == 0) && meleeColours.Any(c => c.a > 0), "category icons have soft anti-aliased edges");
                var toggle = body.Find("Loadout toggle");
                check(toggle.Find("Track").GetComponent<Image>().color == headerTint &&
                    toggle.Find("Track/Knob").GetComponent<Image>().color == ColourCodes.Interface.Accent, "3D matches the header with a gold knob");
                var switchButton = toggle.GetComponent<Button>();
                check(switchButton.targetGraphic.transform == toggle.Find("Track/Frame") && switchButton.colors.highlightedColor == ColourCodes.Interface.Accent,
                    "hover highlights only the switch rim in gold");
                var listPage = body.Find("Inventory page");
                var previousKey = listPage.Find("Previous category/Shortcut/Key").GetComponent<TMPro.TextMeshProUGUI>();
                var nextKey = listPage.Find("Next category/Shortcut/Key").GetComponent<TMPro.TextMeshProUGUI>();
                var categoryEnds = new Vector3[4];
                var strip = glass.CategoryStrip;
                check(strip.GetComponent<RawImage>().texture == glass.BlurredTexture && strip.Find("Tint").GetComponent<Image>().color == headerTint,
                    "category strip shares header glass and tint");
                strip.GetWorldCorners(categoryEnds);
                check(Mathf.Abs(categoryEnds[0].y - leftCorners[2].y) < 1 && Mathf.Abs(categoryEnds[0].y - listEdge[2].y) < 1,
                    "strong category blur ends exactly where the lighter list begins");
                ((RectTransform)strip.Find("Category rule")).GetWorldCorners(categoryEnds);
                check(Mathf.Abs(categoryEnds[0].x) < 1 && Mathf.Abs(categoryEnds[2].x - (trackCorners[0].x + trackCorners[2].x) * .5f) < 1,
                    "category rule spans the left screen edge to the scrollbar");
                listPage.Find("Previous category").GetComponent<Button>().onClick.Invoke();
                check(listPage.Find("Materials/Category icon").GetComponent<InventorySymbol>().color == ColourCodes.Interface.Accent, "left arrow wraps to materials");
                listPage.Find("Next category").GetComponent<Button>().onClick.Invoke();
                check(scroll.itemCount > 7, "right arrow wraps to melee");
                void WheelOver(Transform target, float delta)
                {
                    var rect = (RectTransform)target;
                    var wheel = new PointerEventData(EventSystem.current) {
                        position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)),
                        scrollDelta = Vector2.up * delta
                    };
                    var hits = new List<RaycastResult>();
                    EventSystem.current.RaycastAll(wheel, hits);
                    check(hits.Count > 0, "wheel target is raycastable: " + target.name);
                    ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, wheel, ExecuteEvents.scrollHandler);
                }
                WheelOver(header.Find("Inventory"), -120);
                check(menu.CurrentTab == 2 && !strip.gameObject.activeInHierarchy, "wheel down advances one page and hides category glass");
                WheelOver(header.Find("Skills"), 120);
                check(menu.CurrentTab == 1 && strip.gameObject.activeInHierarchy, "wheel up restores inventory");
                WheelOver(listPage.Find("Melee"), 120);
                check(menu.CurrentTab == 1 && listPage.Find("Materials/Category icon").GetComponent<InventorySymbol>().color == ColourCodes.Interface.Accent,
                    "sub-tab wheel wraps backward without switching main page");
                WheelOver(listPage.Find("Next category"), -120);
                check(scroll.itemCount > 7 && scroll.FirstRow == 0, "wheel over category arrow wraps forward without scrolling items");
                // Returning to Inventory re-enables the portrait and schedules its rebuild in LateUpdate.
                yield return null;
                yield return null;
                var types = scroll.content.GetComponentsInChildren<InventoryGridCell>()
                    .Select(row => row.transform.Find("Thumbnail/Icon").GetComponent<InventorySymbol>().symbol).Distinct().ToList();
                foreach (var kind in new[] { InventorySymbol.Kind.ShortSword, InventorySymbol.Kind.LongSword, InventorySymbol.Kind.GreatSword,
                    InventorySymbol.Kind.Axe, InventorySymbol.Kind.GreatAxe, InventorySymbol.Kind.Mace, InventorySymbol.Kind.GreatMace, InventorySymbol.Kind.Shield })
                    check(types.Contains(kind), "inventory type glyph: " + kind);
                check(toggle.Find("Track/2D icon").GetComponent<InventorySymbol>().symbol == InventorySymbol.Kind.Square2D &&
                    toggle.Find("Track/3D icon").GetComponent<InventorySymbol>().symbol == InventorySymbol.Kind.Cube3D &&
                    toggle.Find("Track/Knob").GetComponent<UIRoundedCorners>().Radius == 18 && !toggle.Find("Label").gameObject.activeSelf,
                    "loadout toggle is a switch with a square (2D) and cube (3D)");
                check(menu.LoadoutKnobTargetX == 64 && toggle.Find("Track/3D icon").GetComponent<InventorySymbol>().color == ColourCodes.Interface.ToggleIconActive,
                    "switch knob sits on the cube while the 3D portrait is shown");
                check(header.Find("Next page") != null && header.Find("Previous page") != null &&
                    Mathf.Abs(header.Find("Skills").GetComponent<RectTransform>().anchoredPosition.x - header.Find("Inventory").GetComponent<RectTransform>().anchoredPosition.x) == 200,
                    "fixed title row has neighbouring titles and mouse arrows");
                var tabsByIndex = new[] { "Journal", "Inventory", "Skills", "System" }
                    .Select(name => header.Find(name).GetComponent<RectTransform>()).ToArray();
                var tabPositions = tabsByIndex.Select(rect => rect.anchoredPosition).ToArray();
                check(header.Find("Equipment") == null, "equipment is no longer a main tab");
                var originalPosition = worldCamera.transform.position;
                worldCamera.transform.position = worldCamera.targetTransform.position + Vector3.right;
                worldCamera.FollowTarget(.016f);
                bool follows = Vector3.Distance(worldCamera.transform.position, worldCamera.targetTransform.position) < 1f;
                worldCamera.transform.position = originalPosition;
                check(follows, "world camera follows the target with the interface open");
                scroll.SetRow(0);
                scroll.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0, -120) });
                check(scroll.FirstRow == 1, "large wheel delta still scrolls exactly one row");
                menu.SelectItem(scroll.visibleRows + 1, true);
                check(scroll.FirstRow == 2, "selection beyond viewport scrolls one row");
                scroll.verticalScrollbar.value = 0;
                check(scroll.FirstRow == scroll.MaxRow, "scrollbar reaches last row");
                scroll.verticalScrollbar.value = 1;
                check(scroll.FirstRow == 0, "scrollbar returns to first row");
                menu.ClearHighlight();
                check(!menu.DetailsVisible, "details hidden without highlight");
                var preview = menu.GetComponentInChildren<InventoryPlayerPreview>();
                Transform model = GameObject.Find("Inventory preview stage").transform.Find("Equipped player");
                var pose = model.GetComponentInChildren<Animator>();
                check(pose != null && !pose.enabled && !pose.fireEvents, "preview samples an independent frozen ready rig without animation events");
                Vector3 footCenter = model.InverseTransformPoint((pose.GetBoneTransform(HumanBodyBones.LeftFoot).position + pose.GetBoneTransform(HumanBodyBones.RightFoot).position) * .5f);
                check(Mathf.Abs(footCenter.x) < .02f && Mathf.Abs(footCenter.z) < .02f, "preview pivot is centred between the feet");
                check(model.GetComponentsInChildren<MonoBehaviour>().Length == 0 && model.GetComponentsInChildren<Collider>().Length == 0,
                    "preview has no gameplay behaviours or colliders");
                menu.SelectItem(0, false);
                check(menu.DetailsVisible, "highlight reveals item details");
                check(details.Find("Frosted glass") == null && details.GetComponent<Image>() == null, "description uses footer background only");
                var damageSymbol = details.Find("Item stats/Sword").GetComponent<InventorySymbol>();
                check(damageSymbol.symbol == body.Find("Inventory page/Melee/Category icon").GetComponent<InventorySymbol>().symbol,
                    "Melee reuses the damage-count sword");
                check(details.Find("Title").GetComponent<TMPro.TextMeshProUGUI>().text == inventory.GetItems(InventoryCategory.Melee)[0].item.itemName,
                    "description title follows focused item");
                check(details.GetComponent<RectTransform>().rect.height <= 120, "details panel is compact");
                check(!details.Find("Player summary").gameObject.activeSelf, "details replace player stats");
                foreach (var band in new[] { header, footer })
                {
                    var rule = (RectTransform)menu.transform.Find(band.name + " rule");
                    var ends = new Vector3[4]; rule.GetWorldCorners(ends);
                    var bounds = new Vector3[4]; ((RectTransform)band).GetWorldCorners(bounds);
                    check(Mathf.Abs(band == header ? ends[0].y - bounds[0].y : ends[2].y - bounds[2].y) < 1 &&
                        rule.GetComponent<Image>().color == ColourCodes.Interface.Border, band.name + " divider aligns with inner edge");
                    check(Mathf.Abs(ends[0].x) < 1 && Mathf.Abs(ends[2].x - Screen.width) < 1,
                        band.name + " rule reaches both screen edges");
                }
                var firstRow = scroll.content.GetComponentsInChildren<InventoryGridCell>().First(row => row.index == 0);
                check(firstRow.transform.Find("Thumbnail/Icon").GetComponent<InventorySymbol>().symbol == InventorySymbol.Kind.Axe &&
                    firstRow.transform.Find("Separator") == null, "row has a type glyph and no separator");
                check(firstRow.transform.Find("Equipped highlight").GetComponent<UIRoundedCorners>().Radius == 6 &&
                    firstRow.transform.Find("Equipped highlight").gameObject.activeSelf, "hover uses the same rounded background");
                var focusFill = firstRow.transform.Find("Equipped highlight");
                check(focusFill.GetComponent<UIRoundedCorners>().RightAlpha == 1 && focusFill.GetComponent<Image>().color == ColourCodes.Interface.RowFocus &&
                    firstRow.transform.Find("Label").GetComponent<TMPro.TextMeshProUGUI>().color == ColourCodes.Interface.RowFocusInk &&
                    firstRow.transform.Find("Thumbnail/Icon").GetComponent<InventorySymbol>().color == ColourCodes.Interface.RowFocusInk,
                    "full-width parchment focus with charcoal name and glyph");
                var inspected = GameObject.Find("Inspected item");
                check(!model.gameObject.activeSelf && inspected != null && inspected.GetComponentInChildren<Renderer>() != null &&
                    inspected.GetComponentInChildren<MonoBehaviour>() == null, "hover swaps the player for a display-only model");
                firstRow.OnPointerExit(new PointerEventData(EventSystem.current));
                check(!focusFill.gameObject.activeSelf && firstRow.transform.Find("Thumbnail/Icon").GetComponent<InventorySymbol>().color == ColourCodes.Interface.Text,
                    "pointer exit restores idle icon and row");
                check(!menu.DetailsVisible && model.gameObject.activeSelf && details.Find("Player summary").gameObject.activeSelf, "pointer exit restores character and stats");
                menu.FocusFirstItem();
                check(menu.DetailsVisible, "controller focus reveals details");
                yield return null;
                check(inventory.rightWeapon == oldMain && inventory.leftWeapon == oldOff, "hover leaves equipment unchanged");
                check(model == GameObject.Find("Inventory preview stage").transform.Find("Equipped player"), "hover does not rebuild preview");
                menu.ClearHighlight();
                Quaternion rotation = model.localRotation;
                preview.OnDrag(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, delta = new Vector2(70, 0) });
                check(Quaternion.Angle(rotation, model.localRotation) > 20, "mouse drag rotates portrait");
                float dragZoom = preview.ZoomFactor;
                rotation = model.localRotation;
                preview.OnDrag(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, delta = new Vector2(0, 50) });
                check(preview.ZoomFactor < dragZoom && Quaternion.Angle(rotation, model.localRotation) < .01f, "dragging up zooms in without rotating");
                dragZoom = preview.ZoomFactor;
                preview.OnDrag(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, delta = new Vector2(0, -50) });
                check(preview.ZoomFactor > dragZoom, "dragging down zooms out");
                float zoom = preview.ZoomFactor;
                preview.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0, 120) });
                check(preview.ZoomFactor < zoom && scroll.FirstRow == 0, "preview wheel zoom is isolated from list scrolling");
                preview.Zoom(-100); check(Mathf.Approximately(preview.ZoomFactor, .45f), "zoom-in clamp");
                preview.Zoom(100); check(Mathf.Approximately(preview.ZoomFactor, 1.4f), "zoom-out clamp");
                preview.Zoom(-.4f);
                Quaternion playerRotation = inventory.transform.rotation;
                pad = InputSystem.AddDevice<Gamepad>();
                InputSystem.QueueDeltaStateEvent(pad.rightStick, new Vector2(1, 1));
                rotation = model.localRotation;
                zoom = preview.ZoomFactor;
                yield return null;
                yield return null;
                yield return null;
                check(Quaternion.Angle(rotation, model.localRotation) > 0.1f, "right stick rotates portrait");
                check(preview.ZoomFactor < zoom, "right stick vertical axis zooms portrait");
                check(Quaternion.Angle(playerRotation, inventory.transform.rotation) < 0.1f, "portrait controls do not rotate player");
                check(Quaternion.Angle(cameraRotation, worldCamera.cameraTransform.rotation) < .01f, "preview input does not rotate the scene camera");
                InputSystem.QueueDeltaStateEvent(pad.rightStick, Vector2.zero);
                yield return null;
                check(firstRow.transform.Find("Hands") == null && firstRow.transform.Find("Slot") == null,
                    "stored items have no hand controls or hand indicators");
                var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                ExecuteEvents.Execute(firstRow.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                check(inventory.rightWeapon == inventory.GetItems(InventoryCategory.Melee)[0].item, "left click equips right");
                yield return null;
                yield return null;
                check(model != GameObject.Find("Inventory preview stage").transform.Find("Equipped player"), "equipping refreshes portrait");
                var refreshed = GameObject.Find("Inventory preview stage").transform.Find("Equipped player");
                check(refreshed.GetComponentsInChildren<Transform>().Any(t => t.name == "Main-hand equipped weapon"), "equipped weapon is drawn in the preview even while live player is sheathed");
                menu.ClearHighlight();
                var equippedRow = scroll.content.GetComponentsInChildren<InventoryGridCell>().First(row => row.index == 0);
                var equippedGlow = equippedRow.transform.Find("Equipped highlight");
                check(equippedGlow.gameObject.activeSelf && equippedGlow.GetComponent<Image>().color == ColourCodes.Interface.EquippedRow &&
                    equippedRow.GetComponent<Image>().color.a == 0, "equipped item has a persistent highlight layer");
                var scrollYellow = scroll.verticalScrollbar.handleRect.GetComponent<Image>().color;
                var rowColour = equippedGlow.GetComponent<Image>().color;
                check(rowColour.r == scrollYellow.r && rowColour.g == scrollYellow.g && rowColour.b == scrollYellow.b && rowColour.a < .5f,
                    "equipped highlight is a translucent tint of the scrollbar yellow");
                var glowFill = equippedGlow.GetComponent<UIRoundedCorners>();
                check(glowFill.Radius > 0 && glowFill.RightAlpha < 1, "highlight is rounded and fades from left to right");
                check(equippedGlow.Find("Frame").GetComponent<UIRoundedCorners>().Border == 1 && equippedGlow.Find("Marker") == null,
                    "highlight has no extra yellow bar");
                var glowRect = equippedGlow.GetComponent<RectTransform>();
                check(glowRect.offsetMin.y > 0 && glowRect.offsetMax.y < 0, "highlight is inset so neighbouring equipped rows stay separate");
                Canvas.ForceUpdateCanvases();
                var rowMesh = equippedGlow.GetComponent<Image>().canvasRenderer.GetMesh();
                check(rowMesh.vertexCount > 4, "equipped background renders rounded geometry rather than a rectangular quad");
                check(equippedRow.transform.Find("Equipped indicator") == null, "equipped thumbnail dot is removed");
                menu.SelectItem(0, false);
                check(equippedGlow.GetComponent<Image>().color == ColourCodes.Interface.EquippedRowSelected, "equipped row stays yellow-tinted while hovered or selected");
                check(ColourCodes.Interface.EquippedRowSelected.a > ColourCodes.Interface.EquippedRow.a &&
                    glowFill.RightAlpha == 1 && equippedRow.transform.Find("Label").GetComponent<TMPro.TextMeshProUGUI>().color == ColourCodes.Interface.RowFocusInk,
                    "equipped focus strengthens the tint while keeping readable label text");
                menu.SelectItem(1, false); menu.ClearHighlight();
                check(equippedGlow.GetComponent<Image>().color == ColourCodes.Interface.EquippedRow && glowFill.RightAlpha < 1 &&
                    equippedGlow.Find("Frame").gameObject.activeSelf, "equipped shading survives moving focus to another item");
                void CheckCircles(InventoryGridCell row, bool left, bool right)
                {
                    var slot = (RectTransform)row.transform.Find("Slot");
                    check(slot.childCount == 2 && slot.anchoredPosition.x <= -48 && slot.anchoredPosition.y == 0,
                        "paired markers are inset and vertically centered");
                    foreach (Transform dot in slot)
                    {
                        var shape = dot.GetComponent<UIRoundedCorners>();
                        check(shape.Radius == 7 && !dot.GetComponent<Image>().raycastTarget &&
                            (shape.Border == 0) == (dot.name == "Left" ? left : right), dot.name + " hand circle fill");
                    }
                }
                CheckCircles(equippedRow, false, true);
                ExecuteEvents.Execute(equippedRow.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                check(inventory.rightWeapon.isUnarmed, "clicking equipped main hand unequips");
                yield return null; yield return null;
                menu.ActivateItem(0);
                pointer.button = PointerEventData.InputButton.Right;
                var moveRow = scroll.content.GetComponentsInChildren<InventoryGridCell>().First(row => row.index == 0);
                ExecuteEvents.Execute(moveRow.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                check(inventory.leftWeapon == inventory.GetItems(InventoryCategory.Melee)[0].item && inventory.rightWeapon.isUnarmed,
                    "offhand target equips in the chosen hand without duplicating a unique item");
                yield return null; yield return null;
                equippedRow = scroll.content.GetComponentsInChildren<InventoryGridCell>().First(row => row.index == 0);
                menu.ClearHighlight();
                check(equippedRow.transform.Find("Equipped highlight").gameObject.activeSelf, "offhand equipment also keeps the highlight");
                CheckCircles(equippedRow, true, false);
                ExecuteEvents.Execute(equippedRow.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                check(inventory.leftWeapon.isUnarmed, "right click again unequips offhand");
                pointer.button = PointerEventData.InputButton.Left;
                menu.SwitchCategory(InventoryCategory.Range);
                menu.SwitchCategory(InventoryCategory.Melee);
                menu.ActivateItem(0);
                check(inventory.rightWeapon == inventory.GetItems(InventoryCategory.Melee)[0].item, "submit ignores previous offhand choice");
                menu.ActivateItem(0);
                yield return null; yield return null;
                menu.SetLoadoutMode(true);
                var loadout = menu.GetComponentInChildren<InventoryLoadoutUI>();
                check(loadout != null && !preview.gameObject.activeSelf, "2D loadout replaces only the right-side portrait");
                check(loadout.GetComponentsInChildren<Button>().Length == 2, "only the bottom two hand slots are functional");
                string[] slotNames = { "Helmet", "Left shoulder", "Amulet", "Right shoulder", "Chest", "Left hand", "Legs", "Right hand", "Boots", "Main-hand", "Off-hand" };
                var slotRoot = loadout.transform.Find("Equipment slots");
                foreach (string slotName in slotNames)
                    check(slotRoot.Find(slotName + "/Empty slot icon").GetComponent<InventorySymbol>() != null, slotName + " has an empty-slot silhouette");
                check(slotRoot.GetComponentsInChildren<InventorySymbol>(true).Select(icon => icon.symbol).Distinct().Count() == 11,
                    "all eleven slot roles have distinct icon kinds");
                WeaponItem twoHand = inventory.weaponsInventory.First(w => w.isTwoHand);
                int twoHandIndex = inventory.GetItems(InventoryCategory.Melee).FindIndex(entry => entry.item == twoHand);
                menu.ActivateItem(twoHandIndex, true); loadout.Refresh();
                yield return null; yield return null;
                CheckCircles(scroll.content.GetComponentsInChildren<InventoryGridCell>().First(row => row.index == twoHandIndex), true, true);
                check(inventory.rightWeapon == twoHand && inventory.leftWeapon.isUnarmed,
                    "2H weapon equips immediately into its only valid slot");
                check(loadout.OffHandLocked, "two-hand weapon greys and disables offhand slot");
                menu.ClearHighlight();
                var mainSlot = slotRoot.Find("Main-hand").gameObject;
                var offSlot = slotRoot.Find("Off-hand").gameObject;
                ExecuteEvents.Execute(mainSlot, pointer, ExecuteEvents.pointerEnterHandler);
                check(menu.DetailsVisible && details.Find("Title").GetComponent<TMPro.TextMeshProUGUI>().text == twoHand.itemName &&
                    details.Find("Item stats/Sword") != null, "hovering occupied main slot displays the item and stats");
                check(loadout.gameObject.activeInHierarchy && !preview.gameObject.activeSelf && inventory.rightWeapon == twoHand,
                    "equipment hover keeps the 2D slots and equipment intact");
                ExecuteEvents.Execute(mainSlot, pointer, ExecuteEvents.pointerExitHandler);
                check(!menu.DetailsVisible && details.Find("Player summary").gameObject.activeSelf, "leaving slot restores player stats");
                ExecuteEvents.Execute(offSlot, pointer, ExecuteEvents.pointerEnterHandler);
                check(!menu.DetailsVisible, "locked slot has no item description");
                ExecuteEvents.Execute(offSlot, pointer, ExecuteEvents.pointerExitHandler);
                menu.ActivateItem(twoHandIndex); loadout.Refresh();
                check(!loadout.OffHandLocked, "unequipping two-hand weapon restores offhand slot");
                check(slotRoot.Find("Main-hand/Empty slot icon").gameObject.activeSelf && slotRoot.Find("Off-hand/Empty slot icon").gameObject.activeSelf,
                    "empty hand icons reappear after unequipping");
                var offItem = inventory.weaponsInventory.First(w => w.isShield);
                inventory.EquipWeapon(offItem, true); loadout.Refresh(); menu.ClearHighlight();
                ExecuteEvents.Execute(offSlot, pointer, ExecuteEvents.pointerEnterHandler);
                check(menu.DetailsVisible && details.Find("Title").GetComponent<TMPro.TextMeshProUGUI>().text == offItem.itemName &&
                    !preview.gameObject.activeSelf, "offhand hover displays its own description without previewing the model");
                inventory.UnequipWeapon(offItem); loadout.Refresh();
                check(!menu.DetailsVisible, "clearing a hovered slot removes stale details");
                ExecuteEvents.Execute(offSlot, pointer, ExecuteEvents.pointerExitHandler);
                menu.SetLoadoutMode(false);
                yield return null; yield return null;
                menu.ClearHighlight();
                var unequippedRow = scroll.content.GetComponentsInChildren<InventoryGridCell>().First(row => row.index == twoHandIndex);
                check(unequippedRow.GetComponent<Image>().color.a == 0 && !unequippedRow.transform.Find("Equipped highlight").gameObject.activeSelf,
                    "unequipping removes the persistent highlight");
                menu.SwitchCategory(InventoryCategory.Consumables);
                check(scroll.itemCount == 3 && inventory.GetItems(InventoryCategory.Consumables)[2].quantity == 2, "consumable grid has 20/20/2 stacks");
                var stackRow = scroll.content.GetComponentsInChildren<InventoryGridCell>().First(row => row.index == 0);
                stackRow.OnPointerEnter(pointer);
                var countText = stackRow.transform.Find("Quantity").GetComponent<TMPro.TextMeshProUGUI>();
                check(countText.color == ColourCodes.Interface.RowFocusInk, "hover also inverts stack count");
                stackRow.OnPointerExit(pointer);
                check(countText.color == ColourCodes.Interface.Text, "stack count returns to ivory");
                menu.SwitchCategory(InventoryCategory.Range);
                check(scroll.itemCount == 1 && inventory.GetItems(InventoryCategory.Range)[0].quantity == 100000, "ammunition grid has a single large stack");
                menu.SwitchCategory(InventoryCategory.Armour);
                check(scroll.itemCount == 0 && scroll.FirstRow == 0, "empty category resets scroll");
                var emptyMessage = scroll.viewport.Find("Empty category").GetComponent<TMPro.TextMeshProUGUI>();
                check(emptyMessage.isActiveAndEnabled && emptyMessage.text == "This list is empty" &&
                    Vector3.Distance(emptyMessage.transform.position, scroll.viewport.TransformPoint(scroll.viewport.rect.center)) < 1,
                    "empty message centered within list viewport");
                check(body.Find("Inventory page/Selected category") == null, "subtabs have no caption");
                menu.SwitchTab(0);
                check(!body.Find("Inventory page").gameObject.activeSelf && !menu.DetailsVisible,
                    "journal is an empty page");
                menu.SwitchTab(1); menu.SetLoadoutMode(true);
                check(body.Find("Loadout 2D").gameObject.activeSelf, "2D equipment view visible");
                check(toggle.Find("Track").GetComponent<Image>().color == bodyTint &&
                    toggle.Find("Track/Knob").GetComponent<Image>().color == ColourCodes.Interface.Accent, "2D matches the list with a gold knob");
                check(menu.LoadoutKnobTargetX == 4 && body.Find("Loadout toggle/Track/2D icon").GetComponent<InventorySymbol>().color == ColourCodes.Interface.ToggleIconActive,
                    "switch knob moves to the square in 2D mode");
                menu.SetLoadoutMode(false);
                menu.SwitchTab(2);
                check(menu.CurrentTab == 2 && header.Find("System") != null && !body.Find("System page").gameObject.activeSelf, "Skills and System are distinct tabs");
                header.Find("System").GetComponent<Button>().onClick.Invoke();
                check(menu.CurrentTab == 3 && body.Find("System page").gameObject.activeInHierarchy && header.Find("Page indicator 3") == null, "System is the fourth fixed tab");
                for (int i = 0; i < tabsByIndex.Length; i++)
                {
                    var label = tabsByIndex[i].GetComponentInChildren<TMPro.TextMeshProUGUI>();
                    check(tabsByIndex[i].anchoredPosition == tabPositions[i] && label.fontSize == (i == 3 ? 30 : 22) &&
                        label.color == (i == 3 ? ColourCodes.Interface.Accent : ColourCodes.Interface.Muted), "fixed tab position and emphasis: " + tabsByIndex[i].name);
                }
                manager.CloseLeftPanelWindows();
                check(!glass.IsCapturing && glass.BlurredTexture == null && glass.BodyBlurredTexture == null &&
                    !Camera.main.GetComponents<UIFrostedGlassCapture>().Any(effect => effect.enabled && effect.owner == glass),
                    "closing releases blur textures and detaches the camera capture");
                check(Camera.main.forceIntoRenderTexture == originalForceIntoTexture, "closing restores the camera render-target policy");
                check(!manager.leftPanel.activeSelf && manager.hudWindow.activeSelf, "closing restores HUD");
                check(Camera.main.cullingMask == originalMask, "closing restores world camera mask");
                check(!inventory.GetComponent<InputManager>().flag_LeftPanel, "closing synchronizes gameplay menu flag");

                // Exercise actual input devices and action bindings, not only direct page methods.
                keyboard = InputSystem.AddDevice<Keyboard>();
                var navigate = EventSystem.current.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().move.action;
                var originalPaths = navigate.bindings.Select(binding => binding.overridePath).ToArray();
                Key[] keys = { Key.I, Key.C, Key.J, Key.K };
                int[] tabs = { 1, 1, 0, 2 };
                for (int i = 0; i < keys.Length; i++)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys[i]));
                    yield return null; yield return null;
                    check(manager.IsInterfaceOpen && menu.CurrentTab == tabs[i], keys[i] + " opens named page");
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                }
                float speed = Time.timeScale;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null; yield return null;
                check(menu.CurrentTab == 2 && layout.gameObject.activeInHierarchy && Time.timeScale == speed, "Esc leaves Skills unchanged");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Tab));
                yield return null; yield return null;
                check(!manager.IsInterfaceOpen, "Tab closes interface");
                check(navigate.bindings.Select(binding => binding.overridePath).SequenceEqual(originalPaths), "closing restores original navigation overrides");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null; yield return null;
                check(!manager.IsInterfaceOpen, "Esc does not open an interface");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Tab));
                yield return null; yield return null;
                check(manager.IsInterfaceOpen && menu.CurrentTab == 2, "Tab restores last page");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.RightShoulder));
                yield return null; yield return null;
                check(menu.CurrentTab == 3 && body.Find("System page").gameObject.activeSelf, "RB advances Skills to System");
                InputSystem.QueueStateEvent(pad, new GamepadState()); yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.RightShoulder));
                yield return null; yield return null;
                check(menu.CurrentTab == 0, "RB wraps System to Journal");
                InputSystem.QueueStateEvent(pad, new GamepadState()); yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.LeftShoulder));
                yield return null; yield return null;
                check(menu.CurrentTab == 3, "LB wraps Journal to System");
                InputSystem.QueueStateEvent(pad, new GamepadState()); yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.Select));
                yield return null; yield return null;
                check(!manager.IsInterfaceOpen, "controller Select closes interface");
                InputSystem.QueueStateEvent(pad, new GamepadState()); yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.Select));
                yield return null; yield return null;
                check(manager.IsInterfaceOpen && menu.CurrentTab == 3, "controller Select restores System");
                InputSystem.QueueStateEvent(pad, new GamepadState()); yield return null;
                menu.SwitchTab(1); menu.SwitchCategory(InventoryCategory.Melee);
                menu.SetLoadoutMode(false);
                EventSystem.current.SetSelectedGameObject(scroll.gameObject);
                var movement = inventory.GetComponent<InputManager>();
                cameraRotation = worldCamera.cameraTransform.rotation;
                foreach (var key in new[] { Key.W, Key.A, Key.S, Key.D })
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                    yield return null; yield return null;
                    check(movement.moveAmount > .99f, key + " moves the player in the interface");
                    check(navigate.ReadValue<Vector2>() == Vector2.zero && EventSystem.current.currentSelectedGameObject == scroll.gameObject,
                        key + " does not navigate the interface");
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                }
                InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = Vector2.up, rightStick = Vector2.right });
                yield return null; yield return null;
                check(movement.vertical > .99f && movement.horizontal == 0, "left stick drives player movement");
                check(navigate.ReadValue<Vector2>() == Vector2.zero && EventSystem.current.currentSelectedGameObject == scroll.gameObject,
                    "neither stick navigates the interface");
                check(Quaternion.Angle(cameraRotation, worldCamera.cameraTransform.rotation) < .01f, "movement and preview leave camera rotation locked");
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadDown));
                yield return null; yield return null;
                check(movement.moveAmount == 0 && EventSystem.current.currentSelectedGameObject.GetComponent<InventoryGridCell>() != null,
                    "D-pad focuses an item without moving the player");
                InputSystem.QueueStateEvent(pad, new GamepadState()); yield return null;
                var priorRow = EventSystem.current.currentSelectedGameObject;
                var prompt = body.Find("Inventory page/D-pad focus");
                check(prompt.gameObject.activeInHierarchy && prompt.position.x > scroll.verticalScrollbar.transform.position.x,
                    "controller focus prompt sits to the right of the scrollbar");
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadRight));
                yield return null; yield return null;
                check(EventSystem.current.currentSelectedGameObject == preview.gameObject && !menu.DetailsVisible &&
                    prompt.Find("Left").GetComponent<Image>().color == ColourCodes.Interface.Accent, "right shows the model and prompts left");
                InputSystem.QueueStateEvent(pad, new GamepadState()); yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadLeft));
                yield return null; yield return null;
                check(EventSystem.current.currentSelectedGameObject == priorRow && menu.DetailsVisible &&
                    prompt.Find("Right").GetComponent<Image>().color == ColourCodes.Interface.Accent, "left restores the selected inventory row");
                InputSystem.QueueStateEvent(pad, new GamepadState()); yield return null;
                EventSystem.current.SetSelectedGameObject(scroll.gameObject);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.DownArrow));
                yield return null; yield return null;
                check(EventSystem.current.currentSelectedGameObject.GetComponent<InventoryGridCell>() != null, "Down arrow still focuses an inventory item");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                yield return null; yield return null;
                check(scroll.itemCount == 1, "E selects Range category");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q));
                yield return null; yield return null;
                check(scroll.itemCount > 7, "Q returns to Melee category");
                check(previousKey.text == "Q" && nextKey.text == "E" && !previousKey.isTextTruncated && !nextKey.isTextTruncated,
                    "category arrows show both keyboard shortcuts without clipping");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                menu.FocusFirstItem();
                var firstWeapon = inventory.GetItems(InventoryCategory.Melee)[0].item;
                InputSystem.QueueDeltaStateEvent(pad.rightTrigger, 1f);
                yield return null; yield return null;
                check(inventory.rightWeapon == firstWeapon && scroll.itemCount > 7, "RT equips right once without changing category");
                InputSystem.QueueDeltaStateEvent(pad.rightTrigger, 0f); yield return null;
                InputSystem.QueueDeltaStateEvent(pad.leftTrigger, 1f);
                yield return null; yield return null;
                check(inventory.leftWeapon == firstWeapon && inventory.rightWeapon.isUnarmed, "LT moves focused item to left");
                InputSystem.QueueDeltaStateEvent(pad.leftTrigger, 0f); yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
                yield return null; yield return null;
                check(inventory.rightWeapon == firstWeapon && inventory.leftWeapon.isUnarmed, "A returns weapon to default right hand");
                InputSystem.QueueStateEvent(pad, new GamepadState()); yield return null;
                int shieldIndex = inventory.GetItems(InventoryCategory.Melee).FindIndex(entry => entry.item == offItem);
                var shieldRow = scroll.content.GetComponentsInChildren<InventoryGridCell>().First(row => row.index == shieldIndex);
                ExecuteEvents.Execute(shieldRow.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                check(inventory.rightWeapon == offItem, "left click overrides shield default");
                yield return null; yield return null;
                EventSystem.current.SetSelectedGameObject(scroll.content.GetComponentsInChildren<InventoryGridCell>().First(row => row.index == shieldIndex).gameObject);
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
                yield return null; yield return null;
                check(inventory.leftWeapon == offItem && inventory.rightWeapon.isUnarmed, "A returns shield to default left hand");
                InputSystem.QueueStateEvent(pad, new GamepadState()); yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
                yield return null; yield return null;
                check(scroll.itemCount == 1, "Y selects Range category");
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
                yield return null; yield return null;
                check(scroll.itemCount > 7, "X returns to Melee category");
                check(previousKey.text == "X" && nextKey.text == "Y", "controller category prompts match navigation");
                InputSystem.QueueStateEvent(pad, new GamepadState()); yield return null;
                SessionState.SetString("InventorySmokeResult", "PASS: " + assertions + " Play-mode assertions");
                Debug.Log(SessionState.GetString("InventorySmokeResult", ""));
            }
            finally
            {
                if (pad != null) InputSystem.RemoveDevice(pad);
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                inventory.weaponsInventory = oldWeapons;
                inventory.itemsInventory = oldItems;
                inventory.currentSpell = oldSpell;
                inventory.EquipWeapon(oldMain ?? inventory.unarmedWeapon, false);
                inventory.EquipWeapon(oldOff ?? inventory.unarmedWeapon, true);
                foreach (Item item in temporary) UnityEngine.Object.Destroy(item);
                manager.OpenLeftPanelWindow();
                var menu = manager.leftPanel.GetComponent<InventoryMenuUI>();
                menu.SwitchTab(1); menu.SwitchCategory(InventoryCategory.Melee);
                menu.SetLoadoutMode(false);
            }
        }
    }
}