using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PokerDungeon.Presentation.Siege
{
    public sealed class SiegePointer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, IPointerDownHandler, IPointerMoveHandler
    {
        internal Func<Vector2,bool,bool> Enter;
        private bool _deferred;
        internal Action<GameObject> Exit;
        internal Action<Vector2> Tap;
        public void OnPointerDown(PointerEventData eventData)
        {
            _deferred=false;
            Enter?.Invoke(eventData.position,true);
        }
        public void OnPointerClick(PointerEventData eventData) => Tap?.Invoke(eventData.position);
        public void OnPointerEnter(PointerEventData data) => _deferred=Enter?.Invoke(data.position,false)==false;
        public void OnPointerMove(PointerEventData data)
        {
            if (_deferred) _deferred=Enter?.Invoke(data.position,false)==false;
        }
        public void OnPointerExit(PointerEventData eventData)
        {
            _deferred=false;
            Exit?.Invoke(eventData.pointerCurrentRaycast.gameObject);
        }
    }
}
