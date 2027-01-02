using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Shape = PokerDungeon.Presentation.Siege.SiegePlacementMark.Shape;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private RectTransform _placementOrigin, _placementHint;
        private SiegePlacementMark _placementSign, _placementPlate;
        private Image _hintFigure;
        private TextMeshProUGUI _placementWord;

        private void ShowPlacementOrigin(Actor held)
        {
            // Clear() destroys the previous floor's children at the end of the frame.
            if (!_placementHint || _hintFigure!=_dragFigure)
            {
                _hintFigure=_dragFigure;
                _placementOrigin=Node(_formationFloor,"PlacementOrigin",0,0,64,32);
                _placementOrigin.SetSiblingIndex(_dropShadow.transform.GetSiblingIndex());
                _placementOrigin.gameObject.AddComponent<SiegePlacementMark>()
                    .Set(Shape.Origin,new Color32(103,247,254,255));
                _placementHint=Node(_formationFloor,"PlacementHint",0,0,224,60);
                _placementPlate=_placementHint.gameObject.AddComponent<SiegePlacementMark>();
                _placementSign=Node(_placementHint,"LandingSign",30,30,36,36)
                    .gameObject.AddComponent<SiegePlacementMark>();
                _placementWord=Label(_placementHint,"",134,29,164,42,28);
                _placementWord.name="LandingState";
                _placementHint.gameObject.SetActive(false);
            }
            if (!_placementOrigin.gameObject.activeSelf) _placementOrigin.gameObject.SetActive(true);
            _placementOrigin.anchoredPosition=CanvasPoint(held.Point);
        }

        private void ShowPlacementHint(Vector2 p, Actor held, bool valid, bool exposed)
        {
            // The gold brackets already show a legal, safe landing. Only warnings
            // need a separate plate, which otherwise floats over unrelated units.
            if (valid && !exposed)
            {
                if (_placementHint.gameObject.activeSelf) _placementHint.gameObject.SetActive(false);
                return;
            }
            string word=valid ? "피격 위험" : "배치 불가";
            if (_placementWord.text!=word)
            {
                Color32 tone=valid ? new Color32(255,195,117,255) : new Color32(255,139,161,255);
                _placementSign.Set(valid ? Shape.Warning : Shape.Blocked,tone);
                _placementPlate.Set(Shape.Plate,tone);
                _placementWord.text=word;
                _placementWord.color=tone;
            }
            if (!_placementHint.gameObject.activeSelf) _placementHint.gameObject.SetActive(true);

            var body=_dragFigure.rectTransform;
            float size=body.sizeDelta.y*Mathf.Abs(body.localScale.y);
            Vector2? landing=null;
            if (_tacticGhost && _tacticGhost.isActiveAndEnabled)
            {
                var point=_tacticGhost.rectTransform.anchoredPosition;
                landing=new Vector2(800+point.x,450-point.y);
            }
            var ward=valid && _heldTactic.Key=="d7" && _tacticGround && _tacticGround.isActiveAndEnabled
                ? WardHintExtent(_heldTactic.X,_heldTactic.Radius) : Vector2.zero;
            _placementHint.anchoredPosition=CanvasPoint(PlacementHintPoint(
                p,held.Point,size,landing,OpeningPattern!=0 || Practice,_desktop,ward));
        }

        // The giant's circle is projected through two ranks with different scales.
        // Bound its edges without walking the 48 segments of the rendered rim.
        private Vector2 WardHintExtent(float x,float radius)
        {
            float depth=ProjectDepth(x);
            float front=ProjectDepth(x+radius)-depth, rear=depth-ProjectDepth(x-radius);
            return new Vector2(Mathf.Max(front,rear)*FieldStep+radius*FieldSkew,
                radius*PreparationHeight+front*FieldSlope);
        }

        // Coordinates are in the 1600 x 900 field, measured down from its top edge.
        private static Vector2 PlacementHintPoint(Vector2 p,Vector2 origin,float size,Vector2? landing,
            bool warning,bool desktop,Vector2 ward)
        {
            const float left=320,right=1312;
            float top=warning ? 234 : 164, bottom=desktop ? 668 : 596;
            float lift=Mathf.Max(desktop ? 120 : 148,size+42);
            float offset=Mathf.Max(desktop ? 186 : 208,124+size*.5f);
            lift=Mathf.Max(lift,ward.y+48);
            offset=Mathf.Max(offset,ward.x+130);
            bool ClearAt(float x,float y)
            {
                if (Mathf.Abs(x-origin.x)<150 && Mathf.Abs(y-origin.y)<76) return false;
                if (!landing.HasValue) return true;
                var foot=landing.Value;
                return Mathf.Abs(x-foot.x)>=124+size*.5f || y<=foot.y-size-42 || y>=foot.y+52;
            }

            float above=Mathf.Min(p.y-lift,bottom);
            float center=Mathf.Clamp(p.x,left,right);
            if (above>=top && ClearAt(center,above)) return new Vector2(center,above);

            // Leave the forward attack path open. Never clamp a side plate back onto the finger.
            float side=Mathf.Clamp(p.y-84,top,bottom);
            float rear=Mathf.Min(p.x-offset,right), front=Mathf.Max(p.x+offset,left);
            if (rear>=left && ClearAt(rear,side)) return new Vector2(rear,side);
            if (front<=right && ClearAt(front,side)) return new Vector2(front,side);

            // A pin and a landing can block both sides. Try another row before moving away.
            float alternate=side+156<=bottom ? side+156 : side-156;
            if (rear>=left && ClearAt(rear,alternate)) return new Vector2(rear,alternate);
            if (front<=right && ClearAt(front,alternate)) return new Vector2(front,alternate);
            float far=p.x<(left+right)*.5f ? right : left;
            if (ClearAt(far,side)) return new Vector2(far,side);
            return new Vector2(far,ClearAt(far,top) ? top : bottom);
        }

        private void HidePlacementHint()
        {
            if (_placementOrigin) _placementOrigin.gameObject.SetActive(false);
            if (_placementHint) _placementHint.gameObject.SetActive(false);
        }
    }
}
