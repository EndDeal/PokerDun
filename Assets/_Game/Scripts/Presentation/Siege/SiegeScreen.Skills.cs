using System.Collections.Generic;
using PokerDungeon.Application.Siege;
using UnityEngine;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private SiegeRun _wired;
        private RectTransform _majorCue;
        private Actor _enemyCaster;
        private bool _shownBolt, _shownBomb;
        private RectTransform _boltCast, _bombCast;
        private const float CastWidth=240, CastHeight=52, CastX=-138, CastY=39;
        private readonly Dictionary<string,float> _nextCue = new();
        private readonly List<SiegeFlash> _flashes = new();

        private float _nextGuardSound;
        private float _nextCrowdShield;
        private Actor _signatureSource;
        private Vector2 _signatureImpact;
        private RectTransform _signatureBadge;

        private const float ImpactSeconds=.17f;
        private const float BraceSeconds=.055f;

        private void RegisterImpact(Actor target,float x,float y,float size,int damage)
        {
            bool critical=target.PendingCritical>0;
            bool heavy=critical || damage>=target.Unit.MaxHp*.32f;
            bool dense=_actors.Count>20;
            float force=heavy ? 10 : 7;
            if (dense) force*=.76f;
            if (target.Unit.Key=="king") force*=.58f;
            // Never displace the actor root, the inspection target or its health bar.
            ref var motion=ref target.Motion;
            float side=target.Unit.Ally ? -1 : 1;
            var direction=motion.Incoming==default ? new Vector2(side,0) : motion.Incoming;
            if (motion.BraceUntil<=_fxTime || critical) motion.Recoil=direction;
            bool final=target.Unit.Hp<=0;
            if (heavy && !final && _fxTime>=motion.BraceReady &&
                (target.Unit.Ally || _run.FrostSecondsLeft<=0) &&
                (target.Unit.Key!="king" || _run.BossTelegraph==null))
            {
                motion.BracePose=target.Figure.sprite;
                motion.BraceUntil=_fxTime+BraceSeconds;
                motion.BraceReady=_fxTime+.32f;
            }
            target.HitUntil=Mathf.Max(motion.BraceUntil,_fxTime)+ImpactSeconds;
            target.HitStrength=motion.BraceUntil>_fxTime ? Mathf.Max(force,target.HitStrength) : force;
            if (!_hitSparks)
            {
                var plane=Layer("HitSparks");
                plane.SetSiblingIndex(_effects.GetSiblingIndex());
                _hitSparks=plane.gameObject.AddComponent<SiegeHitSparks>();
                _hitSparks.raycastTarget=false;
            }
            var point=new Vector2(x-800,450-y+size*.46f)-direction*(size*.12f);
            _hitSparks.Burst(point,_fxTime,target.Unit.Id,side,heavy,critical,dense,final,
                direction,FastCrowd,target==_battleTarget);
        }

        private float _nextWardLink;

        private void Guard(Actor target)
        {
            if (Time.unscaledTime < target.GuardUntil) return;
            target.GuardUntil=Time.unscaledTime+.32f;
            if (_sound && Time.unscaledTime>=_nextGuardSound)
            {
                CombatSound(_accentIndex++%2 == 0 ? "Guard" : "GuardAlt", .105f);
                _nextGuardSound=Time.unscaledTime+.23f;
            }
            if (_denseFight)
            {
                if (_fxTime<_nextCrowdShield) return;
                _nextCrowdShield=_fxTime+.22f;
            }
            int size=_desktop ? 40 : 50;
            float x=Mathf.Clamp(target.Point.x-target.Root.sizeDelta.x*.38f,45,1555);
            float y=Mathf.Clamp(target.Point.y-VisibleHeight(target)*.83f,201,753);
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
                if (flash && flash.gameObject.activeSelf && flash.IsSignature)
                {
                    if (_denseFight && flash.Covers(_signatureImpact)) { _signatureImpact=default; return; }
                    active++;
                }
            if (active>=(FastCrowd && source!=_battleTarget ? 1 : _denseFight ? 2 : _actors.Count>20 ? 3 : 5))
            { _signatureImpact=default; return; }
            var key=source.Unit.Key;
            string tint=SignatureTint(key);
            var start=SkillPoint(source);
            Flash(key,start,_signatureImpact,tint,.43f);
            if (_majorCue && _majorCue.gameObject.activeSelf) return;

            float x=Mathf.Clamp(start.x,378,1306);
            // Leave the jump and landing clear even when the label would sit at its apex.
            if (_run.TacticsEnabled && key is "h7" or "c8")
                x=Mathf.Clamp(Mathf.Min(start.x,800+source.Motion.Departure.x)-236,335,1240);
            float ceiling=(_eliteStrike && _eliteStrike.gameObject.activeSelf || _bossSign && _bossSign.gameObject.activeSelf) ? 264 : 211;
            float y=Mathf.Clamp(source.Point.y-source.Root.sizeDelta.y-58,ceiling,620);
            // Move above the back row in crowded fights. Do not cover the top boss timer.
            if (!_denseFight)
                foreach (var other in _actors)
                    if (other.Unit.Hp>0 && Mathf.Abs(other.Point.x-x)<195 && other.Point.y>y-45)
                        y=Mathf.Max(ceiling,Mathf.Min(y,other.Point.y-other.Root.sizeDelta.y-47));
            _nextLabel=_clock+.49f;
            _signatureBadge=SkillBanner(x,y,SiegeLabels.Special(key),tint,true);
        }

        private void TeamTag(RectTransform parent,float x,float y,bool ally)
        {
            var tag=Node(parent,ally ? "AllyTag" : "EnemyTag",x,y,84,40);
            tag.gameObject.AddComponent<SiegeCombatTrim>().Team(ally);
            Label(tag,ally ? "아군" : "적군",42,20,65,38,26,"#1A1026");
        }

        private RectTransform SkillBanner(float x,float y,string title,string tint,bool signature,Actor enemy=null)
        {
            bool ally=enemy==null;
            _enemyCaster=enemy;
            bool warning=(_eliteStrike && _eliteStrike.gameObject.activeSelf) ||
                (_bossSign && _bossSign.gameObject.activeSelf);
            if (_denseFight)
            {
                // Below the relic notices (bottom 751), left of the crown caption (x 524).
                // At full density even the highest rear rank can reach the upper HUD.
                x=268;
                y=820;
            }
            var banner=Node(_effects,signature ? "Signature" : "MajorSkill",
                Mathf.Clamp(x,235,1300),Mathf.Max(y,warning ? 260 : 191),360,60);
            var accent=Ink(tint);
            banner.gameObject.AddComponent<SiegeCombatTrim>().Plaque(Ink(ally ? "#6CE5C1" : "#FF726D"));
            TeamTag(banner,ally ? 76 : 284,30,ally);
            var label=Label(banner,title,ally ? 228 : 132,31,200,54,32,"#FFFFFF",true);
            if (signature) label.name="SignatureName";
            Color top=Ink("#FFFADB"),baseColor=Color.Lerp(top,accent,.58f);
            label.enableVertexGradient=true;
            label.colorGradient=new TMPro.VertexGradient(top,top,baseColor,baseColor);
            _majorCue=banner;
            ReserveMajorCue();
            Float(banner,signature ? .86f : .85f,signature ? 12 : 16);
            return banner;
        }

        private void ClearEnemyBanner()
        {
            if (_enemyCaster==null) return;
            _enemyCaster=null;
            if (!_majorCue) return;
            _majorCue.gameObject.SetActive(false);
            Destroy(_majorCue.gameObject);
            _majorCue=null;
        }

        // Reserve the slot before the shot as numbers can already be rising past it.
        // The portrait rail moves outwards on wide screens, independently of the field.
        private bool CrossesEnemyCast(Vector2 at,float width,bool critical)
        {
            if (!_invaderRail || at.x+width*.6f<_invaderRail.anchoredPosition.x+CastX-CastWidth) return false;
            foreach(var group in _invaders)
            {
                string key=group.Units[0].Key;
                if (key!="mage" && key!="bomber") continue;
                if (key=="mage" ? _shownBolt && !_boltCast : _shownBomb && !_bombCast) continue;
                var slot=(RectTransform)group.Fade.transform;
                Vector2 center=_invaderRail.anchoredPosition+slot.anchoredPosition+
                    new Vector2(CastX-slot.sizeDelta.x/2,slot.sizeDelta.y/2-CastY);
                var gap=at-center;
                // Allow for the 17% caption pulse, damage number drift and its rise.
                float halfHeight=CastHeight*.59f+(critical ? 44 : 32);
                if (Mathf.Abs(gap.x)<CastWidth*.59f+width*.6f+9 &&
                    gap.y<halfHeight && gap.y>-halfHeight-(critical ? 52 : 41)) return true;
            }
            return false;
        }

        // Tie the first projectile of each type to its portrait, away from the melee.
        private void ShowRangedAttack(string key)
        {
            bool bolt=key=="mage";
            if (bolt ? _shownBolt : _shownBomb) return;
            foreach (var group in _invaders)
            {
                if (group.Units[0].Key!=key) continue;
                if (bolt) _shownBolt=true; else _shownBomb=true;
                var cue=Pic(group.Fade.transform as RectTransform,null,CastX,CastY,CastWidth,CastHeight,"#300F20F5");
                if (bolt) _boltCast=cue; else _bombCast=cue;
                cue.name="EnemyCast";
                Pic(cue,null,CastWidth/2,2,CastWidth,4,"#FF7D72");
                Label(cue,SiegeLabels.Special(key),75,27,140,43,26,"#FFDCBC");
                TeamTag(cue,192,27,false);
                Float(cue,1.05f,0);
                break;
            }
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
            if (cue.Kind=="kingDown")
            {
                if (Practice) return;
                // This callback runs inside Fallen. A broken decorative asset must never
                // interrupt the remaining death rewards, boss cleanup or wave settlement.
                try { ShowKingFinish(cue); }
                catch (System.Exception error)
                {
                    ClearKingFinish();
                    Debug.LogWarning("[Siege] King finish art unavailable "+error.Message,this);
                }
                return;
            }
            if (cue.Kind is "lance" or "sun")
            {
                ShowPatternImpact(cue);
                return;
            }
            if (!_actorById.TryGetValue(cue.ActorId,out var actor) ||
                !_actorById.TryGetValue(cue.TargetId,out var target)) return;
            // Use the displayed contact line, including a flanking leap. Team colour is
            // independent of travel direction. Ordinary melee has no directional cue.
            if (actor.Unit.Ally!=target.Unit.Ally && target.PendingCritical==0 &&
                cue.Kind is "crit" or "signature" or "chain" or "bolt" or "area" or "combo" or "cleave" or "breath")
            {
                var from=cue.Kind=="chain" && _signatureSource==actor && _signatureImpact!=default
                    ? _signatureImpact : SkillPoint(actor);
                var line=SkillPoint(target)-from;
                if (line.sqrMagnitude>4) target.Motion.Incoming=new Vector2(line.x,-line.y).normalized;
            }
            if (cue.Kind is "leap" or "charge")
            {
                bool leap=cue.Kind=="leap";
                var departure=actor.Point;
                var landing=PreparationPoint(cue.TargetX,cue.TargetY);
                actor.Motion.Departure=CanvasPoint(departure);
                actor.Motion.ArrivalTime=_fxTime+SiegeFlash.TravelSeconds(leap);
                var lift=Vector2.up*(actor.Root.sizeDelta.y*.3f);
                Flash(cue.Kind,departure-lift,landing-lift,SignatureTint(actor.Unit.Key),SiegeFlash.TravelSeconds(leap)+.08f);
                actor.Point=landing;
                return;
            }
            if (cue.Kind=="protect")
            {
                // A ward belongs to the ally actually struck, never a random frontliner.
                // A golem may have just shown its own armour for this same hit.
                // Share that shield, but keep the link to the giant independent.
                Guard(target);
                if (_denseFight && _fxTime<_nextWardLink) return;
                _nextWardLink=_fxTime+.12f;
                Flash("protect",SkillPoint(actor),SkillPoint(target),"#65DCFF",.36f);
                if (!_majorCue && _clock>=_nextLabel)
                {
                    _nextLabel=_clock+.49f;
                    _signatureBadge=SkillBanner(actor.Point.x,actor.Point.y-actor.Root.sizeDelta.y-58,
                        SiegeLabels.TacticName("d7"),"#78E5FF",true);
                }
                return;
            }
            if (cue.Kind=="signature")
            {
                SignatureAudio(actor.Unit.Key);
                ShowSignature(actor,target);
                return;
            }
            if (cue.Kind=="chain")
            {
                if (_signatureSource==actor && _signatureImpact!=default)
                    Flash("chain",_signatureImpact,SkillPoint(target),SignatureTint("h8"),.38f);
                return;
            }
            if (cue.Kind is "potionFrost" or "potionHeal" or "potionFire" or "potionAcid" or "potionLightning")
            {
                if (target.Unit.Key=="king" && target.Unit.Hp<=0)
                    _lastKingPotion=cue.Kind switch
                    {
                        "potionFire"=>SiegePotion.Fire, "potionAcid"=>SiegePotion.Acid,
                        "potionLightning"=>SiegePotion.Lightning, _=>SiegePotion.None
                    };
                BottleFlash(cue,target);
                return;
            }
            if (_signatureSource==actor && cue.Kind is "area" or "breath" or "bolt")
            {
                _signatureSource=null;
                return;
            }
            if (cue.Kind=="crit") { SkillAudio(cue.Kind); target.PendingCritical+=cue.Amount; return; }
            if (cue.Kind=="guard") { Guard(target); return; }
            bool major=cue.Kind=="cleave" || cue.Kind=="breath";
            // Keep the invaders' visuals and their cooldowns distinct from allied projectiles.
            string effect=actor.Unit.Key switch
            {
                "mage" when cue.Kind=="bolt"=>"royalBolt",
                "bomber" when cue.Kind=="area"=>"royalBomb",
                _=>cue.Kind
            };
            SkillAudio(effect);
            bool limited=_nextCue.TryGetValue(effect,out float next) && next>_clock;
            bool thin=FastCrowd && actor!=_battleTarget && target!=_battleTarget;
            if (limited && (!major || thin && cue.Kind=="breath") && cue.Kind!="revive") return;
            float cooldown=cue.Kind=="bolt" ? .065f : major ? .54f : .34f;
            // The combat clock runs four times faster than the mesh lifetime. Keep
            // enemy projectiles on independent channels and never skip a boss strike.
            if (thin && cue.Kind is "bolt" or "area" or "breath") cooldown*=_speed;
            _nextCue[effect]=_clock+cooldown;

            var start=SkillPoint(actor);
            var end=SkillPoint(target);
            var (name,color) = effect switch
            {
                "cleave" => (SiegeLabels.Special(SiegeLabels.EnemyEntry("king",_run.Wave)),_run.Wave==50 ? "#FF8280" : "#FFE093"),
                "breath" => ("화염 숨결","#FF9954"),
                "combo" => ("연타","#FFAD8F"),
                "revive" => ("부활","#87FFB5"),
                "area" => ("","#FFD48C"),
                "royalBolt" => ("","#85BBFF"),
                "royalBomb" => ("","#FF9C44"),
                _ => ("","#CF9CFF")
            };
            Flash(effect,start,end,color,major ? .36f : effect=="royalBomb" ? .31f : effect=="royalBolt" ? .24f : .19f);
            if (effect is "royalBolt" or "royalBomb") ShowRangedAttack(actor.Unit.Key);
            if (cue.Kind=="breath" && _signatureBadge && _majorCue==_signatureBadge) return;
            if (_kingFinish || name.Length==0 || limited || !major && (_nextLabel>_clock || _denseFight && cue.Kind=="combo")) return;
            _nextLabel=_clock+(major ? .49f : .27f);
            if (major)
            {
                if (_majorCue)
                {
                    if (_enemyCaster!=null && actor.Unit.Ally) return;
                    _majorCue.gameObject.SetActive(false);
                    Destroy(_majorCue.gameObject);
                }
                // Keep signature names over the actor and out of the row of damage numbers.
                float x=Mathf.Clamp(start.x,164,1436);
                float y=Mathf.Max(186,actor.Point.y-Mathf.Max(actor.Root.sizeDelta.y,VisibleHeight(actor))-43);
                SkillBanner(x,y,name,color,false,actor.Unit.Ally ? null : actor);
                return;
            }
            // Use the same occupancy check for race skills and damage. A packed melee
            // can drop a repeated tag without hiding the corresponding attack or flash.
            float width=name.Length>2 ? 132 : 110;
            for (int i=0;i<3;i++)
            {
                float x=Mathf.Clamp(start.x,95,1505);
                float y=Mathf.Max(206,start.y-actor.Root.sizeDelta.y*.6f-67-66*i);
                if (_denseFight && AcrossFighters(x,y,width,false)) continue;
                if (cue.Kind=="combo" && ComboCoversBody(x,y,width)) continue;
                if (TextWouldOverlap(x,y,width)) continue;
                var tag=Pic(_effects,null,x,y,width,50,"#150F25D9");
                Label(tag,name,width/2,25,width-18,43,28,color);
                _floatingText.Add(tag);
                Float(tag,.48f,41);
                break;
            }
        }

        private bool ComboCoversBody(float x,float y,float width)
        {
            foreach (var a in _actors)
                if (a.Unit.Hp>0 && Mathf.Abs(a.Point.x-x)<width/2+a.Root.sizeDelta.x*.32f &&
                    y+34>a.Point.y-a.Root.sizeDelta.y*.78f && y-34<a.Point.y+8) return true;
            return false;
        }
        private float _nextLabel;
    }
}
