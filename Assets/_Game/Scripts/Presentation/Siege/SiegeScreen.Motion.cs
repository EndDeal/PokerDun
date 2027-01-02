using System.Collections.Generic;
using PokerDungeon.Application.Siege;
using UnityEngine;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private readonly Dictionary<SiegeUnit,Actor> _redrawActors = new();

        private struct BodyMotion
        {
            public Vector2 LastPosition;
            public float Clock, Time, Stride, Travel, StepLength, Speed, SampleTime;
            public bool Flying, Heavy, Bounding, Ranged, Charging;
            public float BraceUntil, BraceReady;
            public Sprite BracePose;
            public Vector2 Incoming, Recoil;
            public float ArrivalTime;
            public Vector2 Departure;
        }

        private BodyMotion StartMotion(SiegeUnit unit)
        {
            var stats=_data[unit.Key];
            bool heavy=unit.Clan==2 || unit.Key is "king" or "guard" or "bastion";
            bool bounding=unit.Clan==0 || unit.Key is "c4" or "raider";
            return new BodyMotion
            {
                LastPosition=new Vector2(unit.X,unit.Y), Clock=_clock, Time=_fxTime+unit.Id*.347f,
                Stride=Mathf.Repeat(unit.Id*.618034f,2), Speed=Mathf.Max(1,stats.Speed),
                StepLength=heavy ? 8.5f : bounding ? 9f : 6.5f,
                Flying=unit.Key is "c7" or "s2" or "s4" or "s5" or "s7" or "s9",
                Heavy=heavy, Bounding=bounding, Ranged=stats.Range>50
            };
        }

        private void AdvanceStride(Actor actor,bool inBattle,bool frozen)
        {
            var unit=actor.Unit;
            ref var m=ref actor.Motion;
            float dt=_clock-m.Clock;
            m.Clock=_clock;
            if (!inBattle)
            {
                m.LastPosition=new Vector2(unit.X,unit.Y);
                m.Time=_fxTime+unit.Id*.347f;
                return;
            }
            if (dt<=0) return;
            var at=new Vector2(unit.X,unit.Y);
            var delta=at-m.LastPosition;
            m.LastPosition=at;
            if (frozen) return;
            // Keep the short wing strokes readable even at 4x and continuous across takeoff.
            if (IsBat(unit.Key)) m.Time=_fxTime+unit.Id*.347f;
            else m.Time+=dt;
            // Count distance in simulation units. Camera spacing and crowd separation on screen
            // must not cause a stationary fighter to walk. Ease out the last step at contact.
            float distance=delta.magnitude;
            // At high refresh rates several renders can share the same 60 Hz simulation tick.
            m.SampleTime+=dt;
            if (distance==0 && m.SampleTime<1f/60) return;
            float pace=Mathf.Clamp01(distance/(m.SampleTime*m.Speed)-.08f);
            m.Travel=Mathf.MoveTowards(m.Travel,pace,m.SampleTime*(pace>m.Travel ? 14 : 8));
            m.SampleTime=0;
            if (pace>0) m.Stride=Mathf.Repeat(m.Stride+distance/m.StepLength,2);
        }

        private static Sprite RestPose(Actor actor,float size,ref Vector2 offset)
        {
            string key=actor.Unit.Key;
            float t=actor.Motion.Time;
            // Six idle strips were padded to fit tails or wings. Match their walk pivots.
            int shift=key switch { "s2"=>4, "h1" or "h4" or "s5"=>2, "h3" or "h8"=>1, _=>0 };
            offset.x=-shift*size/64;
            return actor.Idle[IdleFrame(key,t,actor.Idle.Length)];
        }

        private static Sprite WalkPose(Actor actor,ref Vector2 offset)
        {
            ref var m=ref actor.Motion;
            int foot=m.Stride<1 ? 0 : 1;
            float step=m.Stride-foot;
            // Hold the planted foot a little longer on armoured units. Quadrupeds
            // extend forward near the top of a bound and land with their feet together.
            float lift=Mathf.Clamp01(step/(m.Heavy ? .63f : .90f));
            lift=4*lift*(1-lift)*m.Travel;
            offset.y=lift*(m.Heavy ? 1.4f : m.Bounding ? 3.8f : 2.2f);
            offset.x=m.Bounding ? lift*2 : (foot==0 ? -1 : 1)*lift;
            return actor.Frames[foot];
        }

        private static bool IsBat(string key) => key is "s2" or "s5";

        private static Sprite FlightPose(Actor actor,float size,ref Vector2 offset)
        {
            ref var m=ref actor.Motion;
            // Idle has both horizontal passes between the raised and lowered wings.
            if (IsBat(actor.Unit.Key))
            {
                offset.y=Mathf.Sin(m.Time*3.5f)*.025f*size;
                return RestPose(actor,size,ref offset);
            }
            float flap=Mathf.Repeat(m.Time*1.65f,1);
            float height=Mathf.Sin((flap-.16f)*2*Mathf.PI);
            offset.y=(Mathf.Sin(m.Time*3.5f)*.034f+height*.017f)*size;
            if (m.Travel<=.15f) return RestPose(actor,size,ref offset);
            offset.x=(1+height)*m.Travel;
            return actor.Frames[flap<.66f ? 0 : 1];
        }

        // The last cell of these two leaps ends at the neck. Use the fully
        // extended stride and move the whole figure, including in victory poses.
        private static bool LeapsFromStride(string key) => key is "h2" or "h5";
        private static Sprite StrikePose(Actor actor) => actor.Frames[LeapsFromStride(actor.Unit.Key) ? 1 : 3];

        private Sprite AttackPose(Actor actor,float remaining,ref Vector2 offset)
        {
            ref var m=ref actor.Motion;
            // The model owns the impact and the 0.2 s swing. Never delay the hit to play a pose.
            float t=Mathf.Clamp01(1-remaining*5);
            bool boss=actor.Unit.Key=="king" && _run.Wave is 30 or 50;
            float ready=boss ? 0 : m.Heavy ? .30f : .18f;
            if (t<ready)
            {
                offset.x=-Mathf.Lerp(2,4,t/ready);
                offset.y=m.Flying ? 2 : 0;
                return actor.Frames[2];
            }
            float strike=(t-ready)/(1-ready);
            float extension=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.23f,1,strike));
            if (LeapsFromStride(actor.Unit.Key))
            {
                offset.x=extension*16;
                offset.y=extension*4+Mathf.Sin(strike*Mathf.PI)*5;
                return strike<.83f ? StrikePose(actor) : actor.Frames[0];
            }
            offset.x=extension*(m.Flying ? 5 : m.Ranged ? 2 : m.Heavy ? 6 : m.Bounding ? 8 : 5);
            if (m.Flying) offset.y=-3*extension;
            else if (m.Bounding) offset.y=2*extension;
            else if (m.Ranged) offset.y=2*Mathf.Sin(strike*Mathf.PI);
            return strike<.83f ? StrikePose(actor) : actor.Frames[0];
        }

        private void AnimateBody(Actor actor,float size,float scale,bool inBattle,Color tint)
        {
            var unit=actor.Unit;
            bool frozen=inBattle && !unit.Ally && _run.FrostSecondsLeft>0;
            AdvanceStride(actor,inBattle,frozen);
            ref var m=ref actor.Motion;
            var offset=Vector2.zero;
            bool attacking=inBattle && unit.AttackTime>0;
            if (unit.Key=="raider")
            {
                if (attacking && !m.Charging && !frozen) SkillAudio("charge");
                m.Charging=attacking;
            }
            bool casting=inBattle && unit.Key=="king" && _run.BossTelegraph!=null;
            Sprite pose;
            if (attacking)
                pose=AttackPose(actor,unit.AttackTime,ref offset);
            else if (casting)
            {
                offset.x=-Mathf.SmoothStep(0,5,_run.BossProgress);
                pose=actor.Frames[2];
            }
            else if (m.Flying) pose=FlightPose(actor,size,ref offset);
            else if (m.Travel>.15f) pose=WalkPose(actor,ref offset);
            else pose=RestPose(actor,size,ref offset);

            // Art already faces its opponent. Mirror only the displacement.
            float facing=unit.Ally ? 1 : -1;
            // The source strip's padding is a pivot correction, not a movement.
            offset.x*=facing*(attacking || casting || m.Travel>.15f ? scale : 1);
            offset.y*=scale;
            if (frozen) tint=new Color(.49f,.89f,1f);
            if (inBattle && actor.HitUntil>_fxTime)
            {
                // Only the struck body holds its contact frame. Keep sampling the real gait,
                // so moving, attacking or freezing during the beat never queues lost time.
                bool braced=m.BraceUntil>_fxTime && !frozen && !casting;
                if (braced)
                {
                    pose=m.BracePose;
                    offset=Vector2.zero;
                }
                float t=braced ? 0 : Mathf.Clamp01(1-(actor.HitUntil-_fxTime)/ImpactSeconds);
                float release=m.Heavy ? .52f : .68f;
                float recoil=1-Mathf.Clamp01(t/release);
                float settle=Mathf.InverseLerp(release,1,t);
                float kick=actor.HitStrength*(m.Heavy ? .72f : 1);
                float hit=recoil*recoil;
                if (!frozen)
                {
                    offset.x=offset.x*(1-hit)+m.Recoil.x*kick*(hit-.14f*4*settle*(1-settle));
                    offset.y+=kick*hit*((m.Flying ? .55f : m.Heavy ? .10f : .33f)+.58f*m.Recoil.y);
                }
                tint=Color.Lerp(tint,new Color32(255,145,123,255),Mathf.Max(0,1-t*2));
                if (braced) tint=new Color32(255,205,144,255);
            }
            if (inBattle && m.ArrivalTime>_fxTime)
            {
                // The simulation has already dealt the strike. Draw the travel on the
                // FX clock so the leap is still legible at 4x and freezes on pause.
                bool leap=unit.Key=="h7";
                float progress=1-((m.ArrivalTime-_fxTime)/SiegeFlash.TravelSeconds(leap));
                Vector2 at=CanvasPoint(actor.Point);
                var path=SiegeFlash.Transit(m.Departure,at,Mathf.Clamp01(progress),leap);
                offset=path-at+offset*progress;
                if (progress<.8f) pose=actor.Frames[2];
            }
            // Only move the body. The shadow, health bar, pointer target and placement mark stay put.
            offset.x=Mathf.Round(offset.x);
            offset.y=Mathf.Round(offset.y);
            var image=actor.Figure;
            image.color=tint;
            if (image.sprite!=pose) image.sprite=pose;
            var body=image.rectTransform;
            if (body.anchoredPosition!=offset) body.anchoredPosition=offset;
        }
    }
}
