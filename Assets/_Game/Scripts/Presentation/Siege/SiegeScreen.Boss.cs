using System.Collections.Generic;
using PokerDungeon.Application.Siege;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private SiegeDanger _danger;
        private RectTransform _bossSign;
        private Image _castBar;
        private TMPro.TextMeshProUGUI _castState;
        private readonly Image[] _beats=new Image[3];
        private int _shownBeat;

        private void BuildBossSign()
        {
            if (_run.Wave!=30 && _run.Wave!=50) return;
            bool sun=_run.Wave==50;
            string tint=sun ? "#FF9995" : "#FFE093";
            _bossSign=Pic(_controls,null,800,167,530,68,"#150D24F4");
            _bossSign.name="BossSign";
            Pic(_bossSign,null,265,2,530,3,tint);
            for(int i=0;i<2;i++)
                Pic(_bossSign,null,3+i*524,2,9,9,tint).localRotation=Quaternion.Euler(0,0,45);
            TeamTag(_bossSign,478,30,false);
            Label(_bossSign,Special(EnemyEntry("king",_run.Wave)),115,29,207,45,29,tint);
            _castState=Label(_bossSign,"",sun ? 280 : 323,29,sun ? 136 : 210,45,25);
            _castState.name="CastState";
            if(sun)
                for(int i=0;i<3;i++)
                {
                    var pip=Pic(_bossSign,null,360+i*29,29,14,14);
                    pip.localRotation=Quaternion.Euler(0,0,45);
                    _beats[i]=pip.GetComponent<Image>();
                }
            Pic(_bossSign,null,265,57,504,8,"#55405A");
            var bar=Pic(_bossSign,null,265,57,504,8,tint);
            bar.name="BossFill";
            bar.pivot=new Vector2(0,.5f);
            bar.anchoredPosition+=Vector2.left*252;
            _castBar=bar.GetComponent<Image>();
            _shownBeat=-1;
            UpdateBossSign();
        }

        internal void CollectAmbushCenters(List<Vector2> centers)
        {
            foreach (var actor in _actors)
                if (_run.IsAmbushTarget(actor.Unit)) centers.Add(CanvasPoint(actor.Point));
        }

        private void UpdateBossSign()
        {
            bool show=_bossSign && _run!=null && _run.Phase=="battle" && !string.IsNullOrEmpty(_run.BossTelegraph);
            if (_danger.gameObject.activeSelf!=show) _danger.gameObject.SetActive(show);
            if (_bossSign && _bossSign.gameObject.activeSelf!=show) _bossSign.gameObject.SetActive(show);
            if (!show) return;
            _danger.Sync(_run,this);
            _castBar.rectTransform.localScale=new Vector3(_run.BossProgress,1,1);
            bool frozen=_run.FrostSecondsLeft>0;
            int beat=_run.RearAmbush ? 8+_danger.MarkCount : _run.BossHit+(frozen ? 4 : 0);
            if (_shownBeat==beat) return;
            _shownBeat=beat;
            bool sun=_run.BossTelegraph=="sun";
            _castBar.color=Ink(frozen ? "#84DFFF" : sun ? "#FF8280" : "#FFE093");
            _castState.color=frozen ? _castBar.color : Ink("#FFF1CE");
            if (_run.RearAmbush)
                _castState.text=_danger.MarkCount==0 ? "기습 회피" : $"후열 기습  {_danger.MarkCount}마리";
            else _castState.text=frozen ? "시전 정지" : !sun ? "직선 관통" :
                    _run.BossHit==2 ? "범위 확대" : _run.BossHit==1 ? "2타" : "1타";
            if (sun)
                for(int i=0;i<_beats.Length;i++)
                {
                    bool current=i==_run.BossHit;
                    bool past=i<_run.BossHit;
                    _beats[i].rectTransform.sizeDelta=Vector2.one*(current ? 18 : past ? 10 : 14);
                    _beats[i].color=current ? _castBar.color : Ink(past ? "#C19580" : "#65485E");
                }
        }

        private void ShowPatternImpact(SiegeCue cue)
        {
            if (_run.RearAmbush)
            {
                bool hit=false;
                foreach (var actor in _actors)
                {
                    if (!_run.IsAmbushTarget(actor.Unit)) continue;
                    var foot=actor.Point;
                    Flash("lance",foot+new Vector2(32,-72),foot,"#FFD782",.25f);
                    hit=true;
                }
                if (hit) { Fx("LanceHit",.28f,true); Duck(.25f); }
                return;
            }
            var at=PreparationPoint(cue.TargetX,cue.TargetY);
            bool spear=cue.Kind=="lance";
            var start=spear ? PreparationPoint(cue.X,cue.TargetY) : at;
            Flash(spear ? "lance" : cue.Amount==3 ? "sun3" : cue.Amount==2 ? "sun2" : "sun1",
                start,at,spear ? "#B2EAFF" : "#FF766B",spear ? .25f : .17f);
            Fx(spear ? "LanceHit" : "Sun"+(cue.Amount-1), spear || cue.Amount==3 ? .28f : .19f, true);
            Duck(.25f);
        }

        private void BottleFlash(SiegeCue cue,Actor target)
        {
            var tint=cue.Kind switch
            {
                "potionFrost"=>"#97EFFF", "potionHeal"=>"#7CFFD0", "potionAcid"=>"#C6FC6C",
                "potionLightning"=>"#FFE178", _=>"#FF9950"
            };
            var at=target.Point-Vector2.up*target.Root.sizeDelta.y*.33f;
            Flash(cue.Kind,at-Vector2.up*125,at,tint,.33f);
        }

        private void Flash(string kind,Vector2 start,Vector2 end,string tint,float duration)
        {
            var flash=_flashes.Find(f=>f && !f.gameObject.activeSelf);
            if (!flash && _flashes.Count<28)
            {
                flash=Node(_field,"Skill",800,450,1600,900).gameObject.AddComponent<SiegeFlash>();
                flash.raycastTarget=false;
                _flashes.Add(flash);
            }
            if (!flash) return;
            flash.transform.SetAsLastSibling();
            flash.Play(kind,start,end,Ink(tint),duration);
        }
    }
}
