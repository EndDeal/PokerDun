using PokerDungeon.Application.Siege;
using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private RectTransform _tacticClip;
        private SiegeTacticGlyph _tacticGround, _tacticMarks;
        private Image _tacticGhost;

        private void ShowTacticArt(SiegeTactic plan)
        {
            // A stationary press previews before the drag layer exists. Never require _picked.
            if (plan==null || !CanPlace || Practice || !_run.TacticsEnabled ||
                !_actorById.TryGetValue(plan.ActorId,out var actor) || actor.Unit.Hp<=0 ||
                (plan.Count==0 && plan.Key is not ("d7" or "c9")))
            {
                HideTacticArt();
                return;
            }

            if (!_tacticClip)
            {
                const float top=128;
                float bottom=PreparationBottom+12;
                _tacticClip=Node(_root,"TacticClip",800,(top+bottom)*.5f,1600,bottom-top);
                _tacticClip.gameObject.AddComponent<RectMask2D>();
                _tacticGround=Node(_tacticClip,"TacticRange",800,450-top,1600,900)
                    .gameObject.AddComponent<SiegeTacticGlyph>();
                _tacticGhost=Pic(_tacticGround.rectTransform,null,0,0,1,1).GetComponent<Image>();
                _tacticGhost.name="TacticLanding";
                _tacticGhost.rectTransform.pivot=new Vector2(.5f,0);
                var marks=Layer("TacticTargets");
                marks.SetSiblingIndex(_focusLayer.GetSiblingIndex());
                _tacticMarks=marks.gameObject.AddComponent<SiegeTacticGlyph>();
                _tacticGround.raycastTarget=_tacticMarks.raycastTarget=false;
            }
            // The hollow flame rim crosses the hostile red wash. All other ranges
            // have filled areas, so keep those behind the danger zones.
            int current=_tacticClip.GetSiblingIndex();
            int next=plan.Key=="s7" ? _field.GetSiblingIndex() : _danger.transform.GetSiblingIndex();
            if (current+1!=next) _tacticClip.SetSiblingIndex(current<next ? next-1 : next);
            if (!_tacticClip.gameObject.activeSelf)
            {
                _tacticClip.gameObject.SetActive(true);
                _tacticMarks.gameObject.SetActive(true);
            }
            if (_eliteSpeech && _eliteSpeech.gameObject.activeSelf) _eliteSpeech.gameObject.SetActive(false);
            _tacticGround.ShowRange(this,plan,PreparationBottom);
            _tacticMarks.ShowTargets(_tacticGround);
            _tacticGhost.enabled=plan.Moves;
            if (plan.Moves)
            {
                var figure=actor.Figure;
                _tacticGhost.sprite=figure.sprite;
                _tacticGhost.rectTransform.sizeDelta=figure.rectTransform.sizeDelta;
                _tacticGhost.rectTransform.localScale=figure.rectTransform.localScale;
                _tacticGhost.rectTransform.anchoredPosition=CanvasPoint(PreparationPoint(plan.EndX,plan.EndY));
                _tacticGhost.color=new Color32(191,246,255,163);
            }
        }

        private void AdvanceTacticArt()
        {
            if (!_tacticClip || !_tacticClip.gameObject.activeSelf) return;
            if (!CanPlace || !_run.TacticsEnabled) { HideTacticArt(); return; }
            _tacticMarks.Advance(Time.unscaledTime);
        }

        private void HideTacticArt()
        {
            if (!_tacticClip || !_tacticClip.gameObject.activeSelf) return;
            _tacticClip.gameObject.SetActive(false);
            _tacticMarks.gameObject.SetActive(false);
            _tacticGhost.sprite=null;
        }
    }
}
