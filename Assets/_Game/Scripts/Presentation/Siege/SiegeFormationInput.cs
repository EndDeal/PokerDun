using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PokerDungeon.Presentation.Siege
{
    // No gameplay rules in this adapter. SiegeScreen owns one drag at a time.
    public sealed class SiegeFormationInput : MonoBehaviour, IBeginDragHandler, IDragHandler,
        IEndDragHandler, IInitializePotentialDragHandler, IPointerDownHandler, IPointerUpHandler
    {
        internal Action<PointerEventData> Press, Release, Begin, Move, End;

        public void OnInitializePotentialDrag(PointerEventData e)
        {
            // InputSystemUIInputModule initializes pressPosition from the last move
            // in the batch. Our press raycast retains the actual point of contact.
            if (e.pointerPressRaycast.module is SiegeFormationRaycaster)
                e.pressPosition=e.pointerPressRaycast.screenPosition;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button!=PointerEventData.InputButton.Left || Press==null) return;
            if (e.pointerPressRaycast.module is SiegeFormationRaycaster)
                e.pressPosition=e.pointerPressRaycast.screenPosition;
            Press(e);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.button==PointerEventData.InputButton.Left) Release?.Invoke(e);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button!=PointerEventData.InputButton.Left) return;
            e.eligibleForClick=false;
            Begin?.Invoke(e);
        }
        public void OnDrag(PointerEventData e) => Move?.Invoke(e);
        public void OnEndDrag(PointerEventData e) => End?.Invoke(e);

    }
}
