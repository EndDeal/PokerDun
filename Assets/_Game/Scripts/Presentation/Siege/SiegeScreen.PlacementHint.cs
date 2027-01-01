using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Shape = PokerDungeon.Presentation.Siege.SiegePlacementMark.Shape;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private RectTransform _placementOrigin, _placementHint;
        private SiegePlacementMark _placementSign;
        private Image _placementEdge;
        private TextMeshProUGUI _placementWord;

        private void ShowPlacementHint(Vector2 p, Actor held, bool valid, bool exposed)
        {
            if (!_placementHint)
            {
                _placementOrigin=Node(_formationFloor,"PlacementOrigin",0,0,48,32);
                _placementOrigin.gameObject.AddComponent<SiegePlacementMark>()
                    .Set(Shape.Origin,new Color32(103,247,254,255));
                _placementHint=Pic(_formationFloor,null,0,0,216,56,"#120C20");
                _placementHint.name="PlacementHint";
                _placementEdge=Pic(_placementHint,null,108,28,210,50).GetComponent<Image>();
                Pic(_placementHint,null,108,28,206,46,"#21162F");
                _placementSign=Node(_placementHint,"LandingSign",29,28,30,30)
                    .gameObject.AddComponent<SiegePlacementMark>();
                _placementWord=Label(_placementHint,"",129,28,158,42,25);
                _placementWord.name="LandingState";
            }
            if (!_placementHint.gameObject.activeSelf)
            {
                _placementOrigin.gameObject.SetActive(true);
                _placementHint.gameObject.SetActive(true);
            }
            _placementOrigin.anchoredPosition=CanvasPoint(held.Point);
            _placementOrigin.localScale=held.Point.y<238 ? new Vector3(1,-1,1) : Vector3.one;
            string word=!valid ? "배치 불가" : exposed ? "피격 위험" :
                _run.VolleyActive ? "첫 사격 회피" : _run.VeteranPattern==30 ? "기습 회피" :
                _run.VeteranPattern==40 ? "낙뢰 회피" : OpeningPattern!=0 ? "검기 회피" : "배치 가능";
            if (_placementWord.text!=word)
            {
                Color32 tone=!valid ? new Color32(255,139,161,255) :
                    exposed ? new Color32(255,195,117,255) : new Color32(151,255,216,255);
                _placementSign.Set(!valid ? Shape.Blocked : exposed ? Shape.Warning : Shape.Check,tone);
                _placementWord.text=word;
                _placementWord.color=_placementEdge.color=tone;
            }

            // Keep the top warning (y 144..196), side rails and lower actions clear.
            // When there is no headroom, use the side further from the original foot.
            float lift=Mathf.Max(122,held.Root.sizeDelta.y+36);
            float x=p.x, y=p.y-lift;
            float top=OpeningPattern!=0 || Practice ? 230 : 150;
            if (y<top || (Mathf.Abs(x-held.Point.x)<139 && Mathf.Abs(y-held.Point.y)<70))
            {
                x+=p.x<425 || (p.x<1110 && p.x>=held.Point.x) ? 197 : -197;
                // Keep the side label above adjacent feet and their health bars.
                y=p.y-72;
            }
            float bottom=_desktop ? 668 : 596;
            x=Mathf.Clamp(x,245,1392);
            y=Mathf.Clamp(y,top,bottom);
            // Clamping at the top left can put a side label back on the held unit.
            // Leave its corners and arrow clear without scanning the formation.
            if (Mathf.Abs(x-held.Point.x)<139 && Mathf.Abs(y-held.Point.y)<70)
                y=held.Point.y+(held.Point.y+76<=bottom ? 76 : -76);
            _placementHint.anchoredPosition=CanvasPoint(new Vector2(x,y));
        }

        private void HidePlacementHint()
        {
            if (_placementOrigin) _placementOrigin.gameObject.SetActive(false);
            if (_placementHint) _placementHint.gameObject.SetActive(false);
        }
    }
}
