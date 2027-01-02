using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeFormationUndoTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private string _json;
        [OneTimeSetUp] public void Load() => _json=File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        private SiegeRun Prepare(int wave=1)
        {
            var run=SiegeRun.CreateForProfile(678,_json,null,null,difficulty:0)
                .EnableAdventures().EnableVeterans().EnableTactics();
            run.Choose(run.Offer[0]);
            if (wave>1)
            {
                typeof(SiegeRun).GetProperty("Wave").SetValue(run,wave);
                typeof(SiegeRun).GetMethod("BeginWave",Private).Invoke(run,null);
                run.Choose(-1);
                if (run.HasPendingEvent) run.ResolveEvent(run.EventChoices-1);
            }
            run.Reveal(-1);
            if (run.AwaitingSummon) run.ConfirmSummon();
            Assert.That(run.Phase,Is.EqualTo("prepare"));
            return run;
        }

        private static SiegeUnit Add(SiegeRun run,string key,double x,double y)
        {
            var unit=(SiegeUnit)typeof(SiegeRun).GetMethod("Spawn",Private).Invoke(run,new object[]{key,-1});
            typeof(SiegeUnit).GetProperty("PosX",Private).SetValue(unit,x);
            typeof(SiegeUnit).GetProperty("PosY",Private).SetValue(unit,y);
            return unit;
        }

        [TestCase(20)]
        [TestCase(40)]
        [TestCase(45)]
        public void CycleUsesIdentitiesWrapsAndRecomputesAfterUndo(int wave)
        {
            var run=Prepare(wave);
            ((List<SiegeUnit>)run.Units).RemoveAll(u=>u.Ally);
            var a=Add(run,"s2",76,68);
            var b=Add(run,"s2",77,68);
            var c=Add(run,"s2",78,68);
            var dead=Add(run,"h9",79,68);
            typeof(SiegeUnit).GetProperty("Hp").SetValue(dead,0);
            Assert.That(run.NextThreatenedAlly(0),Is.SameAs(a));
            Assert.That(run.NextThreatenedAlly(a.Id),Is.SameAs(b));
            Assert.That(run.NextThreatenedAlly(c.Id),Is.SameAs(a));
            Assert.That(run.PlaceUnit(b.Id,48,116),Is.True);
            Assert.That(run.NextThreatenedAlly(a.Id),Is.SameAs(c));
            Assert.That(run.NextThreatenedAlly(b.Id),Is.SameAs(c));
            Assert.That(run.UndoFormation(),Is.True);
            Assert.That(run.NextThreatenedAlly(a.Id),Is.SameAs(b));
            Assert.That(run.HasPlacements,Is.False);
            Assert.That(run.UndoFormation(),Is.False);
        }

        [Test]
        public void GroupUndoRestoresMixedPinsAndExactCoordinatesDespiteFailedDrops()
        {
            var run=Prepare();
            var a=Add(run,"h8",46,20);
            var b=Add(run,"h8",46,32);
            var ids=new[]{a.Id,b.Id};
            Assert.That(run.PlaceUnit(a.Id,48.123456789,19.012345678),Is.True);
            Assert.That(run.MoveGroup(ids,4,9),Is.True);
            Assert.That(run.CanMoveGroup(ids,2,3),Is.True);
            Assert.That(run.PlaceUnit(a.Id,b.X,b.Y),Is.False);
            Assert.That(run.MoveGroup(ids,500,0),Is.False);
            Assert.That(run.UndoFormation(),Is.True);
            Assert.That((double)typeof(SiegeUnit).GetProperty("PosX",Private).GetValue(a),Is.EqualTo(48.123456789));
            Assert.That((double)typeof(SiegeUnit).GetProperty("PosY",Private).GetValue(a),Is.EqualTo(19.012345678));
            Assert.That((b.X,b.Y),Is.EqualTo((46f,32f)));
            Assert.That(run.IsPlaced(a.Id),Is.True);
            Assert.That(run.IsPlaced(b.Id),Is.False);
            Assert.That(run.UndoFormation(),Is.False);
        }

        [Test]
        public void ResetUndoRestoresAllFeetButResumeOnlyRestoresTheCurrentFormation()
        {
            var run=Prepare();
            var a=run.Units.First(u=>u.Ally);
            Assert.That(run.PlaceUnit(a.Id,45,12),Is.True);
            var feet=run.Units.Select(u=>(u.Id,u.X,u.Y,run.IsPlaced(u.Id))).ToArray();
            var saved=run.CaptureProgress();
            Assert.That(run.ResetFormation(),Is.True);
            Assert.That(run.HasPlacements,Is.False);
            Assert.That(run.UndoFormation(),Is.True);
            Assert.That(run.Units.Select(u=>(u.Id,u.X,u.Y,run.IsPlaced(u.Id))),Is.EqualTo(feet));
            Assert.That(run.CaptureProgress(),Is.EqualTo(saved));
            Assert.That(SiegeRun.TryRestoreProgress(_json,saved,out var copy),Is.True);
            Assert.That(copy.IsPlaced(a.Id),Is.True);
            Assert.That(copy.CanUndoFormation || copy.UndoFormation(),Is.False);
        }

        [Test]
        public void ANewAttemptCannotUndoThePreviousAttempt()
        {
            var run=Prepare();
            run.EnableMobileRewards();
            var ally=run.Units.First(u=>u.Ally);
            Assert.That(run.PlaceUnit(ally.Id,46,13),Is.True);
            run.Fight();
            Assert.That(run.UndoFormation(),Is.False);
            foreach (var unit in run.Units.Where(u=>u.Ally))
                typeof(SiegeUnit).GetProperty("Hp").SetValue(unit,0);
            run.Tick(5);
            Assert.That(run.TryMobileRevive(),Is.True);
            Assert.That(run.Phase,Is.EqualTo("prepare"));
            Assert.That(run.IsPlaced(ally.Id),Is.True);
            Assert.That(run.UndoFormation(),Is.False);
            Assert.That(run.PlaceUnit(ally.Id,49,42),Is.True);
            Assert.That(run.UndoFormation(),Is.True);
            Assert.That((ally.X,ally.Y),Is.EqualTo((46f,13f)));
        }
    }
}
