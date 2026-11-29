using UnityEngine;
using UnityEngine.EventSystems;

namespace Proto
{
    public class FlaskClickTarget : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private MiniGame4Flasks owner;
        [SerializeField] private int flaskIndex;

        public void Configure(MiniGame4Flasks flaskController, int index)
        {
            owner = flaskController;
            flaskIndex = index;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (owner == null)
                return;

            if (eventData.button == PointerEventData.InputButton.Left)
                owner.PourIntoFlask(flaskIndex);
            else if (eventData.button == PointerEventData.InputButton.Right)
                owner.DrainFromFlask(flaskIndex);
        }
    }
}
