using UnityEngine;
using UnityEngine.EventSystems;

namespace Proto
{
    /// <summary>
    /// Drop zone for the bottom tray so dragged tiles can be returned to the pool.
    /// </summary>
    public class CipherTrayDropZone : MonoBehaviour, IDropHandler
    {
        [SerializeField] private DictionaryBoardController boardController;

        public void Configure(DictionaryBoardController board)
        {
            boardController = board;
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (boardController == null || eventData.pointerDrag == null)
                return;

            CipherTileUI tile = eventData.pointerDrag.GetComponent<CipherTileUI>();
            if (tile == null)
                return;

            tile.WasDroppedOnSlot = true;
            boardController.ReturnTileToTray(tile);
        }
    }
}
