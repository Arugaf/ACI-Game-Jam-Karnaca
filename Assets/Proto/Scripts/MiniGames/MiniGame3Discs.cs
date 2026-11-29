using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Proto
{
    /// <summary>
    /// Puzzle 3: 3 concentric discs with notches.
    /// Layer [Р] (RealityType.A): non-interactive hint showing colored notches on the 3 rings.
    /// Layer [К] (RealityType.B): colorless notches; perimeter shows color ciphers; rotate rings to align each notch.
    /// </summary>
    public class MiniGame3Discs : MiniGameBase
    {
        private static readonly string[] PerimeterPositionNames = { "Top", "Right", "Bottom", "Left" };
        private static readonly string[] RingNames = { "Outer", "Middle", "Inner" };

        [SerializeField] private TextMeshProUGUI instructionText;
        [SerializeField] private RectTransform[] ringRotors;
        [SerializeField] private Image[] ringNotchImages;
        [SerializeField] private Button[] ringRotateButtons;
        [SerializeField] private TextMeshProUGUI[] perimeterLabels;

        private readonly int[] ringPositions = new int[3];
        private RealityType currentReality = RealityType.A;
        private bool buttonsWired;

        public override int PartIndex => 2;
        public override string DisplayTitle => "Part 3: Concentric Discs (3 Rings)";

        public void Configure(
            TextMeshProUGUI instruction,
            RectTransform[] rotors,
            Image[] notches,
            Button[] rotateButtons,
            TextMeshProUGUI[] perimeter)
        {
            instructionText = instruction;
            ringRotors = rotors;
            ringNotchImages = notches;
            ringRotateButtons = rotateButtons;
            perimeterLabels = perimeter;
            WireButtonsIfNeeded();
        }

        private void Awake()
        {
            WireButtonsIfNeeded();
        }

        private void WireButtonsIfNeeded()
        {
            if (buttonsWired || ringRotateButtons == null)
                return;

            buttonsWired = true;
            for (int i = 0; i < ringRotateButtons.Length; i++)
            {
                if (ringRotateButtons[i] == null)
                    continue;

                int capturedRing = i;
                ringRotateButtons[i].onClick.AddListener(() => RotateRing(capturedRing));
            }
        }

        public override void ResetPuzzle()
        {
            if (miniGameConfig != null)
            {
                IReadOnlyList<int> starts = miniGameConfig.Puzzle3RingStartPositions;
                for (int i = 0; i < ringPositions.Length; i++)
                    ringPositions[i] = i < starts.Count ? ((starts[i] % 4) + 4) % 4 : 0;
            }
            else
            {
                ringPositions[0] = 3;
                ringPositions[1] = 2;
                ringPositions[2] = 0;
            }

            RefreshVisuals();
        }

        public override void ApplyLayer(RealityType reality)
        {
            currentReality = reality;
            RefreshVisuals();
        }

        public override string GetDebugExplanation()
        {
            if (miniGameConfig == null || cipherDatabase == null)
                return string.Empty;

            IReadOnlyList<string> perim = miniGameConfig.Puzzle3PerimeterColorIds;
            IReadOnlyList<string> targets = miniGameConfig.Puzzle3RingTargetColorIds;

            var sb = new StringBuilder(160);
            sb.Append("Hint (align notches): ");
            for (int i = 0; i < targets.Count; i++)
            {
                CipherEntry cEntry = cipherDatabase.GetById(targets[i]);
                string cName = cEntry != null ? cEntry.MeaningEn : targets[i];
                int perimIdx = FindPerimeterIndex(perim, targets[i]);
                string posName = perimIdx >= 0 && perimIdx < PerimeterPositionNames.Length
                    ? PerimeterPositionNames[perimIdx]
                    : "?";

                if (i > 0) sb.Append("  |  ");
                sb.Append($"{RingNames[i]}: {cName} → {posName}");
            }

            return sb.ToString();
        }

        private void RotateRing(int ringIndex)
        {
            if (currentReality != RealityType.B || ringIndex < 0 || ringIndex >= ringPositions.Length)
                return;

            ringPositions[ringIndex] = (ringPositions[ringIndex] + 1) % 4;
            RefreshVisuals();

            if (IsSolved())
                NotifySolved();
        }

        private bool IsSolved()
        {
            if (miniGameConfig == null)
                return false;

            IReadOnlyList<string> perim = miniGameConfig.Puzzle3PerimeterColorIds;
            IReadOnlyList<string> targets = miniGameConfig.Puzzle3RingTargetColorIds;

            for (int i = 0; i < ringPositions.Length && i < targets.Count; i++)
            {
                int p = ringPositions[i];
                if (p < 0 || p >= perim.Count)
                    return false;
                if (perim[p] != targets[i])
                    return false;
            }

            return true;
        }

        private static int FindPerimeterIndex(IReadOnlyList<string> perim, string colorId)
        {
            for (int i = 0; i < perim.Count; i++)
            {
                if (perim[i] == colorId)
                    return i;
            }

            return -1;
        }

        private void RefreshVisuals()
        {
            if (miniGameConfig == null || cipherDatabase == null)
                return;

            bool isRussian = currentReality == RealityType.A;

            if (instructionText != null)
            {
                instructionText.text = isRussian
                    ? "Layer [RU] — HINT: memorize the notch colors on the 3 rings, then switch to [CN]"
                    : "Layer [CN] — INTERACTIVE: rotate the rings to align each notch with its color cipher";
            }

            IReadOnlyList<string> targets = miniGameConfig.Puzzle3RingTargetColorIds;
            IReadOnlyList<string> perim = miniGameConfig.Puzzle3PerimeterColorIds;

            for (int i = 0; i < 3; i++)
            {
                if (ringRotors != null && i < ringRotors.Length && ringRotors[i] != null)
                    ringRotors[i].localRotation = Quaternion.Euler(0f, 0f, -ringPositions[i] * 90f);

                if (ringNotchImages != null && i < ringNotchImages.Length && ringNotchImages[i] != null)
                {
                    if (isRussian && i < targets.Count)
                    {
                        CipherEntry entry = cipherDatabase.GetById(targets[i]);
                        ringNotchImages[i].color = entry != null ? entry.SwatchColor : Color.white;
                    }
                    else
                    {
                        ringNotchImages[i].color = Color.white;
                    }
                }

                if (ringRotateButtons != null && i < ringRotateButtons.Length && ringRotateButtons[i] != null)
                    ringRotateButtons[i].interactable = !isRussian;
            }

            if (perimeterLabels != null)
            {
                for (int p = 0; p < perimeterLabels.Length; p++)
                {
                    if (perimeterLabels[p] == null)
                        continue;

                    if (isRussian)
                    {
                        perimeterLabels[p].text = "—";
                        perimeterLabels[p].fontSize = 24f;
                        perimeterLabels[p].color = new Color(0.50f, 0.56f, 0.68f, 0.7f);
                    }
                    else if (p < perim.Count)
                    {
                        CipherEntry entry = cipherDatabase.GetById(perim[p]);
                        perimeterLabels[p].text = entry != null ? entry.ActiveCipherText : perim[p];
                        perimeterLabels[p].fontSize = entry != null && entry.ExclusiveLayer == LayerMode.Chinese ? 34f : 22f;
                        perimeterLabels[p].color = Color.white;
                    }
                }
            }
        }
    }
}
