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
        private Actor _signatureSource;
        private Vector2 _signatureImpact;
        private RectTransform _signatureBadge;

        private const float ImpactSeconds=.17f;

        private void RegisterImpact(Actor target,float x,float y,float size,int damage)
        {
            bool critical=target.PendingCritical>0;
            bool heavy=critical || damage>=target.Unit.MaxHp*.32f;
            bool dense=_actors.Count>20;
            float force=heavy ? 10 : 7;
            if (dense) force*=.76f;
            if (target.Unit.Key=="king") force*=.58f;
            // Never displace the actor root, the inspection target or its health bar.
            target.HitUntil=_fxTime+ImpactSeconds;
            target.HitStrength=force;
            if (!_hitSparks)
            {
                var plane=Layer("HitSparks");
                plane.SetSiblingIndex(_effects.GetSiblingIndex());
                _hitSparks=plane.gameObject.AddComponent<SiegeHitSparks>();
                _hitSparks.raycastTarget=false;
            }
            float side=target.Unit.Ally ? -1 : 1;
            var point=new Vector2(x-800-side*size*.12f,450-y+size*.46f);
            _hitSparks.Burst(point,_fxTime,target.Unit.Id,side,heavy,critical,dense);
        }

        private void Guard(Actor target)
        {
            if (Time.unscaledTime < target.GuardUntil) return;
            target.GuardUntil=Time.unscaledTime+.32f;
            if (_sound && Time.unscaledTime>=_nextGuardSound)
            {
                CombatSound(_accentIndex++%2 == 0 ? "Guard" : "GuardAlt", .105f);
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

        private static Vector2 SkillPoint(Actor actor) =>
            actor.Point-Vector2.up*(actor.Root.sizeDelta.y*.41f);

        private static string SignatureTint(string key) => key switch
        {
            "h7"=>"#FF9054", "h8"=>"#67ADFF", "h9"=>"#DFDAFF",
            "c7"=>"#60EFEE", "c8"=>"#FF628E", "c9"=>"#7CFFDA",
            "d7"=>"#F5B67E", "d8"=>"#FF753D", "d9"=>"#FFDD72",
            "s7"=>"#FF503E", "s8"=>"#D6A1FF", _=>"#FF4764"
        };

        private void ShowSignature(Actor source,Actor target)
        {
            // Signature, optional fork, then the ordinary splash all arrive synchronously.
            // Suppress just that splash, even when this frame already has too many effects.
            _signatureSource=source;
            _signatureImpact=SkillPoint(target);
            int active=0;
            foreach (var flash in _flashes)
                if (flash && flash.gameObject.activeSelf && flash.IsSignature) active++;
            if (active>=(_actors.Count>20 ? 3 : 5)) { _signatureImpact=default; return; }
            var key=source.Unit.Key;
            string tint=SignatureTint(key);
            var start=SkillPoint(source);
            Flash(key,start,_signatureImpact,tint,.43f);
            if (_majorCue && _majorCue.gameObject.activeSelf) return;

            float x=Mathf.Clamp(start.x,378,1306);
            float y=Mathf.Clamp(source.Point.y-source.Root.sizeDelta.y-50,264,620);
            // Move above the back row in crowded fights. Do not cover the top boss timer.
            foreach (var other in _actors)
                if (other.Unit.Hp>0 && Mathf.Abs(other.Point.x-x)<195 && other.Point.y>y-45)
                    y=Mathf.Max(264,Mathf.Min(y,other.Point.y-other.Root.sizeDelta.y-45));
            _nextLabel=_clock+.49f;
            _signatureBadge=_majorCue=Pic(_effects,null,x,y,268,60,"#140F24F5");
            _signatureBadge.name="Signature";
            Pic(_signatureBadge,null,134,2,250,3,tint);
            Pic(_signatureBadge,null,8,30,10,10,tint).localRotation=Quaternion.Euler(0,0,45);
            Pic(_signatureBadge,null,260,30,10,10,tint).localRotation=Quaternion.Euler(0,0,45);
            var label=Label(_signatureBadge,SiegeLabels.Special(key),134,31,228,54,32,"#FFF3D6",true);
            label.name="SignatureName";
            ReserveMajorCue();
            Float(_signatureBadge,.86f,12);
        }

        private void ReserveMajorCue()
        {
            for(int i=_floatingText.Count-1;i>=0;i--)
            {
                var other=_floatingText[i];
                if (!other) continue;
                var gap=other.anchoredPosition-_majorCue.anchoredPosition;
                if (CrossesSkillLabel(gap,other.sizeDelta.x,other.sizeDelta.y>60))
                    RetireFloat(i);
            }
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
            if (cue.Kind=="signature") { ShowSignature(actor,target); return; }
            if (cue.Kind=="chain")
            {
                if (_signatureSource==actor && _signatureImpact!=default)
                    Flash("chain",_signatureImpact,SkillPoint(target),SignatureTint("h8"),.38f);
                return;
            }
            if (cue.Kind is "potionFrost" or "potionHeal" or "potionFire" or "potionAcid" or "potionLightning")
            {
                BottleFlash(cue,target);
                return;
            }
            SkillAudio(cue.Kind);
            if (_signatureSource==actor && cue.Kind is "area" or "breath" or "bolt")
            {
                _signatureSource=null;
                return;
            }
            if (cue.Kind=="crit") { target.PendingCritical+=cue.Amount; return; }
            if (cue.Kind=="guard") { Guard(target); return; }
            bool major=cue.Kind=="cleave" || cue.Kind=="breath";
            bool limited=_nextCue.TryGetValue(cue.Kind,out float next) && next>_clock;
            if (limited && !major && cue.Kind!="revive") return;
            _nextCue[cue.Kind]=_clock+(cue.Kind=="bolt" ? .065f : major ? .54f : .34f);

            var start=SkillPoint(actor);
            var end=SkillPoint(target);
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
            if (cue.Kind=="breath" && _signatureBadge && _majorCue==_signatureBadge) return;
            if (name.Length==0 || limited || !major && _nextLabel>_clock) return;
            _nextLabel=_clock+(major ? .49f : .27f);
            if (major)
            {
                if (_majorCue) Destroy(_majorCue.gameObject);
                // Keep signature names over the actor and out of the row of damage numbers.
                float x=Mathf.Clamp(start.x,164,1436);
                float y=Mathf.Max(186,start.y-actor.Root.sizeDelta.y*.61f-39);
                _majorCue=Pic(_effects,null,x,y,260,67,"#190F28");
                ReserveMajorCue();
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
