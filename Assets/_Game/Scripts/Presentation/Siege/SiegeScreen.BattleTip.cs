using UnityEngine;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private Actor _battleTarget;
        private RectTransform _battleSource;
        private SiegeBattleFrame _battleFrame;
        private int _tipHp, _tipMax;
        private float _tipAttack;
        private bool _tipCrown;

        private Actor InspectedFighter()
        {
            // The side rail inspects the first living member of the named enemy group.
            if (_inspecting.parent==_invaderRail)
            {
                foreach (var group in _invaders)
                {
                    if (group.Fade.transform!=_inspecting) continue;
                    foreach (var unit in group.Units)
                        if (unit.Hp>0 && _actorById.TryGetValue(unit.Id,out var member)) return member;
                    break;
                }
                return null;
            }
            foreach (var actor in _actors)
                if (actor.HitArea && actor.HitArea.rectTransform==_inspecting) return actor;
            return null;
        }

        private void ClearBattleUnitTip()
        {
            if (_battleTarget==null) return;
            if (_battleFrame) _battleFrame.gameObject.SetActive(false);
            var old=_battleTarget;
            _battleTarget=null;
            _battleSource=null;
            if (old.TrackFade && _run?.Phase=="battle")
                old.TrackFade.alpha=ShowTrack(old) ? 1 : 0;
            _formationDirty=true;
        }

        private bool TryBattleUnitTip(Vector2 pointer)
        {
            if (_tipKind!=TipKind.Unit || _run?.Phase!="battle" || !_inspecting)
            {
                ClearBattleUnitTip();
                return false;
            }
            bool changed=_battleTarget==null || _battleSource!=_inspecting || _battleTarget.Unit.Hp<=0;
            if (changed)
            {
                ClearBattleUnitTip();
                _battleTarget=InspectedFighter();
                if (_battleTarget==null) return false;
                _battleSource=_inspecting;
                _formationDirty=true;
                if (!_battleFrame || _battleFrame.transform.parent!=_tracks)
                {
                    _battleFrame=Node(_tracks,"InspectedFighter",0,0,1,1).gameObject.AddComponent<SiegeBattleFrame>();
                    _battleFrame.raycastTarget=false;
                }
                _battleFrame.gameObject.SetActive(true);
                _battleFrame.transform.SetAsLastSibling();
                _battleFrame.Fit(_battleTarget.Root.sizeDelta.x,VisibleHeight(_battleTarget),_battleTarget.Unit.Ally);
                _battleTarget.TrackFade.alpha=1;
            }
            var target=_battleTarget.Unit;
            _battleFrame.rectTransform.anchoredPosition=CanvasPoint(_battleTarget.Point)+
                Vector2.up*(_battleFrame.rectTransform.sizeDelta.y*.5f);
            if (changed || _tipHp!=target.Hp || _tipMax!=target.MaxHp ||
                _tipAttack!=target.Attack || _tipCrown!=_run.CrownActive)
            {
                _tipHp=target.Hp;
                _tipMax=target.MaxHp;
                _tipAttack=target.Attack;
                _tipCrown=_run.CrownActive;
                _hint.text=UnitTip(target);
            }

            // Below the notice row (ends at 751), left of pause and speed (begin at 1136).
            // The contribution button and a low king finish have priority at the left edge.
            bool low=(_kingPlaque && _kingPlaque.anchoredPosition.y<0) ||
                (_majorCue && _majorCue.gameObject.activeSelf && _majorCue.anchoredPosition.y < -300);
            float left=low ? 500 : _paused && !Practice ? 326 : 24;
            const float right=1116;
            float width=right-left;
            float size=low ? 21 : _paused ? 24 : _desktop ? 27 : 29;
            _tipBox.localScale=Vector3.one;
            _tipBox.sizeDelta=new Vector2(width,132);
            _hint.rectTransform.sizeDelta=new Vector2(width-48,108);
            _hint.fontSizeMax=size;
            _hint.fontSizeMin=size*.79f;
            _hint.lineSpacing=0;
            _tipSurface.raycastTarget=_touchUntil>0;
            _tip.anchoredPosition=new Vector2((left+right)*.5f-800,-374);
            _tip.gameObject.SetActive(true);
            return true;
        }
    }
}
