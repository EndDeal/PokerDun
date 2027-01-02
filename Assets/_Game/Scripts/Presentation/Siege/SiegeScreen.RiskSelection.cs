using PokerDungeon.Application.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private RectTransform _riskControls, _riskMode, _riskAccent, _riskFoot;
        private TextMeshProUGUI _riskInstructions;
        private Image _riskFigure;
        private Image _riskDestination;
        private PointerEventData _riskRelease;
        private SiegeUnit _riskTarget;
        private int _riskCursor, _riskPointer=NoPointer;

        private void CreateRiskControls()
        {
            // Keep EliteNotice and the danger geometry non-interactive. Only the count and
            // the explicitly selected destination mode sit above the actors.
            _riskControls=Layer("RiskControls");
            _riskControls.SetSiblingIndex(_controls.GetSiblingIndex());
            var next=Pic(_riskControls,null,751,170,310,64,"#FFFFFF01");
            Click(next,"위험 아군 선택",SelectRiskAlly);
            Pic(next,null,155,57,304,3,"#FFB475");
            for (int i=0;i<2;i++)
                Pic(next,null,292,27+i*9,15,5,"#FFCA65").localRotation=Quaternion.Euler(0,0,i==0 ? -45 : 45);

            _riskMode=Layer("RiskDestinationMode");
            _riskMode.SetParent(_riskControls,false);
            _riskMode.anchoredPosition=Vector2.zero;
            var plate=Pic(_riskMode,null,1187,170,555,52,"#231B35");
            _riskInstructions=Label(plate,"",201,26,398,46,22,White);
            _riskInstructions.name="RiskInstructions";
            ButtonAt(plate,"선택 해제",479,26,152,64,CloseFormation,true,Gold,23);

            // Keep the hit surface in the rendered canvas even between selections.
            // A newly activated Graphic can have depth -1 until the next canvas pass.
            var area=Pic(_riskControls,null,630,458,824,514,"#FFFFFF01");
            area.name="RiskDestination";
            _riskDestination=area.GetComponent<Image>();
            _riskDestination.raycastTarget=false;
            var input=area.gameObject.AddComponent<SiegeFormationInput>();
            input.Press=e=>{
                _riskRelease=null;
                if (_riskTarget!=null && _riskPointer==NoPointer && CanStartPlacement) _riskPointer=e.pointerId;
            };
            input.Begin=e=>{
                if (_riskPointer!=e.pointerId || !CanStartPlacement || _riskTarget==null ||
                    !_actorById.TryGetValue(_riskTarget.Id,out var actor)) return;
                _riskAccent.gameObject.SetActive(false);
                HoldActor(e,actor);
            };
            input.Move=PreviewPlacement;
            input.End=DropPlacement;
            input.Release=e=>{
                _riskRelease=null;
                if (_riskPointer!=e.pointerId) return;
                _riskPointer=NoPointer;
                if (e.eligibleForClick && CanStartPlacement && _riskTarget!=null) _riskRelease=e;
            };
            // Up also fires on cancellation. Only a real click on this ground commits a tap.
            area.gameObject.AddComponent<SiegePointer>().Tap=position=>{
                if (_riskRelease==null || !_riskRelease.eligibleForClick || _riskTarget==null ||
                    _riskRelease.position!=position || !CanStartPlacement) return;
                _riskRelease=null;
                PlaceRiskAlly(position);
            };
            _riskAccent=Node(_riskMode,"RiskCursor",800,450,1600,900);
            _riskFigure=Pic(_riskAccent,null,0,0,1,1).GetComponent<Image>();
            _riskFigure.name="RiskFigure";
            _riskFigure.rectTransform.pivot=new Vector2(.5f,0);
            _riskFoot=Node(_riskAccent,"RiskOrigin",0,0,64,80);
            _riskFoot.gameObject.AddComponent<SiegePlacementMark>().Set(
                SiegePlacementMark.Shape.Origin,new Color32(106,255,221,255));
            var corners=Node(_riskFoot,"RiskBrackets",32,40,52,26);
            corners.gameObject.AddComponent<SiegePlacementMark>().Set(
                SiegePlacementMark.Shape.Selected,new Color32(106,255,221,255));
            _riskMode.gameObject.SetActive(false);
        }

        private void SelectRiskAlly()
        {
            if (!CanStartPlacement || !_showRisk || _riskPointer!=NoPointer || _tacticPointer!=NoPointer) return;
            var unit=_run.NextThreatenedAlly(_riskCursor);
            if (unit==null || !_actorById.TryGetValue(unit.Id,out var actor)) return;
            CloseFormation();
            EndSummon();
            HideTip();
            _riskTarget=unit;
            _riskCursor=unit.Id;
            _riskDestination.raycastTarget=true;
            _riskMode.gameObject.SetActive(true);
            _riskAccent.gameObject.SetActive(true);
            if (_groupHelp) _groupHelp.transform.parent.gameObject.SetActive(false);
            _riskFoot.anchoredPosition=CanvasPoint(actor.Point);
            _riskFoot.localScale=actor.Point.y<242 ? new Vector3(1,-1,1) : Vector3.one;
            var figure=actor.Figure.rectTransform;
            _riskFigure.rectTransform.sizeDelta=figure.sizeDelta;
            _riskFigure.rectTransform.localScale=figure.localScale;
            _riskFigure.rectTransform.anchoredPosition=_riskFoot.anchoredPosition+figure.anchoredPosition;
            _riskFigure.sprite=actor.Figure.sprite;
            _riskInstructions.text=$"{UnitName(unit.Key)}   ·   빈 곳을 누르세요";
            _riskInstructions.color=Ink("#ABFFEA");
            if (_run.PreviewTactic(unit,unit.X,unit.Y,_heldTactic)) ShowTacticArt(_heldTactic);
        }

        private void PlaceRiskAlly(Vector2 screen)
        {
            if (!DropPoint(FieldPoint(screen),out var world) ||
                !_run.PlaceUnit(_riskTarget.Id,world.x,world.y))
            {
                _riskInstructions.text=$"{UnitName(_riskTarget.Key)}   ·   다른 빈 곳을 고르세요";
                _riskInstructions.color=Ink("#FFC090");
                return;
            }
            CloseFormation();
            RefreshAfterMove();
        }

        private void ClearRiskTarget()
        {
            _riskRelease=null;
            _riskTarget=null;
            _riskPointer=NoPointer;
            if (_riskDestination) _riskDestination.raycastTarget=false;
            if (_riskMode) _riskMode.gameObject.SetActive(false);
        }
    }
}
