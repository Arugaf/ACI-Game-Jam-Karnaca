using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Proto
{
    /// <summary>
    /// Allows dragging and reordering the upper meaning-row rectangles within and across the 3 dictionary columns.
    /// Child CipherTileUI handles its own drag when grabbed inside a slot.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class DictionaryRowDragUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const int MaxRowsPerColumn = 5;

        [SerializeField] private CanvasGroup canvasGroup;

        private DictionaryBoardController boardController;
        private RectTransform rectTransform;
        private Transform sourceColumn;
        private int sourceIndex;
        private GameObject placeholder;
        private LayoutElement placeholderLayout;
        private DictionaryRowDragUI swapTargetRow;
        private Vector2 pointerOffset;
        private Vector2 draggedSize;

        private void Awake()
        {
            rectTransform = GetComponent<RectTransform>();
            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>();
        }

        public void Configure(DictionaryBoardController board, CanvasGroup group)
        {
            boardController = board;
            canvasGroup = group;
            if (rectTransform == null)
                rectTransform = GetComponent<RectTransform>();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (boardController == null || rectTransform == null)
                return;

            sourceColumn = transform.parent;
            if (sourceColumn == null)
                return;

            sourceIndex = transform.GetSiblingIndex();
            draggedSize = rectTransform.rect.size;
            if (draggedSize.x <= 1f || draggedSize.y <= 1f)
                draggedSize = new Vector2(512f, 82f);

            placeholder = new GameObject("RowPlaceholder", typeof(RectTransform), typeof(LayoutElement));
            placeholder.transform.SetParent(sourceColumn, false);
            placeholder.transform.SetSiblingIndex(sourceIndex);

            placeholderLayout = placeholder.GetComponent<LayoutElement>();
            placeholderLayout.preferredWidth = draggedSize.x;
            placeholderLayout.preferredHeight = draggedSize.y;
            placeholderLayout.minHeight = draggedSize.y;

            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = false;
                canvasGroup.alpha = 0.85f;
            }

            Vector3 worldPos = rectTransform.position;
            if (boardController.DragLayer != null)
                transform.SetParent(boardController.DragLayer, false);

            rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rectTransform.sizeDelta = draggedSize;
            rectTransform.localScale = Vector3.one;
            rectTransform.position = worldPos;

            pointerOffset = (Vector2)worldPos - eventData.position;
            swapTargetRow = null;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (rectTransform == null || boardController == null)
                return;

            rectTransform.position = eventData.position + pointerOffset;

            Transform targetCol = FindNearestColumn(eventData.position);
            if (targetCol == null)
                return;

            bool sameColumn = targetCol == sourceColumn;
            int realRowCount = CountRowsExcludingPlaceholder(targetCol);

            if (sameColumn || realRowCount < MaxRowsPerColumn)
            {
                swapTargetRow = null;
                if (placeholder != null)
                {
                    if (placeholder.transform.parent != targetCol)
                        placeholder.transform.SetParent(targetCol, false);

                    int insertIdx = FindInsertIndex(targetCol, eventData.position.y, placeholder.transform);
                    placeholder.transform.SetSiblingIndex(insertIdx);
                }
            }
            else
            {
                if (placeholder != null && placeholder.transform.parent != sourceColumn)
                {
                    placeholder.transform.SetParent(sourceColumn, false);
                    placeholder.transform.SetSiblingIndex(sourceIndex);
                }

                swapTargetRow = FindClosestRowInColumn(targetCol, eventData.position.y);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (swapTargetRow != null && placeholder != null && sourceColumn != null)
            {
                Transform targetCol = swapTargetRow.transform.parent;
                int targetIdx = swapTargetRow.transform.GetSiblingIndex();

                swapTargetRow.transform.SetParent(sourceColumn, false);
                swapTargetRow.transform.SetSiblingIndex(sourceIndex);
                ResetRowRect(swapTargetRow.rectTransform);

                transform.SetParent(targetCol, false);
                transform.SetSiblingIndex(targetIdx);
            }
            else if (placeholder != null && placeholder.transform.parent != null)
            {
                Transform targetCol = placeholder.transform.parent;
                int targetIdx = placeholder.transform.GetSiblingIndex();
                transform.SetParent(targetCol, false);
                transform.SetSiblingIndex(targetIdx);
            }
            else if (sourceColumn != null)
            {
                transform.SetParent(sourceColumn, false);
                transform.SetSiblingIndex(sourceIndex);
            }

            if (placeholder != null)
            {
                Destroy(placeholder);
                placeholder = null;
                placeholderLayout = null;
            }

            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = true;
                canvasGroup.alpha = 1f;
            }

            ResetRowRect(rectTransform);
            swapTargetRow = null;
            sourceColumn = null;
        }

        private static void ResetRowRect(RectTransform rt)
        {
            if (rt == null)
                return;

            rt.localScale = Vector3.one;
            rt.sizeDelta = new Vector2(0f, 82f);
        }

        private Transform FindNearestColumn(Vector2 screenPos)
        {
            Transform[] cols = boardController.GetColumns();
            Transform best = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < cols.Length; i++)
            {
                Transform col = cols[i];
                if (col == null)
                    continue;

                float dist = Mathf.Abs(screenPos.x - col.position.x);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = col;
                }
            }

            return best;
        }

        private static int CountRowsExcludingPlaceholder(Transform column)
        {
            int count = 0;
            for (int i = 0; i < column.childCount; i++)
            {
                if (column.GetChild(i).GetComponent<DictionaryRowDragUI>() != null)
                    count++;
            }

            return count;
        }

        private static int FindInsertIndex(Transform column, float pointerY, Transform ignoreChild)
        {
            int idx = 0;
            for (int i = 0; i < column.childCount; i++)
            {
                Transform child = column.GetChild(i);
                if (child == ignoreChild)
                    continue;

                if (pointerY < child.position.y)
                    idx++;
            }

            return idx;
        }

        private static DictionaryRowDragUI FindClosestRowInColumn(Transform column, float pointerY)
        {
            DictionaryRowDragUI best = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < column.childCount; i++)
            {
                var row = column.GetChild(i).GetComponent<DictionaryRowDragUI>();
                if (row == null)
                    continue;

                float dist = Mathf.Abs(pointerY - row.transform.position.y);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = row;
                }
            }

            return best;
        }
    }
}
