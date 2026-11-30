using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Proto {
    public class ProtoHudController : MonoBehaviour {
        [Header("Systems")] [SerializeField] private RealityManager realityManager;
        [SerializeField] private AssemblyInteractionController interactionController;
        [SerializeField] private AssemblySystem assemblySystem;
        [SerializeField] private ProtoInputRouter inputRouter;
        [SerializeField] private CipherDatabase cipherDatabase;
        [SerializeField] private DictionaryBoardController dictionaryBoard;
        [SerializeField] private MiniGameHostUI miniGameHost;

        [Header("HUD Elements")] [SerializeField]
        private TextMeshProUGUI progressText;

        [SerializeField] private TextMeshProUGUI layerBadgeText;
        [SerializeField] private Button mode1Button;
        [SerializeField] private Image mode1ButtonImage;
        [SerializeField] private TextMeshProUGUI mode1ButtonLabel;
        [SerializeField] private Button mode2Button;
        [SerializeField] private Image mode2ButtonImage;
        [SerializeField] private TextMeshProUGUI mode2ButtonLabel;
        [SerializeField] private Button dictionaryButton;
        [SerializeField] private TextMeshProUGUI cjkPreviewText;

        [Header("Centered Part Action Bar")] [SerializeField]
        private GameObject partActionBarRoot;

        [SerializeField] private TextMeshProUGUI partActionTitle;
        [SerializeField] private TextMeshProUGUI partActionSubtitle;
        [SerializeField] private Button repairButton;
        [SerializeField] private Button hideBarButton;

        [Header("Toast")] [SerializeField] private GameObject toastRoot;
        [SerializeField] private TextMeshProUGUI toastText;
        [SerializeField] private float toastDuration = 2.4f;

        [Header("Victory Screen")] [SerializeField]
        private GameObject victoryRoot;

        [SerializeField] private Button restartButton;
        [SerializeField] private Button continueButton;
        [SerializeField] private string mainMenuSceneName = "Proto_MainMenu";

        [Header("Layer Colors")] [SerializeField]
        private Color mode1HighlightColor = new Color(0.133f, 0.788f, 0.541f, 1f);

        [SerializeField] private Color mode1DimmedColor = new Color(0.043f, 0.141f, 0.118f, 0.92f);
        [SerializeField] private Color mode2HighlightColor = new Color(0.910f, 0.573f, 0.149f, 1f);
        [SerializeField] private Color mode2DimmedColor = new Color(0.169f, 0.082f, 0.039f, 0.92f);
        [SerializeField] private Color activeLabelColor = Color.white;
        [SerializeField] private Color dimmedLabelColor = new Color(0.478f, 0.600f, 0.557f, 0.90f);

        private ProtoPartMetadata activePart;
        private float toastTimer;
        private int repairedCount;

        public void Configure(
            RealityManager realityMgr,
            AssemblyInteractionController interactionCtrl,
            ProtoInputRouter router,
            CipherDatabase database,
            TextMeshProUGUI progress,
            TextMeshProUGUI badge,
            Button mode1Btn,
            Image mode1Img,
            TextMeshProUGUI mode1Lbl,
            Button mode2Btn,
            Image mode2Img,
            TextMeshProUGUI mode2Lbl,
            Button dictBtn,
            TextMeshProUGUI cjkPreview,
            GameObject actionBarRoot,
            TextMeshProUGUI actionTitle,
            TextMeshProUGUI actionSub,
            Button repairBtn,
            Button hideBtn,
            GameObject toastObj,
            TextMeshProUGUI toastLbl) {
            realityManager = realityMgr;
            interactionController = interactionCtrl;
            inputRouter = router;
            cipherDatabase = database;
            progressText = progress;
            layerBadgeText = badge;
            mode1Button = mode1Btn;
            mode1ButtonImage = mode1Img;
            mode1ButtonLabel = mode1Lbl;
            mode2Button = mode2Btn;
            mode2ButtonImage = mode2Img;
            mode2ButtonLabel = mode2Lbl;
            dictionaryButton = dictBtn;
            cjkPreviewText = cjkPreview;
            partActionBarRoot = actionBarRoot;
            partActionTitle = actionTitle;
            partActionSubtitle = actionSub;
            repairButton = repairBtn;
            hideBarButton = hideBtn;
            toastRoot = toastObj;
            toastText = toastLbl;
        }

        public void SetDictionaryBoard(DictionaryBoardController board) {
            dictionaryBoard = board;
        }

        public void SetMiniGameHost(MiniGameHostUI host) {
            miniGameHost = host;
        }

        public void SetVictoryOverlay(GameObject root, Button restartBtn, Button continueBtn) {
            victoryRoot = root;
            restartButton = restartBtn;
            continueButton = continueBtn;
        }

        private void Awake() {
            if (partActionBarRoot != null) partActionBarRoot.SetActive(false);
            if (toastRoot != null) toastRoot.SetActive(false);
            if (victoryRoot != null) victoryRoot.SetActive(false);
        }

        private void OnEnable() {
            if (realityManager != null) {
                realityManager.RealityChanged += HandleRealityChanged;
                HandleRealityChanged(realityManager.CurrentReality);
            }

            if (interactionController != null) {
                interactionController.PartCentered += HandlePartCentered;
                interactionController.PartSelected += HandlePartSelected;
                interactionController.GroupRelocated += HandleGroupRelocated;
            }

            if (mode1Button != null)
                mode1Button.onClick.AddListener(HandleMode1Click);

            if (mode2Button != null)
                mode2Button.onClick.AddListener(HandleMode2Click);

            if (dictionaryButton != null)
                dictionaryButton.onClick.AddListener(HandleDictionaryClick);

            if (repairButton != null)
                repairButton.onClick.AddListener(HandleRepairClick);

            if (hideBarButton != null)
                hideBarButton.onClick.AddListener(HidePartActionBar);

            if (miniGameHost != null)
                miniGameHost.PartRepaired += HandlePartRepaired;

            if (restartButton != null)
                restartButton.onClick.AddListener(HandleRestartClick);

            if (continueButton != null)
                continueButton.onClick.AddListener(HandleMainMenuClick);

            RefreshStaticLabels();
        }

        private void Start() {
            if (realityManager != null)
                HandleRealityChanged(realityManager.CurrentReality);
        }

        private void OnDisable() {
            if (realityManager != null)
                realityManager.RealityChanged -= HandleRealityChanged;

            if (interactionController != null) {
                interactionController.PartCentered -= HandlePartCentered;
                interactionController.PartSelected -= HandlePartSelected;
                interactionController.GroupRelocated -= HandleGroupRelocated;
            }

            if (mode1Button != null)
                mode1Button.onClick.RemoveListener(HandleMode1Click);

            if (mode2Button != null)
                mode2Button.onClick.RemoveListener(HandleMode2Click);

            if (dictionaryButton != null)
                dictionaryButton.onClick.RemoveListener(HandleDictionaryClick);

            if (repairButton != null)
                repairButton.onClick.RemoveListener(HandleRepairClick);

            if (hideBarButton != null)
                hideBarButton.onClick.RemoveListener(HidePartActionBar);

            if (miniGameHost != null)
                miniGameHost.PartRepaired -= HandlePartRepaired;

            if (restartButton != null)
                restartButton.onClick.RemoveListener(HandleRestartClick);

            if (continueButton != null)
                continueButton.onClick.RemoveListener(HandleMainMenuClick);
        }

        private void Update() {
            if (toastTimer > 0f) {
                toastTimer -= Time.deltaTime;
                if (toastTimer <= 0f && toastRoot != null)
                    toastRoot.SetActive(false);
            }

            if (Keyboard.current != null &&
                Keyboard.current.escapeKey.wasPressedThisFrame) {
                dictionaryBoard.Toggle();
            }
            
            if (repairedCount >= 4 && assemblySystem.IsFullyAssembled && victoryRoot != null) {
                victoryRoot.SetActive(true);
                inputRouter?.SetMode(ProtoControlMode.Dictionary);
            }
        }

        public void ShowToast(string message) {
            if (toastRoot == null || toastText == null)
                return;

            toastText.text = message;
            toastRoot.SetActive(true);
            toastTimer = toastDuration;
        }

        public void HidePartActionBar() {
            if (partActionBarRoot != null)
                partActionBarRoot.SetActive(false);
        }

        private void RefreshStaticLabels() {
            if (progressText != null)
                progressText.text = $"PARTS REPAIRED: {repairedCount} / 4";

            if (cjkPreviewText != null && cipherDatabase != null)
                cjkPreviewText.text = $"CIPHERS [CN]: {cipherDatabase.GetAllChineseGlyphsString()}";
        }

        private void HandleRealityChanged(RealityType reality) {
            bool isRu = reality == RealityType.A;

            if (layerBadgeText != null)
                layerBadgeText.text = isRu ? "LINK: [RU] // ORBITAL" : "LINK: [CN] // TIANGONG";

            ApplyModeButtonState(mode1Button, mode1ButtonImage, mode1ButtonLabel, isRu, mode1HighlightColor,
                mode1DimmedColor);
            ApplyModeButtonState(mode2Button, mode2ButtonImage, mode2ButtonLabel, !isRu, mode2HighlightColor,
                mode2DimmedColor);
        }

        private void ApplyModeButtonState(
            Button btn,
            Image img,
            TextMeshProUGUI lbl,
            bool isCurrentActive,
            Color highlightColor,
            Color dimmedColor) {
            if (btn != null) {
                btn.interactable = !isCurrentActive;
                btn.transform.localScale = isCurrentActive ? new Vector3(0.95f, 0.95f, 1f) : Vector3.one;
            }

            if (img != null)
                img.color = isCurrentActive ? dimmedColor : highlightColor;

            if (lbl != null)
                lbl.color = isCurrentActive ? dimmedLabelColor : activeLabelColor;
        }

        private static ProtoPartMetadata ResolveMetadata(AssemblyPart part) {
            if (part == null)
                return null;

            ProtoPartMetadata meta = part.GetComponent<ProtoPartMetadata>();
            if (meta == null)
                meta = part.GetComponentInParent<ProtoPartMetadata>();
            return meta;
        }

        private AssemblySystem ResolveAssemblySystem() {
            if (assemblySystem == null && interactionController != null)
                assemblySystem = interactionController.AssemblySystem;

            if (assemblySystem == null)
                assemblySystem = FindAnyObjectByType<AssemblySystem>();

            return assemblySystem;
        }

        private void HandlePartSelected(AssemblyPart part) {
            ProtoPartMetadata meta = ResolveMetadata(part);
            if (meta != null)
                activePart = meta;
        }

        private void HandlePartCentered(AssemblyPart part) {
            AssemblySystem sys = ResolveAssemblySystem();
            if (part == null || (sys != null && sys.IsPartConnected(part))) {
                HidePartActionBar();
                return;
            }

            ProtoPartMetadata meta = ResolveMetadata(part);
            if (meta == null)
                return;

            activePart = meta;

            if (partActionTitle != null)
                partActionTitle.text = meta.PartTitle;

            if (partActionSubtitle != null)
                partActionSubtitle.text = meta.IsRepaired
                    ? $"{meta.PuzzleSubtitle} (Repaired)"
                    : meta.PuzzleSubtitle;

            if (partActionBarRoot != null)
                partActionBarRoot.SetActive(true);
        }

        private void HandleGroupRelocated(AssemblyGroup group) {
            HidePartActionBar();

            if (activePart != null && (group == null || activePart.transform.IsChildOf(group.transform)))
                activePart = null;
        }

        private void HandleMode1Click() {
            SwitchToReality(RealityType.A);
        }

        private void HandleMode2Click() {
            SwitchToReality(RealityType.B);
        }

        private void SwitchToReality(RealityType target) {
            if (realityManager == null || realityManager.CurrentReality == target)
                return;

            realityManager.ToggleReality();
        }

        private void HandleDictionaryClick() {
            if (dictionaryBoard != null) {
                dictionaryBoard.Toggle();
                return;
            }

            ShowToast("Dictionary board (14 pairs) is not connected");
        }

        private void HandleRepairClick() {
            if (activePart == null)
                return;

            if (activePart.IsRepaired) {
                ShowToast($"'{activePart.PartTitle}' is already repaired");
                return;
            }

            if (miniGameHost != null && miniGameHost.OpenForPart(activePart)) {
                HidePartActionBar();
                return;
            }

            ShowToast($"Mini-game for '{activePart.PartTitle}' is not configured");
        }

        private void HandlePartRepaired(ProtoPartMetadata part) {
            repairedCount++;

            if (progressText != null)
                progressText.text = $"PARTS REPAIRED: {repairedCount} / 4";

            HidePartActionBar();

            if (part != null)
                ShowToast($"[REPAIRED] {part.PartTitle} ({repairedCount} / 4)");

            if (repairedCount >= 4 && assemblySystem.IsFullyAssembled && victoryRoot != null) {
                victoryRoot.SetActive(true);
                inputRouter?.SetMode(ProtoControlMode.Dictionary);
            }
        }

        private void HandleRestartClick() {
            Scene active = SceneManager.GetActiveScene();
            SceneManager.LoadScene(active.buildIndex >= 0 ? active.buildIndex : 0);
        }

        private void HandleMainMenuClick() {
            if (string.IsNullOrEmpty(mainMenuSceneName))
                return;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SceneManager.LoadScene(mainMenuSceneName);
        }
    }
}
