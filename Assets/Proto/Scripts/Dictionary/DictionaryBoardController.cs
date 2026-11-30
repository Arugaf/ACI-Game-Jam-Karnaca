using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Proto {
    /// <summary>
    /// Robot's Terminal Overlay:
    /// - Tab 0 (Словарик): Reference-style 3-column board (14 meanings, 1 slot each, 14 uniform tiles in bottom tray, no auto-validation).
    /// - Tabs 1-3 (Компас / Проводка / Индикаторы): Built-in robot diagnostic clue views reacting to [Р] <-> [К].
    /// </summary>
    public class DictionaryBoardController : MonoBehaviour {
        private static readonly string[] Column1Ids = { "num_1", "num_2", "num_3", "num_4", "num_5" };
        private static readonly string[] Column2Ids = { "num_6", "dir_left", "dir_right", "dir_up", "dir_down" };
        private static readonly string[] Column3Ids = { "col_yellow", "col_blue", "col_green", "col_red" };

        [Header("Core References")] [SerializeField]
        private RealityManager realityManager;

        [SerializeField] private ProtoInputRouter inputRouter;
        [SerializeField] private CipherDatabase cipherDatabase;
        [SerializeField] private TMP_FontAsset uiFont;
        [SerializeField] private ProtoUiThemeController themeController;
        [SerializeField] private ProtoPipBoyGlitchOverlay terminalGlitchOverlay;

        [Header("UI Layout")] [SerializeField] private GameObject panelRoot;
        [SerializeField] private RectTransform dragLayer;
        [SerializeField] private RectTransform trayContent;
        [SerializeField] private Transform column1Root;
        [SerializeField] private Transform column2Root;
        [SerializeField] private Transform column3Root;

        [Header("Terminal Tabs")] [SerializeField]
        private Button[] tabButtons;

        [SerializeField] private Image[] tabButtonImages;
        [SerializeField] private GameObject[] tabContentRoots;

        [Header("Header Controls")] [SerializeField]
        private TextMeshProUGUI modeBadgeText;

        [SerializeField] private Image modeBadgeBackground;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button mainMenuButton;
        [SerializeField] private string mainMenuSceneName = "Proto_MainMenu";

        [Header("Colors")] [SerializeField] private Color russianBadgeColor = new Color(0.14f, 0.36f, 0.68f, 1f);
        [SerializeField] private Color chineseBadgeColor = new Color(0.72f, 0.20f, 0.16f, 1f);
        [SerializeField] private Color neutralTileColor = new Color(0.24f, 0.28f, 0.36f, 1f);
        [SerializeField] private Color slotBgColor = new Color(0.08f, 0.11f, 0.18f, 1f);
        [SerializeField] private Color rowBgColor = new Color(0.12f, 0.16f, 0.24f, 0.92f);
        [SerializeField] private Color meaningPlateColor = new Color(0.18f, 0.22f, 0.31f, 1f);
        [SerializeField] private Color activeTabColor = new Color(0.22f, 0.44f, 0.72f, 1f);
        [SerializeField] private Color inactiveTabColor = new Color(0.13f, 0.17f, 0.25f, 1f);

        private readonly List<CipherSlotUI> allSlots = new List<CipherSlotUI>(14);
        private readonly List<CipherTileUI> allTiles = new List<CipherTileUI>(14);
        private bool isBuilt;
        private bool isTabInitialized;
        private int activeTabIndex;
        private ProtoControlMode previousControlMode = ProtoControlMode.Explore;

        public event Action Opened;
        public event Action Closed;
        public event Action<int> TabSelected;
        public event Action BoardChanged;

        public void SetThemeAndGlitch(ProtoUiThemeController theme, ProtoPipBoyGlitchOverlay glitch) {
            themeController = theme;
            terminalGlitchOverlay = glitch;
        }

        public RectTransform DragLayer => dragLayer;
        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;
        public int TabCount => tabContentRoots != null ? tabContentRoots.Length : 0;
        public int ActiveTabIndex => activeTabIndex;

        public Transform[] GetColumns() {
            return new[] { column1Root, column2Root, column3Root };
        }

        public void Configure(
            RealityManager manager,
            ProtoInputRouter router,
            CipherDatabase database,
            TMP_FontAsset font,
            GameObject root,
            RectTransform drag,
            RectTransform tray,
            Transform col1,
            Transform col2,
            Transform col3,
            Button[] tabs,
            Image[] tabImages,
            GameObject[] tabRoots,
            TextMeshProUGUI badgeText,
            Image badgeBg,
            Button closeBtn,
            Button mainMenuBtn = null) {
            realityManager = manager;
            inputRouter = router;
            cipherDatabase = database;
            uiFont = font;
            panelRoot = root;
            dragLayer = drag;
            trayContent = tray;
            column1Root = col1;
            column2Root = col2;
            column3Root = col3;
            tabButtons = tabs;
            tabButtonImages = tabImages;
            tabContentRoots = tabRoots;
            modeBadgeText = badgeText;
            modeBadgeBackground = badgeBg;
            closeButton = closeBtn;
            mainMenuButton = mainMenuBtn;
        }

        private void Awake() {
            BuildBoardIfNeeded();
            SelectTab(0);
            if (panelRoot != null)
                panelRoot.SetActive(false);
        }

        private void OnEnable() {
            if (realityManager != null) {
                realityManager.RealityChanged += HandleRealityChanged;
                HandleRealityChanged(realityManager.CurrentReality);
            }

            if (closeButton != null)
                closeButton.onClick.AddListener(Close);

            if (mainMenuButton != null)
                mainMenuButton.onClick.AddListener(HandleMainMenuClick);

            if (tabButtons != null) {
                for (int i = 0; i < tabButtons.Length; i++) {
                    if (tabButtons[i] == null)
                        continue;

                    int capturedIndex = i;
                    tabButtons[i].onClick.AddListener(() => SelectTab(capturedIndex));
                }
            }
        }

        private void OnDisable() {
            if (realityManager != null)
                realityManager.RealityChanged -= HandleRealityChanged;

            if (closeButton != null)
                closeButton.onClick.RemoveListener(Close);

            if (mainMenuButton != null)
                mainMenuButton.onClick.RemoveListener(HandleMainMenuClick);

            if (tabButtons != null) {
                for (int i = 0; i < tabButtons.Length; i++) {
                    if (tabButtons[i] != null)
                        tabButtons[i].onClick.RemoveAllListeners();
                }
            }
        }

        public void Open() {
            BuildBoardIfNeeded();

            if (inputRouter != null) {
                if (inputRouter.CurrentMode != ProtoControlMode.Dictionary)
                    previousControlMode = inputRouter.CurrentMode;
                inputRouter.SetMode(ProtoControlMode.Dictionary);
            }

            if (panelRoot != null)
                panelRoot.SetActive(true);

            SelectTab(activeTabIndex);

            if (realityManager != null)
                HandleRealityChanged(realityManager.CurrentReality);

            if (terminalGlitchOverlay != null) {
                float dur = themeController != null && themeController.Config != null
                    ? themeController.Config.DictionaryOpenGlitchDuration
                    : 0.18f;
                float intensity = themeController != null && themeController.Config != null
                    ? themeController.Config.DictionaryOpenGlitchIntensity
                    : 0.70f;
                terminalGlitchOverlay.TriggerGlitch(dur, intensity);
            }

            Opened?.Invoke();
        }

        public void Close() {
            if (panelRoot != null)
                panelRoot.SetActive(false);

            if (inputRouter != null)
                inputRouter.SetMode(previousControlMode);

            Closed?.Invoke();
        }

        public void Toggle() {
            if (IsOpen)
                Close();
            else
                Open();
        }

        private void HandleMainMenuClick() {
            if (string.IsNullOrEmpty(mainMenuSceneName))
                return;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SceneManager.LoadScene(mainMenuSceneName);
        }

        public void SelectTab(int index) {
            if (tabContentRoots == null || tabContentRoots.Length == 0)
                return;

            int clampedIndex = Mathf.Clamp(index, 0, tabContentRoots.Length - 1);
            bool changed = isTabInitialized && clampedIndex != activeTabIndex;
            isTabInitialized = true;
            activeTabIndex = clampedIndex;

            for (int i = 0; i < tabContentRoots.Length; i++) {
                if (tabContentRoots[i] != null)
                    tabContentRoots[i].SetActive(i == activeTabIndex);
            }

            RefreshTabButtonColors();

            if (changed && IsOpen && terminalGlitchOverlay != null) {
                float dur = themeController != null && themeController.Config != null
                    ? themeController.Config.TabGlitchDuration
                    : 0.20f;
                float intensity = themeController != null && themeController.Config != null
                    ? themeController.Config.TabGlitchIntensity
                    : 0.85f;
                terminalGlitchOverlay.TriggerGlitch(dur, intensity);
            }

            TabSelected?.Invoke(activeTabIndex);
        }

        private void RefreshTabButtonColors() {
            if (tabButtonImages == null)
                return;

            ProtoUiThemePalette palette = themeController != null ? themeController.CurrentPalette : null;
            Color activeCol = palette != null ? palette.tabActiveFill : activeTabColor;
            Color inactiveCol = palette != null ? palette.tabInactiveFill : inactiveTabColor;

            for (int i = 0; i < tabButtonImages.Length; i++) {
                if (tabButtonImages[i] != null)
                    tabButtonImages[i].color = (i == activeTabIndex) ? activeCol : inactiveCol;
            }
        }

        public void ReturnTileToTray(CipherTileUI tile) {
            if (tile == null)
                return;

            if (tile.CurrentSlot != null) {
                tile.CurrentSlot.ClearTileReference();
                tile.CurrentSlot = null;
            }

            if (trayContent != null)
                tile.transform.SetParent(trayContent, false);

            var rt = tile.GetComponent<RectTransform>();
            if (rt != null)
                rt.localScale = Vector3.one;

            NotifyBoardChanged();
        }

        public void NotifyBoardChanged() {
            BoardChanged?.Invoke();
        }

        public bool IsCipherCorrectlyDecoded(string entryId) {
            if (string.IsNullOrEmpty(entryId))
                return false;

            for (int i = 0; i < allSlots.Count; i++) {
                CipherSlotUI slot = allSlots[i];
                if (slot != null && slot.ExpectedEntryId == entryId)
                    return slot.HeldTile != null && slot.HeldTile.EntryId == entryId;
            }

            return false;
        }

        public bool HasAnyCorrectMatch() {
            for (int i = 0; i < allSlots.Count; i++) {
                CipherSlotUI slot = allSlots[i];
                if (slot != null &&
                    !string.IsNullOrEmpty(slot.ExpectedEntryId) &&
                    slot.HeldTile != null &&
                    slot.HeldTile.EntryId == slot.ExpectedEntryId) {
                    return true;
                }
            }

            return false;
        }

        private void HandleRealityChanged(RealityType reality) {
            bool isRu = reality == RealityType.A;

            if (modeBadgeText != null)
                modeBadgeText.text = isRu ? "OS: RU-ORBITAL [RU]" : "OS: CN-TIANGONG [CN]";

            if (modeBadgeBackground != null) {
                if (themeController != null && themeController.Config != null)
                    modeBadgeBackground.color = themeController.Config.GetPalette(reality).badgeFill;
                else
                    modeBadgeBackground.color = isRu ? russianBadgeColor : chineseBadgeColor;
            }

            RefreshTabButtonColors();
        }

        private void BuildBoardIfNeeded() {
            if (isBuilt || cipherDatabase == null)
                return;

            isBuilt = true;

            PopulateColumn(column1Root, Column1Ids);
            PopulateColumn(column2Root, Column2Ids);
            PopulateColumn(column3Root, Column3Ids);

            IReadOnlyList<CipherEntry> entries = cipherDatabase.Entries;
            var shuffled = new List<CipherEntry>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
                shuffled.Add(entries[i]);

            // Deterministic shuffle so the 14 cipher tiles in the tray are mixed (7 RU words + 7 CJK glyphs)
            var rng = new System.Random(42);
            for (int i = shuffled.Count - 1; i > 0; i--) {
                int j = rng.Next(i + 1);
                (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
            }

            for (int i = 0; i < shuffled.Count; i++)
                CreateTile(shuffled[i]);
        }

        private void PopulateColumn(Transform columnRoot, string[] ids) {
            if (columnRoot == null)
                return;

            for (int i = 0; i < ids.Length; i++) {
                CipherEntry entry = cipherDatabase.GetById(ids[i]);
                if (entry != null)
                    CreateMeaningRow(columnRoot, entry);
            }
        }

        private void CreateMeaningRow(Transform parent, CipherEntry entry) {
            ProtoUiThemeConfig cfg = themeController != null ? themeController.Config : null;
            ProtoUiThemePalette palette = themeController != null ? themeController.CurrentPalette : null;

            var rowGo = new GameObject($"Row_{entry.Id}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                typeof(HorizontalLayoutGroup), typeof(CanvasGroup), typeof(DictionaryRowDragUI));
            rowGo.transform.SetParent(parent, false);

            var rowRt = rowGo.GetComponent<RectTransform>();
            rowRt.sizeDelta = new Vector2(0f, 82f);

            var rowImg = rowGo.GetComponent<Image>();
            rowImg.color = palette != null ? palette.panelFill : rowBgColor;
            if (cfg != null && cfg.PanelFill != null) {
                rowImg.sprite = cfg.PanelFill;
                rowImg.type = Image.Type.Sliced;
            }

            RegisterThemeTarget(rowGo, ProtoUiThemeRole.PanelFill, rowImg);

            var layout = rowGo.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 10, 10);
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            rowGo.GetComponent<DictionaryRowDragUI>().Configure(this, rowGo.GetComponent<CanvasGroup>());

            // Left: single empty drop slot for cipher tiles
            CreateSlot(rowGo.transform, $"Slot_{entry.Id}", 148f, entry.Id);

            // Right: meaning plate (English UI)
            var plateGo = new GameObject("MeaningPlate", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                typeof(HorizontalLayoutGroup));
            plateGo.transform.SetParent(rowGo.transform, false);
            plateGo.GetComponent<RectTransform>().sizeDelta = new Vector2(316f, 60f);

            var plateImg = plateGo.GetComponent<Image>();
            plateImg.color = palette != null ? palette.buttonFill : meaningPlateColor;
            if (cfg != null && cfg.ButtonFill != null) {
                plateImg.sprite = cfg.ButtonFill;
                plateImg.type = Image.Type.Sliced;
            }

            RegisterThemeTarget(plateGo, ProtoUiThemeRole.ButtonFill, plateImg);

            var plateLayout = plateGo.GetComponent<HorizontalLayoutGroup>();
            plateLayout.padding = new RectOffset(14, 14, 6, 6);
            plateLayout.spacing = 12f;
            plateLayout.childAlignment = TextAnchor.MiddleLeft;
            plateLayout.childControlWidth = false;
            plateLayout.childControlHeight = false;
            plateLayout.childForceExpandWidth = false;
            plateLayout.childForceExpandHeight = false;

            if (entry.Category == CipherCategory.Color) {
                var swatchGo = new GameObject("Swatch", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                swatchGo.transform.SetParent(plateGo.transform, false);
                swatchGo.GetComponent<RectTransform>().sizeDelta = new Vector2(28f, 28f);
                var swatchImg = swatchGo.GetComponent<Image>();
                if (cfg != null && cfg.ColorSwatch != null) {
                    swatchImg.sprite = cfg.ColorSwatch;
                    swatchImg.type = Image.Type.Simple;
                }

                swatchImg.color = entry.SwatchColor;
                swatchImg.raycastTarget = false;
            }

            var labelGo = new GameObject("MeaningLabel", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(plateGo.transform, false);
            labelGo.GetComponent<RectTransform>().sizeDelta =
                new Vector2(entry.Category == CipherCategory.Color ? 240f : 284f, 48f);

            var labelTmp = labelGo.GetComponent<TextMeshProUGUI>();
            if (uiFont != null)
                labelTmp.font = uiFont;
            labelTmp.text = FormatMeaningLabel(entry);
            labelTmp.fontSize = 24f;
            labelTmp.alignment = TextAlignmentOptions.Left;
            labelTmp.color = palette != null ? palette.textPrimary : Color.white;
            labelTmp.raycastTarget = false;
            RegisterThemeTarget(labelGo, ProtoUiThemeRole.TextPrimary, null, labelTmp);
        }

        private static string FormatMeaningLabel(CipherEntry entry) {
            switch (entry.Id) {
                case "dir_left": return "← Left";
                case "dir_right": return "→ Right";
                case "dir_up": return "↑ Up";
                case "dir_down": return "↓ Down";
                default: return entry.MeaningEn;
            }
        }

        private void CreateSlot(Transform parent, string slotName, float width, string entryId) {
            ProtoUiThemeConfig cfg = themeController != null ? themeController.Config : null;
            ProtoUiThemePalette palette = themeController != null ? themeController.CurrentPalette : null;

            var slotGo = new GameObject(slotName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                typeof(CipherSlotUI));
            slotGo.transform.SetParent(parent, false);

            var slotRt = slotGo.GetComponent<RectTransform>();
            slotRt.sizeDelta = new Vector2(width, 60f);

            var slotBg = slotGo.GetComponent<Image>();
            slotBg.color = palette != null ? palette.slotFill : slotBgColor;
            if (cfg != null && cfg.PanelFill != null) {
                slotBg.sprite = cfg.PanelFill;
                slotBg.type = Image.Type.Sliced;
            }

            RegisterThemeTarget(slotGo, ProtoUiThemeRole.SlotFill, slotBg);

            if (cfg != null && cfg.SlotFrame != null) {
                var frameGo = new GameObject("SlotFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                frameGo.transform.SetParent(slotGo.transform, false);
                var frameRt = frameGo.GetComponent<RectTransform>();
                frameRt.anchorMin = Vector2.zero;
                frameRt.anchorMax = Vector2.one;
                frameRt.offsetMin = Vector2.zero;
                frameRt.offsetMax = Vector2.zero;
                var frameImg = frameGo.GetComponent<Image>();
                frameImg.sprite = cfg.SlotFrame;
                frameImg.type = Image.Type.Sliced;
                frameImg.color = palette != null ? palette.slotFrame : Color.white;
                frameImg.raycastTarget = false;
                RegisterThemeTarget(frameGo, ProtoUiThemeRole.SlotFrame, frameImg);
            }

            var phGo = new GameObject("Placeholder", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            phGo.transform.SetParent(slotGo.transform, false);
            var phRt = phGo.GetComponent<RectTransform>();
            phRt.anchorMin = Vector2.zero;
            phRt.anchorMax = Vector2.one;
            phRt.offsetMin = Vector2.zero;
            phRt.offsetMax = Vector2.zero;

            var phTmp = phGo.GetComponent<TextMeshProUGUI>();
            if (uiFont != null)
                phTmp.font = uiFont;
            phTmp.text = string.Empty;
            phTmp.raycastTarget = false;

            var slot = slotGo.GetComponent<CipherSlotUI>();
            slot.Configure(this, slotBg, phTmp, slotRt, entryId);
            allSlots.Add(slot);
        }

        private void CreateTile(CipherEntry entry) {
            ProtoUiThemeConfig cfg = themeController != null ? themeController.Config : null;
            ProtoUiThemePalette palette = themeController != null ? themeController.CurrentPalette : null;

            bool isChinese = entry.ExclusiveLayer == LayerMode.Chinese;
            var tileGo = new GameObject($"Tile_{entry.Id}", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image), typeof(CanvasGroup), typeof(CipherTileUI));
            tileGo.transform.SetParent(trayContent, false);

            var tileRt = tileGo.GetComponent<RectTransform>();
            tileRt.sizeDelta = new Vector2(114f, 58f);

            var bg = tileGo.GetComponent<Image>();
            if (cfg != null && cfg.TilePlate != null) {
                bg.sprite = cfg.TilePlate;
                bg.type = Image.Type.Sliced;
            }

            RegisterThemeTarget(tileGo, ProtoUiThemeRole.TileFill, bg);

            Image frameImg = null;
            if (cfg != null && cfg.ButtonFrameRu != null) {
                var frameGo = new GameObject("TileFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                frameGo.transform.SetParent(tileGo.transform, false);
                var frameRt = frameGo.GetComponent<RectTransform>();
                frameRt.anchorMin = Vector2.zero;
                frameRt.anchorMax = Vector2.one;
                frameRt.offsetMin = Vector2.zero;
                frameRt.offsetMax = Vector2.zero;
                frameImg = frameGo.GetComponent<Image>();
                frameImg.sprite = cfg.ButtonFrameRu;
                frameImg.type = Image.Type.Sliced;
                frameImg.color = palette != null ? palette.tileFrame : Color.white;
                frameImg.raycastTarget = false;
                RegisterThemeTarget(frameGo, ProtoUiThemeRole.TileFrame, frameImg, null, cfg.ButtonFrameRu,
                    cfg.ButtonFrameCn);
            }

            var cg = tileGo.GetComponent<CanvasGroup>();

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(tileGo.transform, false);
            var textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(4f, 2f);
            textRt.offsetMax = new Vector2(-4f, -2f);

            var tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            var tile = tileGo.GetComponent<CipherTileUI>();
            tile.ConfigureReferences(cg, bg, tmp, null, frameImg);
            tile.Initialize(
                this,
                entry.Id,
                isChinese,
                entry.ActiveCipherText,
                palette != null ? palette.tileFill : neutralTileColor,
                uiFont);
            RegisterThemeTarget(textGo, ProtoUiThemeRole.TextPrimary, null, tmp);

            allTiles.Add(tile);
        }

        private void RegisterThemeTarget(
            GameObject go,
            ProtoUiThemeRole role,
            Image img = null,
            TextMeshProUGUI text = null,
            Sprite ruSprite = null,
            Sprite cnSprite = null) {
            if (themeController == null || go == null)
                return;

            var target = go.AddComponent<ProtoUiThemeTarget>();
            target.Configure(role, img, text, ruSprite, cnSprite);
            themeController.RegisterTarget(target);
        }
    }
}
