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
        private const float FormationGrabLift=20;
        private RectTransform _formationFloor, _resetArmy;
        private Image _dragFigure, _dropShadow;
        private SiegeHudInlay _landingMark;
        private CanvasGroup _heldActor;
        private readonly SiegeTactic _heldTactic=new();
        private int _tacticPointer=NoPointer;
        private bool PreviewingTactic => _tacticPointer!=NoPointer || _riskTarget!=null;
        private int _dragPointer=NoPointer, _picked=-1;
        private bool DraggingArmy => _dragPointer!=NoPointer;
        private bool CanPlace => _run?.Phase=="prepare" && !_guide && !_settings && !_paused && !_codexOpen;

        internal bool CanStartPlacement => CanPlace && !DraggingArmy && !ShowingHand;

        // The same ground remains under the actors when the hand tray disappears.
        // Fit the full depth between the back parapet and the near edge above the controls.
        private const float FieldLeft=246, FieldStep=3.68f, FieldSkew=.35f, FieldSlope=.26f;
        // On touch the slanted back edge otherwise puts the upper rank under the
        // opening warning's counter. Keep the original projection on unmarked waves.
        private float PreparationTop => _desktop || (_run!=null && OpeningPattern!=0) ? 292 : 252;
        private float PreparationBottom => _desktop ? 700 : 626;
        private float PreparationHeight => (PreparationBottom-PreparationTop)/(126-10);
        private int _formationWave;
        private float _formationClock;
        // Give a crowded line more of the available width, keeping the map invertible
        // and stable while the player moves units. Never feed display spacing into combat.
        private float _backWidth=94, _frontStart=116;

        private void FitArmy()
        {
            _formationWave=_run.Wave;
            _formationClock=_clock;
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

        // Beyond the two allied ranks, continue to the gate and the invader entrance.
        private float ProjectDepth(float x) => x<44 ? x-44 : x>240 ? 196+(x-240)*.55f :
            x<=138 ? (x-44)*_backWidth/94 :
            x<=160 ? _backWidth+(x-138)*(_frontStart-_backWidth)/22 :
            _frontStart+(x-160)*(196-_frontStart)/80;

        private float UnprojectDepth(float d) => d<=_backWidth ? 44+d*94/_backWidth :
            d<=_frontStart ? 138+(d-_backWidth)*22/(_frontStart-_backWidth) :
            160+(d-_frontStart)*80/(196-_frontStart);

        internal Vector2 PreparationPoint(float x,float y)
        {
            float depth=ProjectDepth(x);
            return new Vector2(FieldLeft+depth*FieldStep+(y-10)*FieldSkew,
                PreparationTop+(y-10)*PreparationHeight-depth*FieldSlope);
        }

        private Vector2 FieldPoint(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root,screen,null,out var local);
            return new Vector2(local.x+800,450-local.y);
        }

        private bool DropPoint(Vector2 p,out Vector2 world)
        {
            float dx=p.x-FieldLeft, dy=p.y-PreparationTop, height=PreparationHeight;
            float det=FieldStep*height+FieldSkew*FieldSlope;
            world=new Vector2(UnprojectDepth((dx*height-dy*FieldSkew)/det),
                10+(dy*FieldStep+dx*FieldSlope)/det);
            if (world.x<43.999f || world.x>240.001f || world.y<9.999f || world.y>126.001f) return false;
            world=new Vector2(Mathf.Clamp(world.x,44,240),Mathf.Clamp(world.y,10,126));
            return true;
        }

        private void HookFormation(RectTransform target,int unitId)
        {
            var input=target.gameObject.AddComponent<SiegeFormationInput>();
            input.Press=e=>PressTactic(e,unitId);
            input.Release=ReleaseTactic;
            input.Begin=e=>StartPlacement(e,unitId);
            input.Move=PreviewPlacement;
            input.End=DropPlacement;
        }

        private void FormationControls(RectTransform tray)
        {
            SetupGroupPlacement(tray);
            _resetArmy=ButtonAt(tray,"자동 배치",_desktop ? 1495 : 1488,_desktop ? 777 : 664,
                _desktop ? 119 : 130,_desktop ? 66 : 89,RestoreFormation,true,White,_desktop ? 20 : 23);
            _resetArmy.gameObject.SetActive(_run.HasPlacements);
            _undoArmy=null;
            if (!Practice)
            {
                _undoArmy=ButtonAt(tray,"되돌리기",_desktop ? 1476 : 1464,_desktop ? 689 : 553,
                    _desktop ? 160 : 180,_desktop ? 70 : 90,UndoLastMove,true,Gold,_desktop ? 23 : 26);
                _undoArmy.gameObject.SetActive(_run.CanUndoFormation);
            }
        }

        private void PlaceMark(Actor a)
        {
            float size=a.Root.sizeDelta.x;
            var mark=Pic(a.Root,null,size*.5f-25,size+5,11,11,"#25142D");
            a.Placement=mark;
            mark.name="Placed"+a.Unit.Id;
            mark.localRotation=Quaternion.Euler(0,0,45);
            Pic(mark,null,5.5f,5.5f,7,7,Gold);
        }

        private void ZoneEdge(Vector2 a,Vector2 b)
        {
            var middle=(a+b)*.5f;
            var edge=Node(_formationFloor,"ZoneEdge",middle.x,middle.y,(a-b).magnitude,4);
            SiegeHudInlay.Attach(edge,SiegeHudInlay.Part.Boundary);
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
                _landingMark=SiegeHudInlay.Attach(Node(_dropShadow.rectTransform,"FootMarker",28,8,82,18),
                    SiegeHudInlay.Part.Landing);
                _dragFigure=Pic(_formationFloor,null,0,0,1,1).GetComponent<Image>();
                _dragFigure.name="HeldUnit";
                _dragFigure.rectTransform.pivot=new Vector2(.5f,0);
            }
            _dragFigure.rectTransform.sizeDelta=actor.Figure.rectTransform.sizeDelta;
            _dragFigure.rectTransform.localScale=actor.Figure.rectTransform.localScale;
            if (!actor.Root.TryGetComponent(out _heldActor)) _heldActor=actor.Root.gameObject.AddComponent<CanvasGroup>();
            _heldActor.alpha=.24f;
            _formationFloor.gameObject.SetActive(true);
        }

        private void UpdateHeldPose(Actor actor)
        {
            _dragFigure.sprite=actor.Figure.sprite;
            _dragFigure.rectTransform.anchoredPosition=
                _dropShadow.rectTransform.anchoredPosition+actor.Figure.rectTransform.anchoredPosition;
        }

        private void CloseFormation()
        {
            ClearRiskTarget();
            EndTacticPreview();
            HidePlacementHint();
            if (_heldActor) _heldActor.alpha=1;
            if (_practiceDrop) _practiceDrop.transform.parent.gameObject.SetActive(false);
            if (_picked>=0) RestoreRisk();
            ClearSelection();
            _heldActor=null;
            _picked=-1;
            _dragPointer=NoPointer;
            if (_formationFloor) _formationFloor.gameObject.SetActive(false);
        }

        private Actor GrabActor(PointerEventData e,int id)
        {
            if (!CanStartPlacement || (PreviewingTactic && _tacticPointer!=e.pointerId) ||
                !_actorById.TryGetValue(id,out var actor)) return null;
            // A tall neighbour can cover a shorter ally. Prefer the nearest lower body in a crowd.
            var point=FieldPoint(e.pressPosition)+Vector2.up*FormationGrabLift;
            float best=26*26;
            foreach (var candidate in _actors)
            {
                if (!candidate.Unit.Ally || candidate.Unit.Hp<=0) continue;
                float distance=(candidate.Point-point).sqrMagnitude;
                if (distance>=best) continue;
                best=distance;
                actor=candidate;
            }
            return actor.Unit.Hp>0 && actor.Unit.Ally ? actor : null;
        }

        private void PressTactic(PointerEventData e,int id)
        {
            if (_run?.TacticsEnabled!=true) return;
            var unit=GrabActor(e,id)?.Unit;
            if (unit==null || !_run.PreviewTactic(unit,unit.X,unit.Y,_heldTactic)) return;
            HideTip();
            _tacticPointer=e.pointerId;
            InspectPreparationAlly(unit);
            ShowRelicLinks(unit);
            ShowTacticArt(_heldTactic);
        }

        private void ReleaseTactic(PointerEventData e)
        {
            // Unity sends pointer up before end drag. Keep the plan until the drop.
            if (!DraggingArmy && _tacticPointer==e.pointerId) EndTacticPreview();
        }

        private void EndTacticPreview()
        {
            HideTacticArt();
            ClearRelicLinks();
            InspectPreparationAlly(null);
            _tacticPointer=NoPointer;
        }

        private void StartPlacement(PointerEventData e,int id)
        {
            var actor=GrabActor(e,id);
            if (actor==null) return;
            HoldActor(e,actor);
        }

        private void HoldActor(PointerEventData e,Actor actor)
        {
            EndSummon();
            HideTip();
            _dragPointer=e.pointerId;
            _picked=actor.Unit.Id;
            InspectPreparationAlly(actor.Unit);
            ShowDropZone(actor);
            ShowPlacementOrigin(actor);
            PickGroup(actor.Unit.Id);
            if (!_movingGroup) ShowRelicLinks(actor.Unit);
            PreviewPlacement(e);
        }

        private void PreviewPlacement(PointerEventData e)
        {
            if (e.pointerId!=_dragPointer || !CanPlace) return;
            var p=FieldPoint(e.position);
            var held=_actorById[_picked];
            bool inside=DropPoint(p,out var world);
            _dropShadow.rectTransform.anchoredPosition=CanvasPoint(p);
            bool valid,exposed=false;
            if (_movingGroup) valid=PreviewGroup(p,held,world,inside,out exposed);
            else
            {
                valid=inside && _run.CanPlaceUnit(_picked,world.x,world.y);
                if (OpeningPattern!=0)
                    exposed=valid && _run.InOpeningAttack(world.x,world.y);
                else if (Practice && _practiceWarning && _practiceWarning.gameObject.activeSelf)
                    exposed=PreviewPracticeDrop(valid,world.y);
                PreviewRisk(held,valid,exposed);
            }
            _dropShadow.color=!valid ? new Color32(246,80,69,255) :
                exposed ? new Color32(255,160,69,255) : new Color32(22,12,33,92);
            _landingMark.MarkLanding(valid,exposed);
            if (valid && _run.PreviewTactic(held.Unit,world.x,world.y,_heldTactic,
                    _movingGroup ? _selectedAllies : null))
                ShowTacticArt(_heldTactic);
            else HideTacticArt();
            if (!_movingGroup) ShowPlacementHint(p,held,valid,exposed);
            UpdateHeldPose(held);
            _dragFigure.color=valid ? Color.white : new Color32(255,150,139,204);
        }

        private void DropPlacement(PointerEventData e)
        {
            if (e.pointerId!=_dragPointer) return;
            bool moved=false;
            if (CanPlace && DropPoint(FieldPoint(e.position),out var world))
            {
                if (_movingGroup)
                {
                    var unit=_actorById[_picked].Unit;
                    moved=_run.MoveGroup(_selectedAllies,world.x-unit.X,world.y-unit.Y);
                }
                else moved=_run.PlaceUnit(_picked,world.x,world.y);
            }
            CloseFormation();
            if (!moved) return;
            RefreshAfterMove();
        }

        private RectTransform _undoArmy;

        private void RefreshAfterMove()
        {
            SaveProgress();
            Fx("Place", .14f);
            SyncUnits();
            RetryMarker();
            _resetArmy.gameObject.SetActive(_run.HasPlacements);
            if (_undoArmy) _undoArmy.gameObject.SetActive(_run.CanUndoFormation);
        }

        private void UndoLastMove()
        {
            if (!CanStartPlacement || _tacticPointer!=NoPointer || !_run.UndoFormation()) return;
            CloseFormation();
            _riskCursor=0;
            RefreshAfterMove();
        }

        private void RestoreFormation()
        {
            // Automatic placement can dismiss a summon in progress. SyncUnits ends the
            // arrival before rebuilding the actors, while a live drag still owns its drop.
            if (!CanPlace || DraggingArmy || !_run.ResetFormation()) return;
            CloseFormation();
            _riskCursor=0;
            if (Practice) _skipMove=false;
            RefreshAfterMove();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused) _savedOnPause=false;
            else
            {
                InterruptTouches();
                if (!_savedOnPause) SaveProgress();
            }
            TraceState(focused ? "focus" : "blur");
        }
    }
}
