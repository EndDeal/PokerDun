using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // Pointer gestures are isolated from the simulation and from keyboard submit.
    public sealed class SiegeButton : Button, IPointerMoveHandler
    {
        internal RectTransform ActionArea;
        internal bool InspectOnHold;
        internal System.Action<bool> Hover;
        internal float EarliestPress;
        private int? _id, _released;
        private float _start;
        private bool _cancelled, _reading;

        // Offer cards share their hover and input guard with the price button.
        // Coordinates come from the current canvas, including safe area and hover scale.
        internal bool InAction(Vector2 point, Camera camera = null) =>
            !ActionArea || RectTransformUtility.RectangleContainsScreenPoint(ActionArea, point, camera);

        public override void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || _id.HasValue) return;
            _released = null;
            _id = e.pointerId;
            _start = Time.unscaledTime;
            _cancelled = _start < EarliestPress;
            _reading = !InAction(e.position, e.pressEventCamera);
            if (_reading) return;
            base.OnPointerDown(e);
        }

        public void OnPointerMove(PointerEventData e)
        {
            if (ActionArea && _id == e.pointerId && !_reading && !InAction(e.position, e.pressEventCamera))
                CancelPress();
        }

        public override void OnPointerEnter(PointerEventData e)
        {
            base.OnPointerEnter(e);
            Hover?.Invoke(true);
        }

        public override void OnPointerExit(PointerEventData e)
        {
            if (_id == e.pointerId) CancelPress();
            base.OnPointerExit(e);
            Hover?.Invoke(false);
        }

        public override void OnPointerUp(PointerEventData e)
        {
            if (_id != e.pointerId)
            {
                e.eligibleForClick=false;
                return;
            }
            if (_reading)
            {
                // Leave only the description's click handler eligible. Never arm the purchase.
                if (_cancelled || InAction(e.position, e.pressEventCamera)) e.eligibleForClick=false;
                _id=null;
                return;
            }
            base.OnPointerUp(e);
            if (_cancelled || !InAction(e.position, e.pressEventCamera) ||
                (InspectOnHold && Time.unscaledTime-_start >= .36f))
                e.eligibleForClick=false;
            if (e.eligibleForClick) _released=e.pointerId;
            _id=null;
        }

        public override void OnPointerClick(PointerEventData e)
        {
            if (_released!=e.pointerId) return;
            _released=null;
            if (e.eligibleForClick && InAction(e.position, e.pressEventCamera)) base.OnPointerClick(e);
        }

        // A suspended app can lose Up, or receive the old Click after a different finger has pressed.
        internal bool CancelPress()
        {
            if (!_id.HasValue && !_released.HasValue) return false;
            _id=_released=null;
            _cancelled=true;
            InstantClearState();
            return true;
        }

        protected override void OnDisable()
        {
            _id=_released=null;
            base.OnDisable();
        }
    }
}
