using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed partial class SiegeContinueTests
    {
        private SiegeUnit PrepareTactic(int seed,int opening,string key)
        {
            var run=SiegeRun.Create(seed,Get<string>("_json"),null,opening)
                .EnableAdventures().EnableVeterans().EnableTactics();
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            run.Fight();
            run.Tick(60);
            run.Reveal(-1);
            var unit=run.Units.First(u=>u.Key==key);
            Assert.That(run.PlaceUnit(unit.Id,key=="d7" ? 211 : 233,66),Is.True);
            if (key=="d7") Assert.That(run.PlaceUnit(run.Units.First(u=>u.Key=="d2").Id,239,66),Is.True);
            Set("_sound",false);
            Set("_music",false);
            BindCampaign(run);
            return unit;
        }

        [Test]
        public void V30NewGameKeepsTacticsWhenResumingFromTheTitle()
        {
            Start();
            Assert.That(Run.TacticsEnabled,Is.True);
            SaveTitle();
            Tap("이어하기");
            Assert.That(Run.TacticsEnabled,Is.True);
        }

        [Test]
        public void V30PressWithoutDraggingPreviewsUntilReleaseOrLossOfFocus()
        {
            var unit=PrepareTactic(793,11,"h7");
            var actor=Get<IDictionary>("_actorById")[unit.Id];
            var hit=(Image)actor.GetType().GetField("HitArea").GetValue(actor);
            var screen=RectTransformUtility.WorldToScreenPoint(null,hit.transform.position);
            var e=new PointerEventData(EventSystem.current)
            {
                pointerId=Touch ? 5 : -1,position=screen,pressPosition=screen,button=PointerEventData.InputButton.Left
            };
            var before=Run.CaptureProgress();
            ExecuteEvents.Execute(hit.gameObject,e,ExecuteEvents.pointerDownHandler);
            var clip=Get<RectTransform>("_tacticClip");
            Assert.That(clip && clip.gameObject.activeInHierarchy,Is.True);
            Assert.That(Get<Image>("_tacticGhost").raycastTarget,Is.False);
            Assert.That(Get<int>("_picked"),Is.EqualTo(-1));
            e.pointerId=9;
            ExecuteEvents.Execute(hit.gameObject,e,ExecuteEvents.pointerUpHandler);
            Assert.That(clip.gameObject.activeInHierarchy,Is.True);
            e.pointerId=Touch ? 5 : -1;
            ExecuteEvents.Execute(hit.gameObject,e,ExecuteEvents.pointerUpHandler);
            Assert.That(clip.gameObject.activeInHierarchy,Is.False);
            ExecuteEvents.Execute(hit.gameObject,e,ExecuteEvents.pointerDownHandler);
            Assert.That(clip.gameObject.activeInHierarchy,Is.True);
            Call("InterruptTouches");
            Assert.That(clip.gameObject.activeInHierarchy,Is.False);
            CollectionAssert.AreEqual(before,Run.CaptureProgress());
        }

        [TestCase(793,11,"h7","leap")]
        [TestCase(882,2,"c8","charge")]
        [TestCase(793,31,"d7","protect")]
        public void V30BattleDrawsTheFirstMovementOrWardOnce(int seed,int opening,string key,string effect)
        {
            var unit=PrepareTactic(seed,opening,key);
            var plan=new SiegeTactic();
            Assert.That(Run.PreviewTactic(unit,unit.X,unit.Y,plan),Is.True);
            var cues=new List<SiegeCue>();
            Run.Cue+=cue=>{ if (cue.Kind==effect && cue.ActorId==unit.Id) cues.Add(cue); };
            _screen.enabled=true;
            Call("BeginBattle");
            for (int i=0;i<650 && cues.Count==0 && Run.Phase=="battle";i++)
            {
                Run.Tick(1f/60);
                Set("_clock",(i+1)/60f);
                if (i%6==0) Call("Animate");
            }
            Assert.That(cues.Count,Is.EqualTo(1));
            if (plan.Moves)
            {
                Assert.That(cues[0].TargetX,Is.EqualTo(plan.EndX).Within(.001));
                Assert.That(cues[0].TargetY,Is.EqualTo(plan.EndY).Within(.001));
            }
            else Assert.That(cues[0].Amount,Is.Positive);
            string Kind(SiegeFlash f)=>(string)typeof(SiegeFlash).GetField("_kind",Private).GetValue(f);
            var trace=Get<List<SiegeFlash>>("_flashes").Single(f=>f && f.isActiveAndEnabled && Kind(f)==effect);
            Assert.That(trace.raycastTarget,Is.False);
            float time=effect=="charge" ? .07f : .11f;
            typeof(SiegeFlash).GetField("_time",Private).SetValue(trace,time);
            trace.SetVerticesDirty();
            Set("_fxTime",Get<float>("_fxTime")+time);
            Call("Animate");
            Canvas.ForceUpdateCanvases();
            Assert.That(trace.canvasRenderer.GetMesh().vertexCount,Is.GreaterThan(40));
            Capture("V30-"+effect);
            Assert.That(Get<bool>("_screenRecovery"),Is.False);
        }
    }
}
