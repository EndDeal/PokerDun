using System.Collections.Generic;
using PokerDungeon.Application.Siege;
using UnityEngine;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private SiegeRun _wired;
        private RectTransform _majorCue;
        private readonly Dictionary<string,float> _nextCue = new();
        private readonly List<SiegeFlash> _flashes = new();

        private float _nextGuardSound;

        private void Guard(Actor target)
        {
            if (Time.unscaledTime < target.GuardUntil) return;
            target.GuardUntil=Time.unscaledTime+.32f;
            if (_sound && Time.unscaledTime>=_nextGuardSound)
            {
                _audio.PlayOneShot(_guardSound);
                _nextGuardSound=Time.unscaledTime+.23f;
            }
            int size=_desktop ? 40 : 50;
            float x=Mathf.Clamp(target.Point.x+18,45,1555);
            float y=Mathf.Clamp(target.Point.y-target.Root.sizeDelta.y*.64f,230,753);
            var shield=Pic(_effects,"Fx/GuardShield",x,y,size,size);
            shield.name="GuardShield";
            var star=Node(shield,"Glint",size*.77f,size*.22f,16,16);
            Pic(star,null,8,8,4,16,"#D1F7FF");
            Pic(star,null,8,8,16,4,"#D1F7FF");
            Pic(star,null,8,8,6,6,"#FFFFFF");
            StartCoroutine(LiftShield(shield,star));
        }

        private static System.Collections.IEnumerator LiftShield(RectTransform shield,RectTransform star)
        {
            var fade=shield.gameObject.AddComponent<CanvasGroup>();
            fade.blocksRaycasts=false;
            var start=shield.anchoredPosition;
            for(float t=0;t<1 && shield;t+=Time.unscaledDeltaTime/.35f)
            {
                shield.anchoredPosition=start+Vector2.up*(32*t*(2-t));
                shield.localScale=Vector3.one*(1+.25f*Mathf.Max(0,1-3*t));
                star.localScale=Vector3.one*Mathf.Max(0,1.12f-2*t);
                fade.alpha=Mathf.Clamp01((1-t)*3);
                yield return null;
            }
            if (shield) Destroy(shield.gameObject);
        }

        private void ShowCue(SiegeCue cue)
        {
            if (!isActiveAndEnabled || _run.Phase!="battle") return;
            if (cue.Kind is "lance" or "sun")
            {
                ShowPatternImpact(cue);
                return;
            }
            if (!_actorById.TryGetValue(cue.ActorId,out var actor) ||
                !_actorById.TryGetValue(cue.TargetId,out var target)) return;
            if (cue.Kind is "potionFrost" or "potionHeal" or "potionFire" or "potionAcid" or "potionLightning")
            {
                BottleFlash(cue,target);
                return;
            }
            if (cue.Kind=="crit") { target.PendingCritical+=cue.Amount; return; }
            if (cue.Kind=="guard") { Guard(target); return; }
            bool major=cue.Kind=="cleave" || cue.Kind=="breath";
            bool limited=_nextCue.TryGetValue(cue.Kind,out float next) && next>_clock;
            if (limited && !major && cue.Kind!="revive") return;
            _nextCue[cue.Kind]=_clock+(cue.Kind=="bolt" ? .065f : major ? .54f : .34f);

            Vector2 At(Actor a) => a.Point-Vector2.up*(a.Root.sizeDelta.y*.41f);
            var start=At(actor);
            var end=At(target);
            var (name,color) = cue.Kind switch
            {
                "cleave" => (SiegeLabels.Special(SiegeLabels.EnemyEntry("king",_run.Wave)),_run.Wave==50 ? "#FF8280" : "#FFE093"),
                "breath" => ("화염 숨결","#FF9954"),
                "combo" => ("연타","#FFAD8F"),
                "revive" => ("부활","#87FFB5"),
                "area" => ("","#FFD48C"),
                _ => ("","#CF9CFF")
            };
            Flash(cue.Kind,start,end,color,major ? .36f : .19f);
            if (name.Length==0 || limited || !major && _nextLabel>_clock) return;
            _nextLabel=_clock+(major ? .49f : .27f);
            if (major)
            {
                if (_majorCue) Destroy(_majorCue.gameObject);
                // Keep signature names over the actor and out of the row of damage numbers.
                float x=Mathf.Clamp(start.x,164,1436);
                float y=Mathf.Max(186,start.y-actor.Root.sizeDelta.y*.61f-39);
                _majorCue=Pic(_effects,null,x,y,260,67,"#190F28");
                for(int i=_floatingText.Count-1;i>=0;i--)
                {
                    var other=_floatingText[i];
                    if (!other) continue;
                    var gap=other.anchoredPosition-_majorCue.anchoredPosition;
                    if (CrossesSkillLabel(gap,other.sizeDelta.x,other.sizeDelta.y>60))
                        RetireFloat(i);
                }
                Label(_majorCue,name,130,33,231,56,35,color,true);
                Float(_majorCue,.85f,16);
                return;
            }
            // Use the same occupancy check for race skills and damage. A packed melee
            // can drop a repeated tag without hiding the corresponding attack or flash.
            float width=name.Length>2 ? 132 : 110;
            for (int i=0;i<3;i++)
            {
                float x=Mathf.Clamp(start.x,95,1505);
                float y=Mathf.Max(206,start.y-actor.Root.sizeDelta.y*.6f-67-66*i);
                if (cue.Kind=="combo" && _actors.Exists(a=>a.Unit.Hp>0 &&
                    Mathf.Abs(a.Point.x-x)<width/2+a.Root.sizeDelta.x*.32f &&
                    y+34>a.Point.y-a.Root.sizeDelta.y*.78f && y-34<a.Point.y+8)) continue;
                if (TextWouldOverlap(x,y,width)) continue;
                var tag=Pic(_effects,null,x,y,width,50,"#150F25D9");
                Label(tag,name,width/2,25,width-18,43,28,color);
                _floatingText.Add(tag);
                Float(tag,.48f,41);
                break;
            }
        }
        private float _nextLabel;
    }
}
