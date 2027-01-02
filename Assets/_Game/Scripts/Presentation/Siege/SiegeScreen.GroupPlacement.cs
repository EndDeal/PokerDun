using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        // The rectangle and selection are UI state. Only a whole, valid drop changes the run.
        private readonly List<int> _selectedAllies=new();
        private readonly List<GroupView> _groupViews=new();
        private RectTransform _groupGround, _groupTools, _selectionBox;
        private TextMeshProUGUI _groupHelp;
        private SiegePlacementMark _groupCheck;
        private Vector2 _boxStart;
        private bool _movingGroup, _usedBox;
        private const string SelectHelp="빈 땅 드래그   여러 아군 선택";
        private const string MoveHelp="선택한 아군을 끌어 이동     Esc  해제";

        private sealed class GroupView
        {
            public SiegePlacementMark Mark;
            public Image Ghost;
            public CanvasGroup Original;
        }

        private void SetupGroupPlacement(RectTransform tray)
        {
            if (!_desktop || Practice || !CanPlace) return;
            // Behind the unit hitboxes, all tap targets and the hand. A drag on an ally stays a move.
            _groupGround=Pic(_root,null,800,450,1600,600,"#00000000");
            _groupGround.name="GroupSelectArea";
            _groupGround.GetComponent<Image>().raycastTarget=true;
            _groupGround.SetSiblingIndex(_field.GetSiblingIndex());
            _groupGround.gameObject.AddComponent<SiegePointer>().Tap=_=>{
                if (CanStartPlacement) ClearSelection();
            };
            var input=_groupGround.gameObject.AddComponent<SiegeFormationInput>();
            input.Begin=BeginBox;
            input.Move=ResizeBox;
            input.End=FinishBox;
            _groupTools=Layer("GroupPlacement");
            _groupTools.SetSiblingIndex(_controls.GetSiblingIndex());
            var help=Pic(tray,null,800,712,441,35,"#160E27F5");
            help.name="GroupPlacementHelp";
            _groupHelp=Label(help,SelectHelp,220,17,432,32,20,"#ABEEE6");
            help.gameObject.SetActive(!_usedBox && _run.Survivors>1);
        }

        private void ReleaseGroupPlacement()
        {
            _riskCursor=0;
            _groupCheck=null;
            if (_groupGround) { _groupGround.gameObject.SetActive(false); Destroy(_groupGround.gameObject); }
            if (_groupTools) { _groupTools.gameObject.SetActive(false); Destroy(_groupTools.gameObject); }
            _groupGround=_groupTools=_selectionBox=null;
            _groupHelp=null;
            _groupViews.Clear();
        }

        private void BeginBox(PointerEventData e)
        {
            if (!CanStartPlacement || e.button!=PointerEventData.InputButton.Left) return;
            // Never turn a second finger on an appearing undo button into a map selection.
            if (_riskTarget!=null || (_undoArmy && _undoArmy.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_undoArmy,e.pressPosition,e.pressEventCamera))) return;
            EndSummon();
            HideTip();
            ClearSelection();
            _groupHelp.transform.parent.gameObject.SetActive(true);
            _dragPointer=e.pointerId;
            _boxStart=FieldPoint(e.pressPosition);
            if (!_selectionBox)
            {
                _selectionBox=Pic(_groupTools,null,0,0,0,0,"#60ECCD27");
                _selectionBox.name="SelectionBox";
                for (int side=0;side<4;side++)
                {
                    bool vertical=side<2;
                    float edge=side%2;
                    var line=Pic(_selectionBox,null,0,0,0,0,"#90FFE3");
                    line.anchorMin=vertical ? new Vector2(edge,0) : new Vector2(0,edge);
                    line.anchorMax=vertical ? new Vector2(edge,1) : new Vector2(1,edge);
                    line.sizeDelta=new Vector2(2,2);
                    line.anchoredPosition=Vector2.zero;
                }
            }
            _selectionBox.gameObject.SetActive(true);
            ResizeBox(e);
        }

        private void ResizeBox(PointerEventData e)
        {
            if (_dragPointer!=e.pointerId || _picked>=0 || !CanPlace) return;
            var point=FieldPoint(e.position);
            var lo=Vector2.Min(_boxStart,point);
            var hi=Vector2.Max(_boxStart,point);
            _selectionBox.anchoredPosition=CanvasPoint((lo+hi)*.5f);
            _selectionBox.sizeDelta=hi-lo;
            int before=_selectedAllies.Count;
            _selectedAllies.Clear();
            foreach (var actor in _actors)
            {
                var p=actor.Point;
                if (!actor.Unit.Ally || actor.Unit.Hp<=0 || p.x<lo.x || p.x>hi.x ||
                    p.y<lo.y || p.y-FormationGrabLift>hi.y) continue;
                int i=_selectedAllies.Count;
                if (i==_groupViews.Count)
                {
                    var mark=Node(_groupTools,"SelectedAlly",0,0,52,26).gameObject.AddComponent<SiegePlacementMark>();
                    mark.Set(SiegePlacementMark.Shape.Selected,new Color32(112,255,220,255));
                    _groupViews.Add(new GroupView { Mark=mark });
                }
                var v=_groupViews[i];
                if (i>=before) v.Mark.gameObject.SetActive(true);
                v.Mark.rectTransform.anchoredPosition=CanvasPoint(p);
                _selectedAllies.Add(actor.Unit.Id);
            }
            for (int i=_selectedAllies.Count;i<before;i++) _groupViews[i].Mark.gameObject.SetActive(false);
            _groupHelp.text=_selectedAllies.Count==0 ? SelectHelp : MoveHelp;
        }

        private void FinishBox(PointerEventData e)
        {
            if (_dragPointer!=e.pointerId || _picked>=0) return;
            ResizeBox(e);
            _usedBox|=_selectedAllies.Count>1;
            _selectionBox.gameObject.SetActive(false);
            _dragPointer=NoPointer;
            if (_selectedAllies.Count==0) ClearSelection();
        }

        private void ClearSelection()
        {
            if (_groupCheck) _groupCheck.gameObject.SetActive(false);
            if (_selectionBox) _selectionBox.gameObject.SetActive(false);
            for (int i=0;i<_selectedAllies.Count;i++)
            {
                var v=_groupViews[i];
                v.Mark.gameObject.SetActive(false);
                v.Mark.color=new Color32(112,255,220,255);
                if (v.Ghost) v.Ghost.gameObject.SetActive(false);
                if (v.Original) v.Original.alpha=1;
                v.Original=null;
            }
            _movingGroup=false;
            _selectedAllies.Clear();
            if (_groupHelp)
            {
                _groupHelp.text=SelectHelp;
                _groupHelp.color=Ink("#ABEEE6");
                _groupHelp.transform.parent.gameObject.SetActive(!_usedBox && _run?.Phase=="prepare" && _run.Survivors>1);
            }
        }

        private void PickGroup(int anchor)
        {
            if (_selectedAllies.Count<2 || !_selectedAllies.Contains(anchor))
            {
                ClearSelection();
                return;
            }
            _movingGroup=true;
            for (int i=0;i<_selectedAllies.Count;i++)
            {
                int id=_selectedAllies[i];
                var v=_groupViews[i];
                if (id==anchor)
                {
                    v.Mark.gameObject.SetActive(false);
                    continue;
                }
                var a=_actorById[id];
                if (!a.Root.TryGetComponent(out v.Original))
                    v.Original=a.Root.gameObject.AddComponent<CanvasGroup>();
                v.Original.alpha=.24f;
                if (!v.Ghost)
                {
                    v.Ghost=Pic(_groupTools,null,0,0,1,1).GetComponent<Image>();
                    v.Ghost.name="GroupGhost";
                    v.Ghost.rectTransform.pivot=new Vector2(.5f,0);
                }
                v.Ghost.rectTransform.sizeDelta=a.Figure.rectTransform.sizeDelta;
                v.Ghost.rectTransform.localScale=a.Figure.rectTransform.localScale;
                v.Ghost.sprite=a.Figure.sprite;
                v.Ghost.gameObject.SetActive(true);
            }
        }

        private bool PreviewGroup(Vector2 p,Actor anchor,Vector2 destination,bool inside,out bool exposed)
        {
            var u=anchor.Unit;
            float dx=destination.x-u.X,dy=destination.y-u.Y;
            bool valid=inside && _run.CanMoveGroup(_selectedAllies,dx,dy);
            exposed=false;
            int risk=_deployedRisk;
            for (int i=0;i<_selectedAllies.Count;i++)
            {
                int id=_selectedAllies[i];
                var actor=_actorById[id];
                var unit=actor.Unit;
                float x=unit.X+dx,y=unit.Y+dy;
                bool hit=valid && _showRisk && _run.InOpeningAttack(x,y);
                if (hit) exposed=true;
                if (valid && _showRisk) risk+=(hit ? 1 : 0)-(Threatened(unit) ? 1 : 0);
                if (id==_picked)
                {
                    _dragFigure.material=hit ? _riskRim : null;
                    continue;
                }
                var v=_groupViews[i];
                var target=inside ? PreparationPoint(x,y) : actor.Point+(p-anchor.Point);
                v.Ghost.rectTransform.anchoredPosition=CanvasPoint(target)+actor.Figure.rectTransform.anchoredPosition;
                v.Ghost.material=hit ? _riskRim : null;
                v.Ghost.color=valid ? Color.white : new Color32(255,150,139,204);
                v.Mark.rectTransform.anchoredPosition=CanvasPoint(target);
                v.Mark.color=!valid ? new Color32(255,113,123,255) :
                    hit ? new Color32(255,200,101,255) : new Color32(112,255,220,255);
            }
            bool safe=valid && !exposed;
            if (safe && !_groupCheck)
            {
                _groupCheck=Node(_groupTools,"GroupLandingCheck",0,0,44,44).gameObject.AddComponent<SiegePlacementMark>();
                _groupCheck.Set(SiegePlacementMark.Shape.Check,new Color32(112,255,220,255));
            }
            if (_groupCheck) _groupCheck.gameObject.SetActive(safe);
            if (safe) _groupCheck.rectTransform.anchoredPosition=CanvasPoint(p+new Vector2(40,0));
            _groupHelp.transform.parent.gameObject.SetActive(!safe);
            string hint=!valid ? "배치 불가     Esc  취소" : "피격 위험     Esc  취소";
            if (!safe && _groupHelp.text!=hint)
            {
                _groupHelp.text=hint;
                _groupHelp.color=Ink(!valid ? "#FF8CA2" : "#FFC375");
            }
            if (_showRisk) SetRiskCount(risk);
            return valid;
        }
    }
}
