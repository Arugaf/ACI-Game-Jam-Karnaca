using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Proto
{
    public class ProtoHudController : MonoBehaviour
    {
        [Header("Systems")]
        [SerializeField] private RealityManager realityManager;
        [SerializeField] private AssemblyInteractionController interactionController;
        [SerializeField] private ProtoInputRouter inputRouter;
        [SerializeField] private CipherDatabase cipherDatabase;
        [SerializeField] private DictionaryBoardController dictionaryBoard;
        [SerializeField] private MiniGameHostUI miniGameHost;

        [Header("HUD Elements")]
        [SerializeField] private TextMeshProUGUI progressText;
        [SerializeField] private TextMeshProUGUI layerBadgeText;
        [SerializeField] private Button layerToggleButton;
        [SerializeField] private Image layerToggleButtonImage;
        [SerializeField] private TextMeshProUGUI layerToggleButtonLabel;
        [SerializeField] private Button dictionaryButton;
        [SerializeField] private TextMeshProUGUI cjkPreviewText;

        [Header("Centered Part Action Bar")]
        [SerializeField] private GameObject partActionBarRoot;
        [SerializeField] private TextMeshProUGUI partActionTitle;
        [SerializeField] private TextMeshProUGUI partActionSubtitle;
        [SerializeField] private Button repairButton;
        [SerializeField] private Button hideBarButton;

        [Header("Toast")]
        [SerializeField] private GameObject toastRoot;
        [SerializeField] private TextMeshProUGUI toastText;
        [SerializeField] private float toastDuration = 2.4f;

        [Header("Victory Screen")]
        [SerializeField] private GameObject victoryRoot;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button continueButton;

        [Header("Layer Colors")]
        [SerializeField] private Color russianButtonColor = new Color(0.15f, 0.42f, 0.78f, 1f);
        [SerializeField] private Color chineseButtonColor = new Color(0.78f, 0.22f, 0.18f, 1f);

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
            Button toggleBtn,
            Image toggleImg,
            TextMeshProUGUI toggleLbl,
            Button dictBtn,
            TextMeshProUGUI cjkPreview,
            GameObject actionBarRoot,
            TextMeshProUGUI actionTitle,
            TextMeshProUGUI actionSub,
            Button repairBtn,
            Button hideBtn,
            GameObject toastObj,
            TextMeshProUGUI toastLbl)
        {
            realityManager = realityMgr;
            interactionController = interactionCtrl;
            inputRouter = router;
            cipherDatabase = database;
            progressText = progress;
            layerBadgeText = badge;
            layerToggleButton = toggleBtn;
            layerToggleButtonImage = toggleImg;
            layerToggleButtonLabel = toggleLbl;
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

        public void SetDictionaryBoard(DictionaryBoardController board)
        {
            dictionaryBoard = board;
        }

        public void SetMiniGameHost(MiniGameHostUI host)
        {
            miniGameHost = host;
        }

        public void SetVictoryOverlay(GameObject root, Button restartBtn, Button continueBtn)
        {
            victoryRoot = root;
            restartButton = restartBtn;
            continueButton = continueBtn;
        }

        private void Awake()
        {
            if (partActionBarRoot != null) partActionBarRoot.SetActive(false);
            if (toastRoot != null) toastRoot.SetActive(false);
            if (victoryRoot != null) victoryRoot.SetActive(false);
        }

        private void OnEnable()
        {
            if (realityManager != null)
            {
                realityManager.RealityChanged += HandleRealityChanged;
                HandleRealityChanged(realityManager.CurrentReality);
            }

            if (interactionController != null)
            {
                interactionController.PartCentered += HandlePartCentered;
                interactionController.PartSelected += HandlePartSelected;
            }

            if (layerToggleButton != null)
                layerToggleButton.onClick.AddListener(HandleToggleLayerClick);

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
                continueButton.onClick.AddListener(HandleContinueClick);

            RefreshStaticLabels();
        }

        private void OnDisable()
        {
            if (realityManager != null)
                realityManager.RealityChanged -= HandleRealityChanged;

            if (interactionController != null)
            {
                interactionController.PartCentered -= HandlePartCentered;
                interactionController.PartSelected -= HandlePartSelected;
            }

            if (layerToggleButton != null)
                layerToggleButton.onClick.RemoveListener(HandleToggleLayerClick);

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
                continueButton.onClick.RemoveListener(HandleContinueClick);
        }

        private void Update()
        {
            if (toastTimer > 0f)
            {
                toastTimer -= Time.deltaTime;
                if (toastTimer <= 0f && toastRoot != null)
                    toastRoot.SetActive(false);
            }
        }

        public void ShowToast(string message)
        {
            if (toastRoot == null || toastText == null)
                return;

            toastText.text = message;
            toastRoot.SetActive(true);
            toastTimer = toastDuration;
        }

        public void HidePartActionBar()
        {
            if (partActionBarRoot != null)
                partActionBarRoot.SetActive(false);
        }

        private void RefreshStaticLabels()
        {
            if (progressText != null)
                progressText.text = "Parts: 0 / 4";

            if (cjkPreviewText != null && cipherDatabase != null)
                cjkPreviewText.text = $"Ciphers [CN]: {cipherDatabase.GetAllChineseGlyphsString()}";
        }

        private void HandleRealityChanged(RealityType reality)
        {
            bool isRu = reality == RealityType.A;

            if (layerBadgeText != null)
                layerBadgeText.text = isRu ? "Mode: [RU]" : "Mode: [CN]";

            if (layerToggleButtonLabel != null)
                layerToggleButtonLabel.text = isRu ? "Layer: [RU] -> [CN]" : "Layer: [CN] -> [RU]";

            if (layerToggleButtonImage != null)
                layerToggleButtonImage.color = isRu ? russianButtonColor : chineseButtonColor;
        }

        private static ProtoPartMetadata ResolveMetadata(AssemblyPart part)
        {
            if (part == null)
                return null;

            ProtoPartMetadata meta = part.GetComponent<ProtoPartMetadata>();
            if (meta == null)
                meta = part.GetComponentInParent<ProtoPartMetadata>();
            return meta;
        }

        private void HandlePartSelected(AssemblyPart part)
        {
            ProtoPartMetadata meta = ResolveMetadata(part);
            if (meta != null)
                activePart = meta;
        }

        private void HandlePartCentered(AssemblyPart part)
        {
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

        private void HandleToggleLayerClick()
        {
            realityManager?.ToggleReality();
        }

        private void HandleDictionaryClick()
        {
            if (dictionaryBoard != null)
            {
                dictionaryBoard.Toggle();
                return;
            }

            ShowToast("Dictionary board (14 pairs) is not connected");
        }

        private void HandleRepairClick()
        {
            if (activePart == null)
                return;

            if (activePart.IsRepaired)
            {
                ShowToast($"'{activePart.PartTitle}' is already repaired");
                return;
            }

            if (miniGameHost != null && miniGameHost.OpenForPart(activePart))
            {
                HidePartActionBar();
                return;
            }

            ShowToast($"Mini-game for '{activePart.PartTitle}' is not configured");
        }

        private void HandlePartRepaired(ProtoPartMetadata part)
        {
            repairedCount++;

            if (progressText != null)
                progressText.text = $"Parts: {repairedCount} / 4";

            HidePartActionBar();

            if (part != null)
                ShowToast($"Repaired: {part.PartTitle} ({repairedCount} / 4)");

            if (repairedCount >= 4 && victoryRoot != null)
            {
                victoryRoot.SetActive(true);
                inputRouter?.SetMode(ProtoControlMode.Dictionary);
            }
        }

        private void HandleRestartClick()
        {
            Scene active = SceneManager.GetActiveScene();
            SceneManager.LoadScene(active.buildIndex >= 0 ? active.buildIndex : 0);
        }

        private void HandleContinueClick()
        {
            if (victoryRoot != null)
                victoryRoot.SetActive(false);

            inputRouter?.SetMode(ProtoControlMode.Explore);
        }
    }
}
