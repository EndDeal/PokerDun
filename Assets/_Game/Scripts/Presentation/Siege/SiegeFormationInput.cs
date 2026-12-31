using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PokerDungeon.Presentation.Siege
{
    // No gameplay rules in this adapter. SiegeScreen owns one drag at a time.
    public sealed class SiegeFormationInput : MonoBehaviour, IBeginDragHandler, IDragHandler,
        IEndDragHandler
    {
        internal Action<PointerEventData> Begin, Move, End;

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
