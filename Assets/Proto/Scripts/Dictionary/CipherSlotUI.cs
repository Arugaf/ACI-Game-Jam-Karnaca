using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Proto
{
    /// <summary>
    /// Free drop slot on the robot dictionary board. Accepts any cipher tile without auto-validation.
    /// </summary>
    public class CipherSlotUI : MonoBehaviour, IDropHandler
    {
        [SerializeField] private Image backgroundImage;
        [SerializeField] private TextMeshProUGUI placeholderText;
        [SerializeField] private RectTransform tileContainer;
        [SerializeField] private string expectedEntryId;

        private DictionaryBoardController boardController;

        public CipherTileUI HeldTile { get; private set; }
        public string ExpectedEntryId => expectedEntryId;

        public void Configure(
            DictionaryBoardController board,
            Image bg,
            TextMeshProUGUI placeholder,
            RectTransform container,
            string expectedId = null)
        {
            boardController = board;
            backgroundImage = bg;
            placeholderText = placeholder;
            tileContainer = container;
            expectedEntryId = expectedId;
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (eventData.pointerDrag == null)
                return;

            CipherTileUI incoming = eventData.pointerDrag.GetComponent<CipherTileUI>();
            if (incoming == null)
                return;

            if (HeldTile != null && HeldTile != incoming)
            {
                CipherTileUI existing = HeldTile;
                ClearTileReference();

                if (incoming.PreviousSlot != null && incoming.PreviousSlot != this)
                    incoming.PreviousSlot.AssignTile(existing);
                else if (boardController != null)
                    boardController.ReturnTileToTray(existing);
            }

            AssignTile(incoming);
        }

        public void AssignTile(CipherTileUI tile)
        {
            if (tile == null)
                return;

            HeldTile = tile;
            tile.CurrentSlot = this;
            tile.WasDroppedOnSlot = true;

            Transform targetParent = tileContainer != null ? tileContainer : transform;
            tile.transform.SetParent(targetParent, false);

            var tileRect = tile.GetComponent<RectTransform>();
            if (tileRect != null)
            {
                tileRect.anchorMin = Vector2.zero;
                tileRect.anchorMax = Vector2.one;
                tileRect.pivot = new Vector2(0.5f, 0.5f);
                tileRect.offsetMin = new Vector2(2f, 2f);
                tileRect.offsetMax = new Vector2(-2f, -2f);
                tileRect.localScale = Vector3.one;
            }

            if (placeholderText != null)
                placeholderText.gameObject.SetActive(false);

            boardController?.NotifyBoardChanged();
        }

        public void ClearTileReference()
        {
            HeldTile = null;
            if (placeholderText != null)
                placeholderText.gameObject.SetActive(true);

            boardController?.NotifyBoardChanged();
        }
    }
}
