using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
using ExtendedPointerEventData = UnityEngine.InputSystem.UI.ExtendedPointerEventData;

namespace PokerDungeon.Presentation.Siege
{
    // A finger can cross a second ally or reach empty ground before the first UI update.
    // Resolve only the initial unit hit at touch-down. Keep the live position for drops.
    public sealed class SiegeFormationRaycaster : GraphicRaycaster
    {
        internal SiegeScreen Screen;

        public override void Raycast(PointerEventData data,List<RaycastResult> hits)
        {
            if (data is ExtendedPointerEventData { device: Touchscreen device, touchId: > 0 } pointer &&
                Screen && Screen.CanStartPlacement)
            {
                var touches=device.touches;
                for (int i=0;i<touches.Count;i++)
                {
                    var touch=touches[i];
                    if (touch.touchId.ReadValue()!=pointer.touchId) continue;
                    if (!touch.press.wasPressedThisFrame || touch.phase.ReadValue()!=TouchPhase.Moved) break;
                    var current=data.position;
                    var start=touch.startPosition.ReadValue();
                    if (current==start) break;
                    int offset=hits.Count;
                    data.position=start;
                    try { base.Raycast(data,hits); }
                    finally { data.position=current; }
                    if (hits.Count>offset && hits[offset].gameObject.TryGetComponent<SiegeFormationInput>(out _))
                        return;
                    // The finger started outside an ally. Leave other controls to uGUI.
                    hits.RemoveRange(offset,hits.Count-offset);
                    break;
                }
            }
            base.Raycast(data,hits);
        }
    }
}
