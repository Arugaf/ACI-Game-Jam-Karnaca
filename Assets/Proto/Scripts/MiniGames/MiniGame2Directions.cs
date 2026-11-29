using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Proto
{
    /// <summary>
    /// Puzzle 2: 5x5 color-to-direction grid.
    /// Layer [Р] (RealityType.A): non-interactive hint showing 4 cipher pairs (Color -> Direction).
    /// Layer [К] (RealityType.B): interactive 5x5 grid with a colored center cell and 4 directional arrow buttons.
    /// </summary>
    public class MiniGame2Directions : MiniGameBase
    {
        [SerializeField] private GameObject hintPanelRoot;
        [SerializeField] private Transform hintListContainer;
        [SerializeField] private GameObject interactiveGridRoot;
        [SerializeField] private RectTransform gridContainer;
        [SerializeField] private TextMeshProUGUI instructionText;

        [Header("Colors")]
        [SerializeField] private Color inactiveCellColor = new Color(0.11f, 0.14f, 0.21f, 1f);
        [SerializeField] private Color arrowButtonColor = new Color(0.24f, 0.30f, 0.42f, 1f);
        [SerializeField] private Color arrowErrorColor = new Color(0.86f, 0.22f, 0.22f, 1f);
        [SerializeField] private Color hintRowColor = new Color(0.14f, 0.20f, 0.32f, 1f);

        private readonly Image[] gridImages = new Image[25];
        private bool isBuilt;
        private int currentRound;
        private int errorCellIndex = -1;
        private float errorFlashTimer;
        private RealityType currentReality = RealityType.A;

        public override int PartIndex => 1;
        public override string DisplayTitle => "Part 2: Color Direction Grid (5×5)";

        public void Configure(
            GameObject hintRoot,
            Transform hintContainer,
            GameObject gridRoot,
            RectTransform grid,
            TextMeshProUGUI instruction)
        {
            hintPanelRoot = hintRoot;
            hintListContainer = hintContainer;
            interactiveGridRoot = gridRoot;
            gridContainer = grid;
            instructionText = instruction;
        }

        public override void ResetPuzzle()
        {
            BuildIfNeeded();
            currentRound = 0;
            errorCellIndex = -1;
            errorFlashTimer = 0f;
            RefreshVisuals();
        }

        public override void ApplyLayer(RealityType reality)
        {
            BuildIfNeeded();
            currentReality = reality;
            RefreshVisuals();
        }

        public override string GetDebugExplanation()
        {
            if (miniGameConfig == null || cipherDatabase == null)
                return string.Empty;

            IReadOnlyList<ColorDirectionPair> pairs = miniGameConfig.Puzzle2Pairs;
            var sb = new StringBuilder(160);
            sb.Append("Hint (color → arrow): ");
            for (int i = 0; i < pairs.Count; i++)
            {
                CipherEntry cEntry = cipherDatabase.GetById(pairs[i].ColorId);
                CipherEntry dEntry = cipherDatabase.GetById(pairs[i].DirectionId);
                string cName = cEntry != null ? $"{cEntry.MeaningEn} ({cEntry.ActiveCipherText})" : pairs[i].ColorId;
                string dSym = GetArrowSymbolForDirectionId(pairs[i].DirectionId);
                string dCipher = dEntry != null ? dEntry.ActiveCipherText : pairs[i].DirectionId;
                if (i > 0) sb.Append("  |  ");
                sb.Append($"{i + 1}: {cName} → {dSym} ({dCipher})");
            }

            return sb.ToString();
        }

        private void Update()
        {
            if (errorFlashTimer > 0f)
            {
                errorFlashTimer -= Time.deltaTime;
                if (errorFlashTimer <= 0f)
                {
                    if (errorCellIndex >= 0 && errorCellIndex < gridImages.Length && gridImages[errorCellIndex] != null)
                        gridImages[errorCellIndex].color = arrowButtonColor;
                    errorCellIndex = -1;
                }
            }
        }

        private void BuildIfNeeded()
        {
            if (isBuilt || miniGameConfig == null || cipherDatabase == null)
                return;

            isBuilt = true;

            // Build non-interactive hint rows for Layer [Р]
            if (hintListContainer != null)
            {
                IReadOnlyList<ColorDirectionPair> pairs = miniGameConfig.Puzzle2Pairs;
                for (int i = 0; i < pairs.Count; i++)
                {
                    ColorDirectionPair pair = pairs[i];
                    CipherEntry colorEntry = cipherDatabase.GetById(pair.ColorId);
                    CipherEntry dirEntry = cipherDatabase.GetById(pair.DirectionId);

                    var rowGo = new GameObject($"HintRow_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    rowGo.transform.SetParent(hintListContainer, false);
                    rowGo.GetComponent<RectTransform>().sizeDelta = new Vector2(620f, 74f);
                    rowGo.GetComponent<Image>().color = hintRowColor;

                    string cText = colorEntry != null ? colorEntry.ActiveCipherText : pair.ColorId;
                    string dText = dirEntry != null ? dirEntry.ActiveCipherText : pair.DirectionId;

                    var textGo = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                    textGo.transform.SetParent(rowGo.transform, false);
                    var textRt = textGo.GetComponent<RectTransform>();
                    textRt.anchorMin = Vector2.zero;
                    textRt.anchorMax = Vector2.one;
                    textRt.offsetMin = new Vector2(16f, 4f);
                    textRt.offsetMax = new Vector2(-16f, -4f);

                    var tmp = textGo.GetComponent<TextMeshProUGUI>();
                    if (uiFont != null)
                        tmp.font = uiFont;
                    tmp.text = $"{cText}   →   {dText}";
                    tmp.fontSize = 32f;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.color = Color.white;
                    tmp.raycastTarget = false;
                }
            }

            // Build 5x5 interactive grid for Layer [К]
            if (gridContainer != null)
            {
                for (int i = 0; i < 25; i++)
                {
                    var cellGo = new GameObject($"Cell_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    cellGo.transform.SetParent(gridContainer, false);
                    var img = cellGo.GetComponent<Image>();
                    gridImages[i] = img;

                    string dirId = GetDirectionIdForCell(i);
                    if (!string.IsNullOrEmpty(dirId))
                    {
                        img.color = arrowButtonColor;
                        var btn = cellGo.AddComponent<Button>();
                        btn.targetGraphic = img;
                        string capturedDir = dirId;
                        btn.onClick.AddListener(() => HandleDirectionClick(capturedDir));

                        CreateCellLabel(cellGo.transform, GetArrowSymbolForCell(i), 38f);
                    }
                    else if (i == 12)
                    {
                        img.color = Color.white;
                    }
                    else
                    {
                        img.color = inactiveCellColor;
                        img.raycastTarget = false;
                    }
                }
            }
        }

        private void CreateCellLabel(Transform parent, string text, float fontSize)
        {
            var textGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(parent, false);
            var textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;

            var tmp = textGo.GetComponent<TextMeshProUGUI>();
            if (uiFont != null)
                tmp.font = uiFont;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
        }

        private static string GetDirectionIdForCell(int index)
        {
            switch (index)
            {
                case 7: return "dir_up";
                case 17: return "dir_down";
                case 11: return "dir_left";
                case 13: return "dir_right";
                default: return null;
            }
        }

        private static string GetArrowSymbolForCell(int index)
        {
            switch (index)
            {
                case 7: return "↑";
                case 17: return "↓";
                case 11: return "←";
                case 13: return "→";
                default: return string.Empty;
            }
        }

        private static string GetArrowSymbolForDirectionId(string directionId)
        {
            switch (directionId)
            {
                case "dir_up": return "↑";
                case "dir_down": return "↓";
                case "dir_left": return "←";
                case "dir_right": return "→";
                default: return "?";
            }
        }

        private static int GetCellIndexForDirectionId(string directionId)
        {
            switch (directionId)
            {
                case "dir_up": return 7;
                case "dir_down": return 17;
                case "dir_left": return 11;
                case "dir_right": return 13;
                default: return -1;
            }
        }

        private void RefreshVisuals()
        {
            if (!isBuilt || miniGameConfig == null || cipherDatabase == null)
                return;

            bool isRussian = currentReality == RealityType.A;

            if (hintPanelRoot != null)
                hintPanelRoot.SetActive(isRussian);

            if (interactiveGridRoot != null)
                interactiveGridRoot.SetActive(!isRussian);

            IReadOnlyList<ColorDirectionPair> pairs = miniGameConfig.Puzzle2Pairs;

            if (isRussian)
            {
                if (instructionText != null)
                    instructionText.text = "Layer [RU] — HINT: decode the color → direction cipher pairs, then switch to [CN]";
            }
            else
            {
                int safeRound = Mathf.Clamp(currentRound, 0, Mathf.Max(0, pairs.Count - 1));
                if (pairs.Count > 0 && gridImages[12] != null)
                {
                    CipherEntry colorEntry = cipherDatabase.GetById(pairs[safeRound].ColorId);
                    gridImages[12].color = colorEntry != null ? colorEntry.SwatchColor : Color.white;
                }

                if (instructionText != null)
                    instructionText.text = $"Layer [CN] — INTERACTIVE: press the arrow matching the center color (step {currentRound + 1} / {pairs.Count})";
            }
        }

        private void HandleDirectionClick(string directionId)
        {
            if (currentReality != RealityType.B || miniGameConfig == null)
                return;

            IReadOnlyList<ColorDirectionPair> pairs = miniGameConfig.Puzzle2Pairs;
            if (currentRound < 0 || currentRound >= pairs.Count)
                return;

            if (directionId == pairs[currentRound].DirectionId)
            {
                currentRound++;
                if (currentRound >= pairs.Count)
                    NotifySolved();
                else
                    RefreshVisuals();
            }
            else
            {
                if (errorCellIndex >= 0 && errorCellIndex < gridImages.Length && gridImages[errorCellIndex] != null)
                    gridImages[errorCellIndex].color = arrowButtonColor;

                errorCellIndex = GetCellIndexForDirectionId(directionId);
                if (errorCellIndex >= 0 && gridImages[errorCellIndex] != null)
                    gridImages[errorCellIndex].color = arrowErrorColor;
                errorFlashTimer = 0.25f;

                currentRound = 0;
                RefreshVisuals();
            }
        }
    }
}
