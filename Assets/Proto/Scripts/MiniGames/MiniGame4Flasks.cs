using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Proto
{
    /// <summary>
    /// Puzzle 4: 3 flasks with colored liquids (levels 1..6).
    /// Layer [Р] (RealityType.A): non-interactive hint showing encrypted color & level requirements per flask.
    /// Layer [К] (RealityType.B): interactive canisters + flasks (LMB = +1 unit, RMB or "−" = -1 unit).
    /// </summary>
    public class MiniGame4Flasks : MiniGameBase
    {
        private const float MaxFillHeight = 276f;
        private static readonly string[] CanisterColorIds = { "col_yellow", "col_blue", "col_green" };

        [SerializeField] private TextMeshProUGUI instructionText;
        [SerializeField] private GameObject hintPanelRoot;
        [SerializeField] private TextMeshProUGUI[] hintFlaskLabels;
        [SerializeField] private GameObject interactiveRoot;
        [SerializeField] private Button[] canisterButtons;
        [SerializeField] private Image[] canisterOutlines;
        [SerializeField] private Image[] flaskFillBars;
        [SerializeField] private TextMeshProUGUI[] flaskLevelTexts;
        [SerializeField] private Button[] flaskDrainButtons;

        private readonly string[] flaskColorIds = new string[3];
        private readonly int[] flaskLevels = new int[3];
        private string selectedColorId = "col_yellow";
        private RealityType currentReality = RealityType.A;
        private bool buttonsWired;

        public override int PartIndex => 3;
        public override string DisplayTitle => "Part 4: Three Liquid Flasks (1–6)";

        public void Configure(
            TextMeshProUGUI instruction,
            GameObject hintRoot,
            TextMeshProUGUI[] hintLabels,
            GameObject interRoot,
            Button[] canisters,
            Image[] outlines,
            Image[] fillBars,
            TextMeshProUGUI[] levelTexts,
            Button[] drainButtons)
        {
            instructionText = instruction;
            hintPanelRoot = hintRoot;
            hintFlaskLabels = hintLabels;
            interactiveRoot = interRoot;
            canisterButtons = canisters;
            canisterOutlines = outlines;
            flaskFillBars = fillBars;
            flaskLevelTexts = levelTexts;
            flaskDrainButtons = drainButtons;
            WireButtonsIfNeeded();
        }

        private void Awake()
        {
            WireButtonsIfNeeded();
        }

        private void WireButtonsIfNeeded()
        {
            if (buttonsWired)
                return;

            buttonsWired = true;

            if (canisterButtons != null)
            {
                for (int i = 0; i < canisterButtons.Length && i < CanisterColorIds.Length; i++)
                {
                    if (canisterButtons[i] == null)
                        continue;

                    string capturedId = CanisterColorIds[i];
                    canisterButtons[i].onClick.AddListener(() => SelectCanister(capturedId));
                }
            }

            if (flaskDrainButtons != null)
            {
                for (int i = 0; i < flaskDrainButtons.Length; i++)
                {
                    if (flaskDrainButtons[i] == null)
                        continue;

                    int capturedIdx = i;
                    flaskDrainButtons[i].onClick.AddListener(() => DrainFromFlask(capturedIdx));
                }
            }
        }

        public override void ResetPuzzle()
        {
            selectedColorId = CanisterColorIds[0];
            for (int i = 0; i < 3; i++)
            {
                flaskColorIds[i] = string.Empty;
                flaskLevels[i] = 0;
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

            IReadOnlyList<FlaskTarget> targets = miniGameConfig.Puzzle4FlaskTargets;
            var sb = new StringBuilder(160);
            sb.Append("Hint (flasks): ");
            for (int i = 0; i < targets.Count; i++)
            {
                CipherEntry cEntry = cipherDatabase.GetById(targets[i].ColorId);
                CipherEntry nEntry = cipherDatabase.GetById(targets[i].NumberId);
                string cName = cEntry != null ? cEntry.MeaningEn : targets[i].ColorId;
                int val = nEntry != null ? nEntry.NumberValue : 0;
                if (i > 0) sb.Append("  |  ");
                sb.Append($"Flask {i + 1}: {cName}, {val}/6");
            }

            return sb.ToString();
        }

        public void SelectCanister(string colorId)
        {
            if (currentReality != RealityType.B)
                return;

            selectedColorId = colorId;
            RefreshVisuals();
        }

        public void PourIntoFlask(int flaskIndex)
        {
            if (currentReality != RealityType.B || flaskIndex < 0 || flaskIndex >= 3)
                return;

            if (flaskColorIds[flaskIndex] != selectedColorId)
            {
                flaskColorIds[flaskIndex] = selectedColorId;
                flaskLevels[flaskIndex] = 1;
            }
            else if (flaskLevels[flaskIndex] < 6)
            {
                flaskLevels[flaskIndex]++;
            }

            RefreshVisuals();

            if (IsSolved())
                NotifySolved();
        }

        public void DrainFromFlask(int flaskIndex)
        {
            if (currentReality != RealityType.B || flaskIndex < 0 || flaskIndex >= 3)
                return;

            if (flaskLevels[flaskIndex] > 0)
            {
                flaskLevels[flaskIndex]--;
                if (flaskLevels[flaskIndex] == 0)
                    flaskColorIds[flaskIndex] = string.Empty;
            }

            RefreshVisuals();

            if (IsSolved())
                NotifySolved();
        }

        private bool IsSolved()
        {
            if (miniGameConfig == null || cipherDatabase == null)
                return false;

            IReadOnlyList<FlaskTarget> targets = miniGameConfig.Puzzle4FlaskTargets;
            for (int i = 0; i < 3 && i < targets.Count; i++)
            {
                CipherEntry numEntry = cipherDatabase.GetById(targets[i].NumberId);
                int targetLevel = numEntry != null ? numEntry.NumberValue : 0;

                if (flaskColorIds[i] != targets[i].ColorId || flaskLevels[i] != targetLevel)
                    return false;
            }

            return true;
        }

        private void RefreshVisuals()
        {
            if (miniGameConfig == null || cipherDatabase == null)
                return;

            bool isRussian = currentReality == RealityType.A;

            if (hintPanelRoot != null)
                hintPanelRoot.SetActive(isRussian);

            if (interactiveRoot != null)
                interactiveRoot.SetActive(!isRussian);

            if (instructionText != null)
            {
                instructionText.text = isRussian
                    ? "Layer [RU] — HINT: decode the target color and level (1–6) for each flask, then switch to [CN]"
                    : "Layer [CN] — INTERACTIVE: pick a canister; LMB on flask (+1), RMB or '−' (−1)";
            }

            if (isRussian)
            {
                IReadOnlyList<FlaskTarget> targets = miniGameConfig.Puzzle4FlaskTargets;
                if (hintFlaskLabels != null)
                {
                    for (int i = 0; i < hintFlaskLabels.Length && i < targets.Count; i++)
                    {
                        if (hintFlaskLabels[i] == null)
                            continue;

                        CipherEntry cEntry = cipherDatabase.GetById(targets[i].ColorId);
                        CipherEntry nEntry = cipherDatabase.GetById(targets[i].NumberId);
                        string cCipher = cEntry != null ? cEntry.ActiveCipherText : targets[i].ColorId;
                        string nCipher = nEntry != null ? nEntry.ActiveCipherText : targets[i].NumberId;
                        hintFlaskLabels[i].text = $"Flask {i + 1}\n\nColor: {cCipher}\nLevel: {nCipher}";
                    }
                }
            }
            else
            {
                if (canisterOutlines != null)
                {
                    for (int i = 0; i < canisterOutlines.Length && i < CanisterColorIds.Length; i++)
                    {
                        if (canisterOutlines[i] != null)
                        {
                            bool selected = CanisterColorIds[i] == selectedColorId;
                            canisterOutlines[i].color = selected
                                ? Color.white
                                : new Color(0.22f, 0.26f, 0.34f, 1f);
                        }
                    }
                }

                for (int i = 0; i < 3; i++)
                {
                    if (flaskFillBars != null && i < flaskFillBars.Length && flaskFillBars[i] != null)
                    {
                        float ratio = flaskLevels[i] / 6f;
                        RectTransform fillRt = flaskFillBars[i].rectTransform;
                        Vector2 sd = fillRt.sizeDelta;
                        sd.y = MaxFillHeight * ratio;
                        fillRt.sizeDelta = sd;

                        CipherEntry cEntry = !string.IsNullOrEmpty(flaskColorIds[i])
                            ? cipherDatabase.GetById(flaskColorIds[i])
                            : null;
                        flaskFillBars[i].color = cEntry != null ? cEntry.SwatchColor : Color.clear;
                    }

                    if (flaskLevelTexts != null && i < flaskLevelTexts.Length && flaskLevelTexts[i] != null)
                        flaskLevelTexts[i].text = $"{flaskLevels[i]} / 6";
                }
            }
        }
    }
}
