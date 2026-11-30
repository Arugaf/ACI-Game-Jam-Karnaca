using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Proto
{
    /// <summary>
    /// Guided onboarding flow for Proto_Greybox:
    /// 1) Sequential controls intro (with NEXT & auto-advance)
    /// 2) Detach 1st part (Ctrl + LMB)
    /// 3) Disassemble all remaining parts
    /// 4) Select the Left Solar Wing (2x LMB -> REPAIR)
    /// 5) Open the Robot Terminal / Dictionary
    /// 6) Explore all 4 terminal tabs (persists reminder if closed early)
    /// 7) Decode at least one correct cipher-meaning pair in DICTIONARY
    /// 8) Prompt to close the terminal only after a correct match is made
    /// </summary>
    public class ProtoTutorialController : MonoBehaviour
    {
        private enum TutorialStep
        {
            ControlsIntro,
            DetachFirstPart,
            DisassembleAll,
            SelectWingPart,
            OpenDictionary,
            ExploreDictionaryTabs,
            DecodeFirstWord,
            CloseDictionaryPrompt,
            Completed
        }

        private struct ControlTip
        {
            public string Title;
            public string Body;
        }

        private static readonly ControlTip[] ControlTips =
        {
            new ControlTip { Title = "CONTROLS (1/8) // GRAB & MOVE", Body = "Hold <b>LMB</b> on any part and drag to move it in zero gravity." },
            new ControlTip { Title = "CONTROLS (2/8) // CAMERA", Body = "Hold <b>Mouse Wheel</b> and drag to look around." },
            new ControlTip { Title = "CONTROLS (3/8) // ROTATE", Body = "Hold <b>RMB</b> and drag to rotate the part you are holding." },
            new ControlTip { Title = "CONTROLS (4/8) // DEPTH CONTROL", Body = "Hold <b>LMB</b> or <b>RMB</b> and rotate the <b>Mouse Wheel</b> to move the part closer or further away." },
            new ControlTip { Title = "CONTROLS (5/8) // REALITY LAYERS", Body = "Press <b>Tab</b> (or click the bottom corner buttons) to switch between <b>[RU]</b> and <b>[CN]</b>." },
            new ControlTip { Title = "CONTROLS (6/8) // DETACH PARTS", Body = "Hold <b>Ctrl + LMB</b> on a connected part and pull to detach it." },
            new ControlTip { Title = "CONTROLS (7/8) // INSPECT & REPAIR", Body = "Double-click (<b>2× LMB</b>) a detached part to center it and open <b>REPAIR</b>." },
            new ControlTip { Title = "CONTROLS (8/8) // REASSEMBLE", Body = "Hold <b>Alt + LMB</b> while dragging a part near a socket to snap it back." }
        };

        private static readonly string[] TabNames = { "DICTIONARY", "COMPASS", "WIRING", "INDICATORS" };

        [Header("Systems")]
        [SerializeField] private AssemblySystem assemblySystem;
        [SerializeField] private AssemblyInteractionController interactionController;
        [SerializeField] private MiniGameHostUI miniGameHost;
        [SerializeField] private DictionaryBoardController dictionaryBoard;

        [Header("UI")]
        [SerializeField] private GameObject bannerRoot;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI bodyText;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button skipButton;
        [SerializeField] private RectTransform hudDictionaryButtonRect;
        [SerializeField] private RectTransform miniGameDictionaryButtonRect;

        [Header("Timing")]
        [SerializeField, Min(0.5f)] private float controlTipDuration = 3.2f;
        [SerializeField, Min(0.5f)] private float completedBannerDuration = 3.0f;

        private TutorialStep currentStep = TutorialStep.ControlsIntro;
        private int controlTipIndex;
        private float stepTimer;
        private bool wingCentered;
        private bool[] visitedTabs;
        private int visitedTabCount;
        private bool isPulseActive;

        public void Configure(
            AssemblySystem system,
            AssemblyInteractionController interaction,
            MiniGameHostUI host,
            DictionaryBoardController dictionary,
            GameObject root,
            TextMeshProUGUI title,
            TextMeshProUGUI body,
            Button nextBtn,
            Button skipBtn,
            RectTransform hudDictBtnRect,
            RectTransform miniGameDictBtnRect)
        {
            assemblySystem = system;
            interactionController = interaction;
            miniGameHost = host;
            dictionaryBoard = dictionary;
            bannerRoot = root;
            titleText = title;
            bodyText = body;
            nextButton = nextBtn;
            skipButton = skipBtn;
            hudDictionaryButtonRect = hudDictBtnRect;
            miniGameDictionaryButtonRect = miniGameDictBtnRect;
        }

        private void OnEnable()
        {
            if (assemblySystem != null)
                assemblySystem.ConnectionBroken += HandleConnectionBroken;

            if (interactionController != null)
                interactionController.PartCentered += HandlePartCentered;

            if (miniGameHost != null)
                miniGameHost.MiniGameOpened += HandleMiniGameOpened;

            if (dictionaryBoard != null)
            {
                dictionaryBoard.Opened += HandleDictionaryOpened;
                dictionaryBoard.Closed += HandleDictionaryClosed;
                dictionaryBoard.TabSelected += HandleDictionaryTabSelected;
                dictionaryBoard.BoardChanged += HandleDictionaryBoardChanged;
            }

            if (nextButton != null)
                nextButton.onClick.AddListener(HandleNextClick);

            if (skipButton != null)
                skipButton.onClick.AddListener(SkipTutorial);
        }

        private void Start()
        {
            int tabCount = dictionaryBoard != null && dictionaryBoard.TabCount > 0 ? dictionaryBoard.TabCount : 4;
            visitedTabs = new bool[tabCount];
            visitedTabCount = 0;
            EnterStep(TutorialStep.ControlsIntro);
        }

        private void OnDisable()
        {
            if (assemblySystem != null)
                assemblySystem.ConnectionBroken -= HandleConnectionBroken;

            if (interactionController != null)
                interactionController.PartCentered -= HandlePartCentered;

            if (miniGameHost != null)
                miniGameHost.MiniGameOpened -= HandleMiniGameOpened;

            if (dictionaryBoard != null)
            {
                dictionaryBoard.Opened -= HandleDictionaryOpened;
                dictionaryBoard.Closed -= HandleDictionaryClosed;
                dictionaryBoard.TabSelected -= HandleDictionaryTabSelected;
                dictionaryBoard.BoardChanged -= HandleDictionaryBoardChanged;
            }

            if (nextButton != null)
                nextButton.onClick.RemoveListener(HandleNextClick);

            if (skipButton != null)
                skipButton.onClick.RemoveListener(SkipTutorial);

            ResetDictionaryButtonScale();
        }

        private void Update()
        {
            // if (currentStep == TutorialStep.ControlsIntro)
            // {
            //     stepTimer -= Time.unscaledDeltaTime;
            //     if (stepTimer <= 0f)
            //         AdvanceControlTip();
            // }
            // else
            
            if (currentStep == TutorialStep.Completed)
            {
                if (bannerRoot != null && bannerRoot.activeSelf)
                {
                    stepTimer -= Time.unscaledDeltaTime;
                    if (stepTimer <= 0f)
                        bannerRoot.SetActive(false);
                }
            }

            UpdateDictionaryPulse();
        }

        public void SkipTutorial()
        {
            currentStep = TutorialStep.Completed;
            isPulseActive = false;
            ResetDictionaryButtonScale();
            if (bannerRoot != null)
                bannerRoot.SetActive(false);
        }

        private void HandleNextClick()
        {
            if (currentStep == TutorialStep.ControlsIntro)
                AdvanceControlTip();
        }

        private void AdvanceControlTip()
        {
            controlTipIndex++;
            if (controlTipIndex < ControlTips.Length)
            {
                stepTimer = controlTipDuration;
                RefreshBanner();
            }
            else
            {
                EnterStep(TutorialStep.DetachFirstPart);
            }
        }

        private void EnterStep(TutorialStep step)
        {
            currentStep = step;
            isPulseActive = false;
            ResetDictionaryButtonScale();

            switch (step)
            {
                case TutorialStep.ControlsIntro:
                    controlTipIndex = 0;
                    stepTimer = controlTipDuration;
                    break;

                case TutorialStep.DetachFirstPart:
                    if (assemblySystem != null && assemblySystem.Connections.Count == 0)
                    {
                        EnterStep(TutorialStep.SelectWingPart);
                        return;
                    }
                    break;

                case TutorialStep.DisassembleAll:
                    if (assemblySystem != null && assemblySystem.Connections.Count == 0)
                    {
                        EnterStep(TutorialStep.SelectWingPart);
                        return;
                    }
                    break;

                case TutorialStep.SelectWingPart:
                    wingCentered = false;
                    break;

                case TutorialStep.OpenDictionary:
                    if (dictionaryBoard != null && dictionaryBoard.IsOpen)
                    {
                        MarkTabVisited(dictionaryBoard.ActiveTabIndex);
                        EnterStep(TutorialStep.ExploreDictionaryTabs);
                        return;
                    }
                    isPulseActive = true;
                    break;

                case TutorialStep.ExploreDictionaryTabs:
                    if (dictionaryBoard != null && dictionaryBoard.IsOpen)
                        MarkTabVisited(dictionaryBoard.ActiveTabIndex);
                    isPulseActive = dictionaryBoard == null || !dictionaryBoard.IsOpen;
                    break;

                case TutorialStep.DecodeFirstWord:
                    if (dictionaryBoard != null && dictionaryBoard.HasAnyCorrectMatch())
                    {
                        EnterStep(TutorialStep.CloseDictionaryPrompt);
                        return;
                    }
                    isPulseActive = dictionaryBoard == null || !dictionaryBoard.IsOpen;
                    break;

                case TutorialStep.CloseDictionaryPrompt:
                    if (dictionaryBoard == null || !dictionaryBoard.IsOpen)
                    {
                        EnterStep(TutorialStep.Completed);
                        return;
                    }
                    break;

                case TutorialStep.Completed:
                    stepTimer = completedBannerDuration;
                    break;
            }

            RefreshBanner();
        }

        private void RefreshBanner()
        {
            if (bannerRoot == null)
                return;

            bannerRoot.SetActive(true);

            if (nextButton != null)
                nextButton.gameObject.SetActive(currentStep == TutorialStep.ControlsIntro);

            if (skipButton != null)
                skipButton.gameObject.SetActive(currentStep != TutorialStep.Completed);

            string title = string.Empty;
            string body = string.Empty;

            switch (currentStep)
            {
                case TutorialStep.ControlsIntro:
                    ControlTip tip = ControlTips[Mathf.Clamp(controlTipIndex, 0, ControlTips.Length - 1)];
                    title = tip.Title;
                    body = tip.Body;
                    break;

                case TutorialStep.DetachFirstPart:
                    title = "STEP 1 // DETACH A PART";
                    body = "Hold <b>Ctrl + LMB</b> on any attached satellite part and pull it away to break its connection.";
                    break;

                case TutorialStep.DisassembleAll:
                    int remaining = assemblySystem != null ? assemblySystem.Connections.Count : 0;
                    title = "STEP 2 // FULL DISASSEMBLY";
                    body = $"Detach all remaining satellite parts using <b>Ctrl + LMB</b> (connections left: <b>{remaining}</b>).";
                    break;

                case TutorialStep.SelectWingPart:
                    title = "STEP 3 // SELECT SOLAR WING";
                    body = wingCentered
                        ? "Solar Wing selected! Click <b>REPAIR</b> on the bottom bar to inspect its cipher puzzle."
                        : "Double-click (<b>2× LMB</b>) the <b>Left Solar Wing</b> (Part 1: Sequence Grid), then click <b>REPAIR</b>.";
                    break;

                case TutorialStep.OpenDictionary:
                    title = "STEP 4 // OPEN TERMINAL";
                    body = "Notice the <b>?</b> marks above unknown ciphers. Click <b>TERMINAL</b> (or <b>[ TERMINAL / DICT ]</b>) to decode them.";
                    break;

                case TutorialStep.ExploreDictionaryTabs:
                    bool dictOpenForTabs = dictionaryBoard != null && dictionaryBoard.IsOpen;
                    int totalTabs = visitedTabs != null ? visitedTabs.Length : 4;
                    if (!dictOpenForTabs)
                    {
                        title = "STEP 5 // TERMINAL REQUIRED";
                        body = "Terminal closed! Re-open <b>[ TERMINAL / DICT ]</b> and inspect all tabs before solving the puzzle.";
                    }
                    else
                    {
                        title = $"STEP 5 // EXPLORE TERMINAL ({visitedTabCount}/{totalTabs})";
                        body = $"Click through all tabs ({BuildRemainingTabsText()}) and toggle <b>[RU] ↔ [CN]</b> to gather clues.";
                    }
                    break;

                case TutorialStep.DecodeFirstWord:
                    bool dictOpenForDecode = dictionaryBoard != null && dictionaryBoard.IsOpen;
                    if (!dictOpenForDecode)
                    {
                        title = "STEP 6 // TERMINAL REQUIRED";
                        body = "Terminal closed! Re-open <b>[ TERMINAL / DICT ]</b> and match at least one cipher to its meaning.";
                    }
                    else
                    {
                        title = "STEP 6 // DECODE A CIPHER";
                        body = "Open the <b>DICTIONARY</b> tab and drag at least one cipher tile into its matching meaning slot.";
                    }
                    break;

                case TutorialStep.CloseDictionaryPrompt:
                    title = "STEP 7 // CIPHER DECODED";
                    body = "Correct match decoded! You can now close the Terminal (<b>CLOSE</b>) and return to repairing the part.";
                    break;

                case TutorialStep.Completed:
                    title = "TRAINING COMPLETE";
                    body = "Use the Terminal to decode remaining ciphers (<b>?</b>), repair all 4 parts, and reassemble with <b>Alt + LMB</b>.";
                    break;
            }

            if (titleText != null)
                titleText.text = title;

            if (bodyText != null)
                bodyText.text = body;
        }

        private string BuildRemainingTabsText()
        {
            if (visitedTabs == null)
                return string.Empty;

            var sb = new System.Text.StringBuilder(64);
            for (int i = 0; i < visitedTabs.Length; i++)
            {
                if (visitedTabs[i])
                    continue;

                if (sb.Length > 0)
                    sb.Append(", ");

                sb.Append(i < TabNames.Length ? TabNames[i] : $"Tab {i + 1}");
            }

            return sb.Length > 0 ? sb.ToString() : "all visited";
        }

        private void HandleConnectionBroken(AssemblyConnection connection)
        {
            if (currentStep == TutorialStep.DetachFirstPart)
            {
                if (assemblySystem != null && assemblySystem.Connections.Count > 0)
                    EnterStep(TutorialStep.DisassembleAll);
                else
                    EnterStep(TutorialStep.SelectWingPart);
            }
            else if (currentStep == TutorialStep.DisassembleAll)
            {
                if (assemblySystem == null || assemblySystem.Connections.Count == 0)
                    EnterStep(TutorialStep.SelectWingPart);
                else
                    RefreshBanner();
            }
        }

        private void HandlePartCentered(AssemblyPart part)
        {
            if (currentStep != TutorialStep.SelectWingPart || part == null)
                return;

            ProtoPartMetadata meta = part.GetComponent<ProtoPartMetadata>();
            if (meta == null)
                meta = part.GetComponentInParent<ProtoPartMetadata>();

            if (meta != null && meta.PartIndex == 0)
            {
                wingCentered = true;
                RefreshBanner();
            }
        }

        private void HandleMiniGameOpened(ProtoPartMetadata part)
        {
            if (currentStep == TutorialStep.SelectWingPart && part != null && part.PartIndex == 0)
                EnterStep(TutorialStep.OpenDictionary);
        }

        private void HandleDictionaryOpened()
        {
            if (currentStep == TutorialStep.OpenDictionary)
            {
                MarkTabVisited(dictionaryBoard != null ? dictionaryBoard.ActiveTabIndex : 0);
                EnterStep(TutorialStep.ExploreDictionaryTabs);
            }
            else if (currentStep == TutorialStep.ExploreDictionaryTabs)
            {
                isPulseActive = false;
                ResetDictionaryButtonScale();
                MarkTabVisited(dictionaryBoard != null ? dictionaryBoard.ActiveTabIndex : 0);
                if (AreAllTabsVisited())
                {
                    EnterStep(dictionaryBoard != null && dictionaryBoard.HasAnyCorrectMatch()
                        ? TutorialStep.CloseDictionaryPrompt
                        : TutorialStep.DecodeFirstWord);
                }
                else
                {
                    RefreshBanner();
                }
            }
            else if (currentStep == TutorialStep.DecodeFirstWord)
            {
                isPulseActive = false;
                ResetDictionaryButtonScale();
                if (dictionaryBoard != null && dictionaryBoard.HasAnyCorrectMatch())
                    EnterStep(TutorialStep.CloseDictionaryPrompt);
                else
                    RefreshBanner();
            }
        }

        private void HandleDictionaryClosed()
        {
            if (currentStep == TutorialStep.ExploreDictionaryTabs || currentStep == TutorialStep.DecodeFirstWord)
            {
                isPulseActive = true;
                RefreshBanner();
            }
            else if (currentStep == TutorialStep.CloseDictionaryPrompt)
            {
                EnterStep(TutorialStep.Completed);
            }
        }

        private void HandleDictionaryTabSelected(int tabIndex)
        {
            if (currentStep != TutorialStep.ExploreDictionaryTabs)
                return;

            MarkTabVisited(tabIndex);
            if (AreAllTabsVisited())
            {
                EnterStep(dictionaryBoard != null && dictionaryBoard.HasAnyCorrectMatch()
                    ? TutorialStep.CloseDictionaryPrompt
                    : TutorialStep.DecodeFirstWord);
            }
            else
            {
                RefreshBanner();
            }
        }

        private void HandleDictionaryBoardChanged()
        {
            if (dictionaryBoard == null)
                return;

            if (currentStep == TutorialStep.DecodeFirstWord && dictionaryBoard.HasAnyCorrectMatch())
                EnterStep(TutorialStep.CloseDictionaryPrompt);
            else if (currentStep == TutorialStep.CloseDictionaryPrompt && !dictionaryBoard.HasAnyCorrectMatch())
                EnterStep(TutorialStep.DecodeFirstWord);
        }

        private void MarkTabVisited(int index)
        {
            if (visitedTabs == null || index < 0 || index >= visitedTabs.Length || visitedTabs[index])
                return;

            visitedTabs[index] = true;
            visitedTabCount++;
        }

        private bool AreAllTabsVisited()
        {
            return visitedTabs != null && visitedTabCount >= visitedTabs.Length;
        }

        private void UpdateDictionaryPulse()
        {
            if (!isPulseActive)
                return;

            float s = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 5.5f);
            Vector3 scale = new Vector3(s, s, 1f);

            if (hudDictionaryButtonRect != null && hudDictionaryButtonRect.gameObject.activeInHierarchy)
                hudDictionaryButtonRect.localScale = scale;

            if (miniGameDictionaryButtonRect != null && miniGameDictionaryButtonRect.gameObject.activeInHierarchy)
                miniGameDictionaryButtonRect.localScale = scale;
        }

        private void ResetDictionaryButtonScale()
        {
            if (hudDictionaryButtonRect != null)
                hudDictionaryButtonRect.localScale = Vector3.one;

            if (miniGameDictionaryButtonRect != null)
                miniGameDictionaryButtonRect.localScale = Vector3.one;
        }
    }
}
