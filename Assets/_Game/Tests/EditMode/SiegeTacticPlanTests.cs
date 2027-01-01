using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeTacticPlanTests
    {
        private const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
        private string _json;
        private SiegeRun _run;
        private SiegeTactic _plan;

        [OneTimeSetUp]
        public void Load() => _json=File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        [SetUp]
        public void SetUp()
        {
            _run=SiegeRun.Create(19,_json).EnableAdventures().EnableVeterans().EnableTactics();
            _plan=new SiegeTactic();
        }

        private SiegeUnit Add(string key,double x,double y)
        {
            var unit=(SiegeUnit)typeof(SiegeRun).GetMethod("Spawn",Private).Invoke(_run,new object[]{key,-1});
            typeof(SiegeUnit).GetProperty("PosX",Private).SetValue(unit,x);
            typeof(SiegeUnit).GetProperty("PosY",Private).SetValue(unit,y);
            return unit;
        }

        private void Field()
        {
            _run.Choose(_run.Offer[0]);
            _run.Reveal(-1);
            if (_run.AwaitingSummon) _run.ConfirmSummon();
            ((List<SiegeUnit>)_run.Units).Clear();
            ((List<SiegeUnit>)_run.Participants).Clear();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SaveHeaderKeepsOldAndNewRunsSeparateAcrossEveryOpeningPhase(bool enabled)
        {
            if (!enabled) _run=SiegeRun.Create(19,_json).EnableAdventures().EnableVeterans();
            foreach (string phase in new[]{"offer","draw","prepare"})
            {
                var bytes=_run.CaptureProgress();
                Assert.That(_run.Phase,Is.EqualTo(phase));
                Assert.That(bytes[3],Is.EqualTo(enabled ? 6 : 5));
                Assert.That(SiegeRun.TryRestoreProgress(_json,bytes,out var restored),Is.True);
                Assert.That(restored.TacticsEnabled,Is.EqualTo(enabled));
                CollectionAssert.AreEqual(bytes,restored.CaptureProgress());
                _run=restored;
                if (phase=="offer") _run.Choose(_run.Offer[0]);
                else if (phase=="draw") _run.Reveal(-1);
            }
        }

        [Test]
        public void DraggingPartyUsesNewCoordinatesWithoutChangingPositionsOrPins()
        {
            Field();
            var guard=Add("d7",50,75);
            var moving=Add("h7",64,65);
            var still=Add("s7",65,75);
            var near=Add("h3",214,65);
            var group=new[]{guard.Id,moving.Id};
            Assert.That(_run.PreviewTactic(guard,188,75,_plan,group),Is.True);
            Assert.That(_plan.Count,Is.EqualTo(2));
            Assert.That(_plan.Target(0),Is.SameAs(moving));
            Assert.That(_plan.TargetX(0),Is.EqualTo(202));
            Assert.That(_plan.Target(1),Is.SameAs(near));
            Assert.That(_plan.TargetX(1),Is.EqualTo(214));
            Assert.That(moving.X,Is.EqualTo(64));
            Assert.That(still.X,Is.EqualTo(65));
            Assert.That(_run.HasPlacements,Is.False);
            Assert.That(_run.PreviewTactic(guard,188,75,_plan),Is.True);
            Assert.That(_plan.Count,Is.EqualTo(1));
            Assert.That(_plan.Primary,Is.SameAs(near));
        }

        [Test]
        public void WardEdgeIsInclusiveAndSelfIsExcluded()
        {
            Field();
            int radius=SiegeBalance.Parse(_json).GuardRadius;
            var giant=Add("d7",100,55);
            var edge=Add("h8",100+radius,55);
            Add("c8",100+radius+.01,55);
            Assert.That(_run.PreviewTactic(giant,100,55,_plan),Is.True);
            Assert.That(_plan.Count,Is.EqualTo(1));
            Assert.That(_plan.Primary,Is.SameAs(edge));
            Assert.Throws<ArgumentOutOfRangeException>(()=>_plan.Target(1));
        }

        [Test]
        public void RearTargetTracksNearestOccupiedRowAndRejectsStaleInput()
        {
            Field();
            var ally=Add("h7",110,108);
            var ordinary=Add("h1",70,20);
            var top=Add("guard",328,24);
            var back=Add("knight",404,66);
            Add("knight",320,66);
            Assert.That(_run.PreviewTactic(ally,110,108,_plan),Is.True);
            Assert.That(_plan.Primary,Is.SameAs(back));
            Assert.That(_plan.EndX,Is.EqualTo(back.X+SiegeBalance.Parse(_json).PounceGap));
            Add("mage",442,66);
            Assert.That(_run.PreviewTactic(ally,110,66,_plan),Is.True);
            Assert.That(_plan.EndX,Is.EqualTo(453));
            Assert.That(_run.PreviewTactic(ally,110,10,_plan),Is.True);
            Assert.That(_plan.Primary,Is.SameAs(top));
            Assert.That(_run.PreviewTactic(ally,float.NaN,10,_plan),Is.False);
            Assert.That(_run.PreviewTactic(ordinary,110,10,_plan),Is.False);
            Assert.That(_run.PreviewTactic(top,100,20,_plan),Is.False);
            Assert.That(_plan.Count,Is.Zero);
            Assert.That(_plan.Moves,Is.False);
            Assert.That(_plan.Key,Is.Null);
        }

        [Test]
        public void RepeatedInspectionCannotAdvanceRandomnessOrChangeTheCheckpoint()
        {
            _run=SiegeRun.Create(793,_json,null,11).EnableAdventures().EnableVeterans().EnableTactics();
            _run.Choose(_run.Offer[0]);
            _run.Reveal(-1);
            _run.Fight();
            _run.Tick(60);
            _run.Reveal(-1);
            var hound=_run.Units.First(u=>u.Key=="h7");
            var before=_run.CaptureProgress();
            for (int step=0;step<256;step++)
                Assert.That(_run.PreviewTactic(hound,44+step%196,10+step%116,_plan),Is.True);
            CollectionAssert.AreEqual(before,_run.CaptureProgress());
        }
    }
}
