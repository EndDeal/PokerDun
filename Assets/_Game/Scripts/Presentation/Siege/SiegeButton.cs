using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // Pointer gestures are isolated from the simulation and from keyboard submit.
    public sealed class SiegeButton : Button
    {
        internal bool InspectOnHold;
        internal float EarliestPress;
        private int? _id;
        private float _start;
        private bool _cancelled;

        public override void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || _id.HasValue) return;
            _id = e.pointerId;
            _start = Time.unscaledTime;
            _cancelled = _start < EarliestPress;
            base.OnPointerDown(e);
        }

        public override void OnPointerExit(PointerEventData e)
        {
            if (_id == e.pointerId) _cancelled = true;
            base.OnPointerExit(e);
        }

        public override void OnPointerUp(PointerEventData e)
        {
            if (_id != e.pointerId) return;
            base.OnPointerUp(e);
            if (_cancelled || (InspectOnHold && Time.unscaledTime-_start >= .36f))
                e.eligibleForClick=false;
            _id=null;
        }

        public override void OnPointerClick(PointerEventData e)
        {
            if (!_cancelled && !_id.HasValue && e.eligibleForClick)
                base.OnPointerClick(e);
        }

        protected override void OnDisable()
        {
            _id=null;
            base.OnDisable();
        }
    }
}
