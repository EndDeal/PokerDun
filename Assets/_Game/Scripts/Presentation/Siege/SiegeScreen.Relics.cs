using System.Collections.Generic;
using PokerDungeon.Application.Siege;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private sealed class RelicPulse
        {
            public int Id, Wave;
            public bool Heard, Announced;
            public float Start;
            public string Phase;
            public RectTransform Root, Rim;
            public CanvasGroup Frame, Light;
            public Vector2 Source;
            public Image Crown, CrownGlow;
            public Flipbook Beam, Highlight;
            public readonly List<RelicTarget> Targets=new();
        }

        private sealed class RelicTarget
        {
            public int UnitId;
            public RectTransform Root;
            public Flipbook Spell, Book;
            public bool HasSpell;
        }

        private readonly Dictionary<int,RectTransform> _relicIcons=new();
        private readonly List<RelicPulse> _pulses=new();
        private readonly List<(SiegeRelicCue Cue,Vector2 Point,string Phase,int Wave)> _pendingRelics=new();

        private void ClearRelics()
        {
            ClearRelicNotices();
            _pulses.Clear();
            _pendingRelics.Clear();
            Clear(_procFx);
        }

        private void QueueRelic(SiegeRelicCue cue)
        {
            // ReturnWithFeather clears the battle effects before redrawing preparation.
            if (cue.RelicId==39) { _returnNotice=_run; return; }
            // A kill can remove the actor before Tick returns. Snapshot the projected point,
            // but wait until after Redraw to bind to a new summon or the crown's HUD slot.
            foreach (var p in _pulses)
                if (p.Id==cue.RelicId && p.Phase==_run.Phase && p.Wave==_run.Wave) return;
            var point=Vector2.zero;
            if (_run.Phase=="battle" && cue.UnitId>0)
                foreach(var a in _actors)
                    if (a.Unit.Id==cue.UnitId) { point=a.Point; break; }
            _pendingRelics.Add((cue,point,_run.Phase,_run.Wave));
        }

        private static bool Restores(int id) => id is 2 or 7 or 14 or 20 or 23 or 31 or 49 or 51 or 52 or 54 or 58;
        private static string RelicTint(int id) => id switch
        {
            >=40 and <=47 => Tints[id%4],
            3 or 16 or 25 or 26 or 27 or 48 or 50 or 53 or 55 or 56 => "#81E8FF",
            4 or 32 or 36 or 59 => "#95C7FF",
            8 or 34 => "#72FFB2",
            5 or 24 or 33 or 35 or 57 => "#FFA25C",
            _ => Restores(id) ? "#85FFB5" : Gold
        };

        private void ShowRelicCues()
        {
            SyncRelicNotices();
            if (_run.Phase is "lost" or "won" or "offer")
            {
                if (_pulses.Count>0 || _pendingRelics.Count>0) ClearRelics();
                return;
            }
            foreach (var entry in _pendingRelics)
            {
                if (entry.Wave!=_run.Wave || entry.Phase!=_run.Phase) continue;
                int id=entry.Cue.RelicId;
                if (!_relicIcons.ContainsKey(id)) continue;
                RelicPulse pulse=null;
                foreach(var p in _pulses)
                    if (p.Id==id && p.Phase==_run.Phase && p.Wave==_run.Wave) { pulse=p; break; }
                if (pulse==null)
                {
                    pulse=new RelicPulse { Id=id, Wave=_run.Wave, Start=_fxTime, Phase=_run.Phase,
                        Root=Node(_procFx,"RelicEffect_"+id,800,450,1600,900) };
                    pulse.Light=pulse.Root.gameObject.AddComponent<CanvasGroup>();
                    pulse.Light.blocksRaycasts=false;
                    _pulses.Add(pulse);
                }
                if (id==9) BeginCrown(pulse,entry.Point);
                else MarkRelicTarget(pulse,entry.Cue.UnitId,entry.Point);
            }
            _pendingRelics.Clear();

            for (int i=_pulses.Count-1;i>=0;i--)
            {
                var p=_pulses[i];
                float age=_fxTime-p.Start;
                if (p.Phase!=_run.Phase || p.Wave!=_run.Wave || age>=(p.Id==9 ? .97f : .66f))
                {
                    if (p.Rim) { p.Rim.gameObject.SetActive(false); Destroy(p.Rim.gameObject); }
                    p.Root.gameObject.SetActive(false);
                    Destroy(p.Root.gameObject);
                    _pulses.RemoveAt(i);
                    continue;
                }
                if (age<0 || !_relicIcons.TryGetValue(p.Id,out var icon)) continue;
                // PresentSummon binds pulses first, then delays arrivals in BeginSummon.
                // Wait for the presentation clock to advance before reading that start time.
                if (!p.Announced && age>0)
                {
                    p.Announced=true;
                    EnqueueNotice(p.Id);
                }
                if (!p.Heard) { p.Heard=true; ProcAudio(p.Id); }
                if (!p.Rim || p.Rim.parent!=icon) BindPulse(p,icon);
                float t=p.Id==9 ? Mathf.Clamp01((age-.47f)/.5f) : age/.66f;
                p.Frame.alpha=Mathf.Min(1,(1-t)*2.75f);
                p.Highlight.Sample(t);
                p.Rim.localScale=Vector3.one*(.78f+.079f*Mathf.Sin(t*Mathf.PI));
                if (p.Id==9) AnimateCrown(p,icon,age);
                else
                {
                    p.Light.alpha=Mathf.Clamp01((.86f-t)*3.5f);
                    foreach(var target in p.Targets)
                    {
                        if (target.HasSpell) target.Spell.Sample(t*1.24f);
                        if (target.Book.View) target.Book.Sample(t*1.13f);
                        if (target.UnitId<=0) continue;
                        if (_actorById.TryGetValue(target.UnitId,out var a) && a.Unit.Hp>0)
                            target.Root.anchoredPosition=CanvasPoint(a.Point);
                    }
                }
            }
            PresentRelicNotices();
        }

        private void BindPulse(RelicPulse pulse,RectTransform icon)
        {
            var tint=RelicTint(pulse.Id);
            var rim=Node(icon,"RelicPulse_"+pulse.Id,icon.sizeDelta.x/2,icon.sizeDelta.y/2,0,0);
            pulse.Rim=rim;
            pulse.Frame=rim.gameObject.AddComponent<CanvasGroup>();
            pulse.Frame.blocksRaycasts=false;
            Halo(rim,0,0,120,123,tint+"79");
            pulse.Highlight=ClipAt(rim,"SlotSelectedGlow",0,0,66);
        }

        private void MarkRelicTarget(RelicPulse pulse,int unitId,Vector2 point)
        {
            int id=pulse.Id;
            bool heal=Restores(id);
            // One HUD reaction per burst. Cap simultaneous heal markers in a crowded army.
            if (pulse.Targets.Count>=(heal ? 4 : 1)) return;
            if (unitId>0)
            {
                if (point==Vector2.zero)
                    foreach(var a in _actors)
                        if (a.Unit.Id==unitId) { point=a.Point; break; }
            }
            if (point==Vector2.zero) return;
            string tint=RelicTint(id);
            var root=Node(pulse.Root,"Target_"+unitId,point.x,point.y,0,0);
            var target=new RelicTarget { Root=root, UnitId=unitId };
            pulse.Targets.Add(target);
            Halo(root,0,heal ? -14 : -28,heal ? 78 : 118,heal ? 68 : 126,tint+(heal ? "54" : "A6"));
            if (heal || id is 8 or 34)
            {
                target.HasSpell=true;
                target.Spell=ClipAt(root,heal ? "Heal" : "Souls",0,heal ? -32 : -54,heal ? 78 : 106);
                if (id==34)
                {
                    var offset=BookPosition(point);
                    target.Book=ClipAt(root,"Book",offset.x,offset.y,70);
                    for (int i=1;i<=3;i++)
                    {
                        var sparkle=Vector2.Lerp(offset,new Vector2(0,-38),.24f+i*.16f);
                        Pic(root,null,sparkle.x,sparkle.y,4,4,"#9DFFC5");
                    }
                }
            }
            else
            {
                var badge=Pic(root,Icon(id),0,-79,36,36);
                badge.name="RelicMark";
            }
        }

        // Pick a gap just once on revival. The book then follows the skeleton without
        // jumping between gaps as other units move in and out of the melee.
        private Vector2 BookPosition(Vector2 foot)
        {
            Vector2 best=new Vector2(-57,-82);
            float bestScore=float.NegativeInfinity;
            for (int n=0;n<24;n++)
            {
                float angle=n*Mathf.PI/6;
                var offset=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(n<12 ? 77 : 108)-Vector2.up*32;
                var at=foot+offset;
                if (at.x<52 || at.x>1548 || at.y<160 || at.y>755) continue;
                float score=16;
                foreach(var a in _actors)
                {
                    if (a.Unit.Hp<=0) continue;
                    float size=a.Root.sizeDelta.x;
                    var delta=at-(a.Point-Vector2.up*(size*.38f));
                    score=Mathf.Min(score,Mathf.Max(Mathf.Abs(delta.x)-size*.31f-30,
                        Mathf.Abs(delta.y)-size*.44f-31));
                }
                if (n>=12) score-=9;
                if (TextWouldOverlap(at.x,at.y,66)) score-=17;
                if (score>bestScore) { bestScore=score; best=offset; }
            }
            return best;
        }

        private void BeginCrown(RelicPulse p,Vector2 point)
        {
            p.Source=point==Vector2.zero ? new Vector2(966,460) : point;
            p.Root.name="CrownDrop";
            p.Beam=ClipAt(p.Root,"Beam",p.Source.x,p.Source.y-106,224);
            p.CrownGlow=Halo(p.Beam.View.rectTransform,112,116,258,314,"#FFAC23BD");
            p.Crown=Pic(p.Root,Icon(9),p.Source.x,p.Source.y,100,100).GetComponent<Image>();
            p.Crown.name="FlyingCrown";
        }

        private void AnimateCrown(RelicPulse p,RectTransform icon,float t)
        {
            // Land in the real slot in under 0.65 s, even at two-times battle speed.
            p.Beam.Loop(t*2.45f);
            float travel=Mathf.SmoothStep(0,1,(t-.29f)/.27f);
            Opacity(p.CrownGlow,.74f*(1-travel));
            Opacity(p.Beam.View,1-travel);
            p.Beam.View.gameObject.SetActive(travel<1);
            Vector2 start=CanvasPoint(p.Source)+Vector2.up*Mathf.Lerp(47,129,Mathf.Clamp01(t/.28f));
            Vector2 dest=_root.InverseTransformPoint(icon.position);
            p.Crown.rectTransform.anchoredPosition=Vector2.Lerp(start,dest,travel)+Vector2.up*(70*Mathf.Sin(travel*Mathf.PI));
            p.Crown.rectTransform.sizeDelta=Vector2.one*Mathf.Lerp(106,icon.sizeDelta.x*_uiScale,travel);
            p.Crown.enabled=travel<1;
            // Only one crown may be visible, including while crossing the top bar.
            Opacity(icon.GetComponent<Image>(),p.Crown.enabled ? 0 : 1);
            p.Frame.alpha=travel*Mathf.Clamp01((.97f-t)*5);
        }
    }
}
