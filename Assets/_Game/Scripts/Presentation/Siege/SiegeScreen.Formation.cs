using PokerDungeon.Application.Siege;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private const int NoPointer=int.MinValue;
        private RectTransform _formationFloor, _resetArmy, _swapHint;
        private Image _dragFigure, _dropShadow;
        private CanvasGroup _heldActor;
        private int _dragPointer=NoPointer, _picked=-1;
        private bool DraggingArmy => _dragPointer!=NoPointer;
        private bool CanPlace => _run?.Phase=="prepare" && !_guide && !_settings && !_paused && !_codexOpen;

        // Feet and pointer use the same continuous projection. Neither axis is rounded.
        private float PreparationHeight => _desktop ? 2.26f : 2.05f;
        // Give a crowded line more of the available width, keeping the map invertible
        // and stable while the player moves units. Never feed display spacing into combat.
        private float _backWidth=94, _frontStart=116;

        private void FitArmy()
        {
            int back=0, count=0;
            foreach (var unit in _run.Units)
            {
                if (!unit.Ally || unit.Hp<=0) continue;
                if (_data[unit.Key].Back) back++;
                count++;
            }
            float density=Mathf.InverseLerp(12,34,count);
            float gap=Mathf.Lerp(22,9,density);
            float share=Mathf.Clamp((back+1f)/(count+2f),.15f,.85f);
            _backWidth=Mathf.Lerp(94,(196-gap)*share,density);
            _frontStart=_backWidth+gap;
        }

        private float ProjectDepth(float x) => x<=138 ? (x-44)*_backWidth/94 :
            x<=160 ? _backWidth+(x-138)*(_frontStart-_backWidth)/22 :
            _frontStart+(x-160)*(196-_frontStart)/80;

        private float UnprojectDepth(float d) => d<=_backWidth ? 44+d*94/_backWidth :
            d<=_frontStart ? 138+(d-_backWidth)*22/(_frontStart-_backWidth) :
            160+(d-_frontStart)*80/(196-_frontStart);

        private Vector2 PreparationPoint(float x,float y)
        {
            float depth=ProjectDepth(x);
            return new Vector2(246+depth*3.08f+(y-10)*.35f,360+(y-10)*PreparationHeight-depth*.19f);
        }

        private Vector2 FieldPoint(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root,screen,null,out var local);
            return new Vector2(local.x+800,450-local.y);
        }

        private bool DropPoint(Vector2 p,out Vector2 world)
        {
            float dx=p.x-246, dy=p.y-360, det=3.08f*PreparationHeight+.35f*.19f;
            world=new Vector2(UnprojectDepth((dx*PreparationHeight-dy*.35f)/det),10+(dy*3.08f+dx*.19f)/det);
            if (world.x<43.999f || world.x>240.001f || world.y<9.999f || world.y>126.001f) return false;
            world=new Vector2(Mathf.Clamp(world.x,44,240),Mathf.Clamp(world.y,10,126));
            return true;
        }

        private void HookFormation(RectTransform target,int unitId)
        {
            var input=target.gameObject.AddComponent<SiegeFormationInput>();
            input.Begin=e=>StartPlacement(e,unitId);
            input.Move=PreviewPlacement;
            input.End=DropPlacement;
        }

        private void FormationControls(RectTransform tray)
        {
            _resetArmy=ButtonAt(tray,"자동 배치",_desktop ? 1495 : 1488,_desktop ? 777 : 664,
                _desktop ? 119 : 130,_desktop ? 66 : 89,RestoreFormation,true,White,_desktop ? 20 : 23);
            _resetArmy.gameObject.SetActive(_run.HasPlacements);
        }

        private void PlaceMark(Actor a)
        {
            float size=a.Root.sizeDelta.x;
            var mark=Pic(a.Root,null,size*.5f-25,size+5,11,11,"#25142D");
            mark.name="Placed"+a.Unit.Id;
            mark.localRotation=Quaternion.Euler(0,0,45);
            Pic(mark,null,5.5f,5.5f,7,7,Gold);
        }

        private void ZoneEdge(Vector2 a,Vector2 b)
        {
            var middle=(a+b)*.5f;
            var edge=Pic(_formationFloor,null,middle.x,middle.y,(a-b).magnitude,2,"#F2CB83AA");
            edge.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(a.y-b.y,b.x-a.x)*Mathf.Rad2Deg);
        }

        private void ShowDropZone(Actor actor)
        {
            if (!_dragFigure)
            {
                var a=PreparationPoint(44,10);
                var b=PreparationPoint(240,10);
                var c=PreparationPoint(240,126);
                var d=PreparationPoint(44,126);
                ZoneEdge(a,b);
                ZoneEdge(b,c);
                ZoneEdge(c,d);
                ZoneEdge(d,a);
                _dropShadow=Pic(_formationFloor,null,0,0,56,16).GetComponent<Image>();
                _dropShadow.sprite=Footprint();
                _dragFigure=Pic(_formationFloor,null,0,0,1,1).GetComponent<Image>();
                _dragFigure.name="HeldUnit";
                _swapHint=Pic(_formationFloor,null,0,0,119,37,"#1A122DEC");
                _swapHint.name="SwapHint";
                Label(_swapHint,"자리 교환",59,18,108,33,21,Gold);
            }
            _dragFigure.sprite=actor.Figure.sprite;
            _dragFigure.rectTransform.sizeDelta=actor.Root.sizeDelta;
            if (!actor.Root.TryGetComponent(out _heldActor)) _heldActor=actor.Root.gameObject.AddComponent<CanvasGroup>();
            _heldActor.alpha=.24f;
            _formationFloor.gameObject.SetActive(true);
        }

        private void CloseFormation()
        {
            if (_heldActor) _heldActor.alpha=1;
            _heldActor=null;
            _picked=-1;
            _dragPointer=NoPointer;
            if (_formationFloor) _formationFloor.gameObject.SetActive(false);
        }

        private void StartPlacement(PointerEventData e,int id)
        {
            if (!CanPlace || DraggingArmy || ShowingHand || !_actorById.TryGetValue(id,out var actor)) return;
            // A tall neighbour can cover a shorter ally. Prefer the nearest lower body in a crowd.
            var point=FieldPoint(e.pressPosition)+Vector2.up*20;
            float best=26*26;
            foreach (var candidate in _actors)
            {
                if (!candidate.Unit.Ally || candidate.Unit.Hp<=0) continue;
                float distance=(candidate.Point-point).sqrMagnitude;
                if (distance>=best) continue;
                best=distance;
                actor=candidate;
            }
            if (actor.Unit.Hp<=0 || !actor.Unit.Ally) return;
            EndSummon();
            HideTip();
            _dragPointer=e.pointerId;
            _picked=actor.Unit.Id;
            ShowDropZone(actor);
            PreviewPlacement(e);
        }

        private void PreviewPlacement(PointerEventData e)
        {
            if (e.pointerId!=_dragPointer || !CanPlace) return;
            var p=FieldPoint(e.position);
            var foot=new Vector2(p.x-800,450-p.y);
            bool valid=DropPoint(p,out var world);
            var target=valid ? _run.SwapTarget(_picked,world.x,world.y) : null;
            _swapHint.gameObject.SetActive(target!=null);
            if (target!=null)
            {
                var point=PreparationPoint(target.X,target.Y);
                foot=new Vector2(point.x-800,450-point.y);
                _swapHint.anchoredPosition=foot+Vector2.up*(_dragFigure.rectTransform.sizeDelta.y+21);
            }
            _dropShadow.rectTransform.anchoredPosition=foot;
            _dropShadow.color=valid ? Ink(target==null ? "#FFDC89C4" : "#6AF4C9") : Ink("#F65045");
            _dragFigure.rectTransform.anchoredPosition=foot+Vector2.up*(_dragFigure.rectTransform.sizeDelta.y*.5f);
            _dragFigure.color=valid ? Color.white : Ink("#FF968BCC");
        }

        private void DropPlacement(PointerEventData e)
        {
            if (e.pointerId!=_dragPointer) return;
            int id=_picked;
            CloseFormation();
            if (!CanPlace || !DropPoint(FieldPoint(e.position),out var world)) return;
            if (!_run.PlaceUnit(id,world.x,world.y)) return;
            SyncUnits();
            _resetArmy.gameObject.SetActive(true);
        }

        private void RestoreFormation()
        {
            if (!CanPlace || DraggingArmy || !_run.ResetFormation()) return;
            SyncUnits();
            _resetArmy.gameObject.SetActive(false);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && DraggingArmy) CloseFormation();
        }
    }
}
