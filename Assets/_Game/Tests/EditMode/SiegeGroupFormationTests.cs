using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeGroupFormationTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private string _json;

        [OneTimeSetUp]
        public void Load() => _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        private SiegeRun Prepare(bool veterans = false)
        {
            var run = SiegeRun.Create(0, _json);
            if (veterans) run.EnableAdventures().EnableVeterans();
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            return run;
        }

        private static SiegeUnit[] Allies(SiegeRun run) => run.Units.Where(u => u.Ally && u.Hp > 0).ToArray();
        private static SiegeUnit Spawn(SiegeRun run) => (SiegeUnit)typeof(SiegeRun).GetMethod("Spawn", Private)
            .Invoke(run, new object[] { "h0", -1 });
        private static (double X, double Y) Foot(SiegeUnit u) =>
            ((double)typeof(SiegeUnit).GetProperty("PosX", Private).GetValue(u),
             (double)typeof(SiegeUnit).GetProperty("PosY", Private).GetValue(u));

        private static int[] Pair(SiegeRun run)
        {
            var pair = Allies(run).Take(2).Select(u => u.Id).ToArray();
            Assert.That(run.PlaceUnit(pair[0], 60, 18), Is.True);
            Assert.That(run.PlaceUnit(pair[1], 80, 18), Is.True);
            return pair;
        }

        [Test]
        public void PreviewNeverPinsAndTranslationCanLandOnAnotherSelectedFoot()
        {
            var run = Prepare();
            var ids = Pair(run);
            var before = run.CaptureProgress();
            Assert.That(run.CanPlaceUnit(ids[0], 80, 18), Is.False);
            Assert.That(run.CanMoveGroup(ids, 20, 0), Is.True);
            Assert.That(run.CaptureProgress(), Is.EqualTo(before));
            Array.Reverse(ids);
            Assert.That(run.MoveGroup(ids, 20, 0), Is.True);
            var allies = Allies(run);
            Assert.That(Foot(allies[0]), Is.EqualTo((80d, 18d)));
            Assert.That(Foot(allies[1]), Is.EqualTo((100d, 18d)));
            Assert.That(run.MoveGroup(ids, -20, 0), Is.True);
            Assert.That(run.CaptureProgress(), Is.EqualTo(before));
        }

        [Test]
        public void ABlockerEnteringAfterPreviewCancelsEveryPinAtTheClosedRadius()
        {
            var run = Prepare();
            var ids = Pair(run);
            var blocker = Spawn(run);
            Assert.That(run.PlaceUnit(blocker.Id, 140, 18), Is.True);
            Assert.That(run.CanMoveGroup(ids, 20, 0), Is.True);
            Assert.That(run.PlaceUnit(blocker.Id, 108, 18), Is.True);
            var before = run.CaptureProgress();
            Assert.That(run.MoveGroup(ids, 20, 0), Is.False);
            Assert.That(run.CanMoveGroup(ids, 28, 0), Is.False);
            Assert.That(run.CaptureProgress(), Is.EqualTo(before));
            Assert.That(run.MoveGroup(ids, 19.999f, 0), Is.True);
            Assert.That(Foot(blocker), Is.EqualTo((108d, 18d)));
        }

        [Test]
        public void OnlyCompleteValidSelectionsMoveDuringPreparation()
        {
            var run = Prepare();
            var allies = Allies(run);
            int a = allies[0].Id, b = allies[1].Id, enemy = run.Units.First(u => !u.Ally).Id;
            var ids = new[] { a, b };
            var before = run.CaptureProgress();
            void Reject(int[] selected, float x, float y)
            {
                Assert.That(run.CanMoveGroup(selected, x, y), Is.False);
                Assert.That(run.MoveGroup(selected, x, y), Is.False);
            }
            Reject(null, 1, 1);
            Reject(Array.Empty<int>(), 1, 1);
            Reject(new[] { a, a }, 1, 1);
            Reject(new[] { a, 0 }, 1, 1);
            Reject(new[] { a, int.MaxValue }, 1, 1);
            Reject(new[] { a, enemy }, 1, 1);
            Reject(ids, 0, 0);
            Reject(ids, .0001f, -.0001f);
            Reject(ids, float.NaN, 1);
            Reject(ids, 1, float.PositiveInfinity);
            Assert.That(run.CaptureProgress(), Is.EqualTo(before));
            Assert.That(run.HasPlacements, Is.False);
            Assert.That(run.CanMoveGroup(ids, 1, 1), Is.True);
            Assert.That(run.HasPlacements, Is.False);
            int health = allies[1].Hp;
            typeof(SiegeUnit).GetProperty("Hp").SetValue(allies[1], 0);
            Reject(ids, 1, 1);
            typeof(SiegeUnit).GetProperty("Hp").SetValue(allies[1], health);
            run.Fight();
            Reject(ids, 1, 1);
            Assert.That(run.HasPlacements, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FractionalPinsSurviveSaveAndResetToTheOriginalAutomaticFormation(bool veterans)
        {
            var run = Prepare(veterans);
            var original = run.Units.Select(Foot).ToArray();
            var ids = Pair(run);
            Assert.That(run.MoveGroup(ids, -16.001f, 0), Is.False);
            Assert.That(run.MoveGroup(ids, 0, -8.001f), Is.False);
            Assert.That(run.MoveGroup(ids, 160.001f, 0), Is.False);
            Assert.That(run.MoveGroup(ids, 0, 108.001f), Is.False);
            Assert.That(run.MoveGroup(ids, 160, 108), Is.True);
            Assert.That(Foot(Allies(run)[1]), Is.EqualTo((240d, 126d)));
            Assert.That(run.MoveGroup(ids, -176, -116), Is.True);
            Assert.That(Foot(Allies(run)[0]), Is.EqualTo((44d, 10d)));
            Assert.That(run.MoveGroup(ids, .125f, .375f), Is.True);
            var bytes = run.CaptureProgress();
            Assert.That(SiegeRun.TryRestoreProgress(_json, bytes, out var copy), Is.True);
            Assert.That(ids.All(copy.IsPlaced), Is.True);
            Assert.That(copy.CaptureProgress(), Is.EqualTo(bytes));
            var units = Allies(copy);
            Assert.That(Foot(units[0]), Is.EqualTo((44.125, 10.375)));
            Assert.That(Foot(units[1]), Is.EqualTo((64.125, 10.375)));
            Assert.That(copy.ResetFormation(), Is.True);
            Assert.That(copy.HasPlacements, Is.False);
            Assert.That(copy.Units.Select(Foot), Is.EqualTo(original));
        }

        [Test]
        public void DenseAutomaticRanksKeepEveryOffsetAndMoveTogether()
        {
            var run = Prepare();
            for (int i = Allies(run).Length; i < 120; i++) Spawn(run);
            typeof(SiegeRun).GetMethod("Deploy", Private).Invoke(run, null);
            var group = Allies(run);
            var ids = group.Select(u => u.Id).ToArray();
            var expected = group.Select(u => (Foot(u).X + 1, Foot(u).Y)).ToArray();
            Assert.That(run.MoveGroup(ids, 1, 0), Is.True);
            Assert.That(group.Select(Foot), Is.EqualTo(expected));
            Assert.That(ids.All(run.IsPlaced), Is.True);
        }

        [Test]
        public void RepeatedPreviewsReuseTheirLookupAfterWarmup()
        {
            var run = Prepare();
            var ids = Pair(run);
            Assert.That(run.PlaceUnit(Spawn(run).Id, 108, 18), Is.True);
            var counter = typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread", Type.EmptyTypes);
            var bytes = (Func<long>)counter?.CreateDelegate(typeof(Func<long>));
            for (int i = 0; i < 64; i++) run.CanMoveGroup(ids, 19 + i % 2, 0);
            int valid = 0;
            long before = bytes?.Invoke() ?? 0;
            for (int i = 0; i < 1024; i++)
                if (run.CanMoveGroup(ids, 19 + i % 2, 0)) valid++;
            if (bytes != null) Assert.That(bytes() - before, Is.Zero);
            Assert.That(valid, Is.EqualTo(512));
        }
    }
}
