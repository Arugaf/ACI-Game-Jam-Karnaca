using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Proto
{
    /// <summary>
    /// Draggable cipher tile representing either a Russian word or a Chinese glyph on the robot dictionary board.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class CipherTileUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image frameImage;
        [SerializeField] private TextMeshProUGUI labelText;
        [SerializeField] private Image colorSwatchImage;

        private DictionaryBoardController boardController;
        private RectTransform rectTransform;

        public string EntryId { get; private set; }
        public bool IsChinese { get; private set; }
        public CipherSlotUI CurrentSlot { get; set; }
        public CipherSlotUI PreviousSlot { get; private set; }
        public bool WasDroppedOnSlot { get; set; }

        private void Awake()
        {
            rectTransform = GetComponent<RectTransform>();
            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>();
        }

        public void Initialize(
            DictionaryBoardController board,
            string entryId,
            bool isChinese,
            string displayText,
            Color bgColor,
            TMP_FontAsset font,
            bool showSwatch = false,
            Color swatchColor = default)
        {
            boardController = board;
            EntryId = entryId;
            IsChinese = isChinese;

            if (rectTransform == null)
                rectTransform = GetComponent<RectTransform>();
            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>();

            if (backgroundImage != null)
                backgroundImage.color = bgColor;

            if (colorSwatchImage != null)
            {
                colorSwatchImage.gameObject.SetActive(showSwatch);
                if (showSwatch)
                    colorSwatchImage.color = swatchColor;
            }

            if (labelText != null)
            {
                if (font != null)
                    labelText.font = font;
                labelText.enableAutoSizing = false;
                labelText.text = displayText;
                labelText.fontSize = isChinese ? 28f : 17f;
                labelText.color = Color.white;
            }
        }

        public void ConfigureReferences(CanvasGroup group, Image bg, TextMeshProUGUI label, Image swatch = null, Image frame = null)
        {
            canvasGroup = group;
            backgroundImage = bg;
            labelText = label;
            colorSwatchImage = swatch;
            frameImage = frame;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (boardController == null)
                return;

            WasDroppedOnSlot = false;
            PreviousSlot = CurrentSlot;

            if (CurrentSlot != null)
            {
                CurrentSlot.ClearTileReference();
                CurrentSlot = null;
            }

            if (canvasGroup != null)
                canvasGroup.blocksRaycasts = false;

            if (boardController.DragLayer != null)
                transform.SetParent(boardController.DragLayer, false);

            if (rectTransform != null)
            {
                rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                rectTransform.pivot = new Vector2(0.5f, 0.5f);
                rectTransform.sizeDelta = new Vector2(136f, 46f);
                rectTransform.position = eventData.position;
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (rectTransform != null)
                rectTransform.position = eventData.position;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (canvasGroup != null)
                canvasGroup.blocksRaycasts = true;

            if (!WasDroppedOnSlot && boardController != null)
                boardController.ReturnTileToTray(this);

            PreviousSlot = null;
        }
    }
}
