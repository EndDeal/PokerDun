using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;
using PokerDungeon.Infrastructure;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeProgressStoreTests
    {
        private string _json, _folder, _path;
        private SiegeProgressStore _store;
        private string Backup => _path + ".bak";
        private string Temp => _path + ".tmp";

        [SetUp]
        public void SetUp()
        {
            _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");
            _folder = Path.Combine(Path.GetTempPath(), "SiegeProgress-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _path = Path.Combine(_folder, "run.dat");
            _store = new SiegeProgressStore(_path);
        }

        [TearDown]
        public void TearDown()
        {
            _store.Clear(); // Drain even when an assertion interrupted a queue.
            foreach (var file in Directory.GetFiles(_folder)) File.Delete(file);
            Directory.Delete(_folder);
        }

        private SiegeCheckpoint Frame(int seed)
        {
            var run = SiegeRun.Create(seed, _json);
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            return new SiegeCheckpoint
            {
                State = run.CaptureProgress(), Speed = 2, Available = 3, NewUnlocks = 1,
                Traits = new[] { 2, 3, 8, 4 }, UnlockIds = new[] { 48, 26 },
                RelicCounts = new int[SiegeBalance.RelicCount], Battle = new byte[] { 1, 2, 3 }
            };
        }

        private bool Save(SiegeCheckpoint frame, bool replace = false) =>
            _store.SaveAsync(frame, replace).GetAwaiter().GetResult();

        private SiegeCheckpoint Read(byte[] expected, bool backup)
        {
            var frame = _store.Load(_json, out var run);
            Assert.That(frame, Is.Not.Null);
            Assert.That(_store.UsedBackup, Is.EqualTo(backup));
            Assert.That(_store.Unreadable, Is.False);
            Assert.That(frame.State, Is.EqualTo(expected));
            Assert.That(run.CaptureProgress(), Is.EqualTo(expected));
            return frame;
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void EveryBattleSpeedSurvivesReopening(int speed)
        {
            var frame = Frame(9);
            frame.Speed = speed;
            Assert.That(Save(frame), Is.True);
            _store = new SiegeProgressStore(_path);
            Assert.That(Read(frame.State, false).Speed, Is.EqualTo(speed));
        }

        [Test]
        public void LoadDrainsQueuedWritesInOrderAndArraysBelongToTheSnapshot()
        {
            var c = Frame(9);
            var expected = (byte[])c.State.Clone();
            var tasks = new Task<bool>[12];
            for (int i = 0; i < tasks.Length; i++)
            {
                c.RelicCounts[9] = i;
                tasks[i] = _store.SaveAsync(c, i == 0);
            }
            c.RelicCounts[9] = 999;
            c.State[0] ^= 1;
            c.Traits[1] = 99;
            c.UnlockIds[1] = 57;
            c.Battle[2] = 77;
            c.Speed = 1;
            var latest = Read(expected, false);
            Assert.That(tasks.All(t => t.IsCompleted && t.Result), Is.True);
            Assert.That(latest.RelicCounts[9], Is.EqualTo(11));
            Assert.That(latest.Traits[1], Is.EqualTo(3));
            Assert.That(latest.UnlockIds[1], Is.EqualTo(26));
            Assert.That(latest.Battle[2], Is.EqualTo(3));
            Assert.That(latest.Speed, Is.EqualTo(2));
            Assert.That(latest.Available, Is.EqualTo(3));
            Assert.That(latest.NewUnlocks, Is.EqualTo(1));
            File.WriteAllText(_path, "damaged");
            Assert.That(Read(expected, true).RelicCounts[9], Is.EqualTo(10));
            Assert.That(File.Exists(Temp), Is.False);
        }

        [Test]
        public void ClearWaitsForPendingWritesAndLateWorkersCannotRecreateTheSlot()
        {
            var c = Frame(12);
            var tasks = Enumerable.Range(0, 10).Select(i => _store.SaveAsync(c, i == 0)).ToArray();
            Assert.That(_store.Clear(), Is.True);
            Assert.That(tasks.All(t => t.IsCompleted && t.Result), Is.True);
            Assert.That(Directory.GetFiles(_folder), Is.Empty);
            Assert.That(_store.Load(_json, out var run), Is.Null);
            Assert.That(run, Is.Null);
            Assert.That(_store.Unreadable || _store.UsedBackup, Is.False);
            Assert.That(_store.Clear(), Is.True);
        }

        [Test]
        public void CorruptPrimaryIsNeverRotatedOverTheFirstGoodBackupAfterRecovery()
        {
            var first = Frame(1);
            Assert.That(Save(first), Is.True);
            byte[] good = File.ReadAllBytes(Backup);
            Assert.That(File.ReadAllBytes(_path), Is.EqualTo(good));
            byte[] corrupt = (byte[])good.Clone();
            corrupt[corrupt.Length / 2] ^= 0x20;
            File.WriteAllBytes(_path, corrupt);
            _store = new SiegeProgressStore(_path);
            var recovered = Read(first.State, true);
            recovered.Speed = 1;
            Assert.That(Save(recovered), Is.True);
            Assert.That(File.ReadAllBytes(Backup), Is.EqualTo(good));
            Assert.That(Read(first.State, false).Speed, Is.EqualTo(1));
            File.WriteAllBytes(_path, Array.Empty<byte>());
            Assert.That(Read(first.State, true).Speed, Is.EqualTo(2));
            File.WriteAllBytes(Backup, corrupt);
            Assert.That(_store.Load(_json, out var missing), Is.Null);
            Assert.That(missing, Is.Null);
            Assert.That(_store.Unreadable && !_store.UsedBackup, Is.True);
            Assert.That(_store.Clear(), Is.True);
            Assert.That(_store.Unreadable || _store.UsedBackup, Is.False);
        }

        [Test]
        public void QueuedNewGameStartsItsOwnBackupChain()
        {
            var old = Frame(101);
            var fresh = Frame(202);
            Assert.That(old.State, Is.Not.EqualTo(fresh.State));
            var a = _store.SaveAsync(old, true);
            var b = _store.SaveAsync(old);
            var c = _store.SaveAsync(fresh, true);
            Read(fresh.State, false);
            Assert.That(a.Result && b.Result && c.Result, Is.True);
            File.Delete(_path);
            _store = new SiegeProgressStore(_path);
            Read(fresh.State, true);
        }

        [Test]
        public void FailedNewGameWriteStillReplacesTheOldBackupOnOrdinaryRetry()
        {
            var old = Frame(1);
            var fresh = Frame(2);
            Assert.That(Save(old, true), Is.True);
            var good = File.ReadAllBytes(_path);
            Directory.CreateDirectory(Temp);
            try { Assert.That(Save(fresh, true), Is.False); }
            finally { Directory.Delete(Temp); }
            Assert.That(File.ReadAllBytes(_path), Is.EqualTo(good));
            Assert.That(File.ReadAllBytes(Backup), Is.EqualTo(good));
            // The first new-game command is not repeated when the next action autosaves.
            Assert.That(Save(fresh), Is.True);
            File.WriteAllText(_path, "bad");
            _store = new SiegeProgressStore(_path);
            Read(fresh.State, true);
        }

        [Test]
        public void CommitFailureDoesNotDeleteTheOnlyRecoverableCopy()
        {
            var old = Frame(71);
            Assert.That(Save(old, true), Is.True);
            var good = File.ReadAllBytes(Backup);
            File.Delete(_path);
            Directory.CreateDirectory(_path);
            try
            {
                Read(old.State, true);
                Assert.That(Save(Frame(72), true), Is.False);
                Assert.That(File.Exists(Temp), Is.False);
                Assert.That(File.ReadAllBytes(Backup), Is.EqualTo(good));
            }
            finally { Directory.Delete(_path); }
            _store = new SiegeProgressStore(_path);
            Read(old.State, true);
        }

        [Test]
        public void ValidOuterChecksumCannotHideBadMetadataOrCorruptRun()
        {
            var valid = Frame(32);
            Assert.That(Save(valid), Is.True);
            var original = File.ReadAllBytes(_path);
            // Version 1 stores five Int32 header fields, then unlock IDs, four traits,
            // relic counters, the replay's byte count, replay data and run data.
            int replay = sizeof(int) * (5 + valid.UnlockIds.Length + 4 + SiegeBalance.RelicCount);
            int state = replay + sizeof(int) + valid.Battle.Length;
            Assert.That(original.Length, Is.EqualTo(state + valid.State.Length + sizeof(uint)));
            foreach (int offset in new[] { 4, 16, replay, state })
            {
                var broken = (byte[])original.Clone();
                for (int i = 0; i < sizeof(int); i++) broken[offset + i] = 0xff;
                int length = broken.Length - sizeof(uint);
                uint checksum = 2166136261;
                for (int i = 0; i < length; i++) checksum = unchecked((checksum ^ broken[i]) * 16777619);
                BitConverter.GetBytes(checksum).CopyTo(broken, length);
                File.WriteAllBytes(_path, broken);
                Read(valid.State, true);
                Assert.That(File.ReadAllBytes(Backup), Is.EqualTo(original));
            }
        }

        [Test]
        public void MalformedMetadataIsRejectedWithoutTouchingEitherCopy()
        {
            var valid = Frame(8);
            Assert.That(Save(valid), Is.True);
            byte[] good = File.ReadAllBytes(_path);
            Assert.That(Save(null), Is.False);
            Action<SiegeCheckpoint>[] breakFrame =
            {
                c => c.State = null, c => c.State = Array.Empty<byte>(),
                c => c.State = new byte[SiegeRun.MaxProgressBytes + 1],
                c => c.Speed = 0, c => c.Speed = 5, c => c.Available = -1,
                c => c.Available = SiegeBalance.RelicCount + 1, c => c.NewUnlocks = 16,
                c => c.Traits = null, c => c.Traits = new int[3], c => c.Traits[1] = -1,
                c => c.UnlockIds = null, c => c.UnlockIds = new[] { 1, 1 },
                c => c.UnlockIds = new[] { -1 }, c => c.UnlockIds = new[] { SiegeBalance.RelicCount },
                c => c.RelicCounts = null, c => c.RelicCounts = new int[1], c => c.RelicCounts[3] = -1,
                c => c.Battle = null, c => c.Battle = new byte[4097]
            };
            for (int i = 0; i < breakFrame.Length; i++)
            {
                var bad = Frame(8);
                breakFrame[i](bad);
                Assert.That(Save(bad, true), Is.False, "metadata case " + i);
            }
            Assert.That(File.ReadAllBytes(_path), Is.EqualTo(good));
            Assert.That(File.ReadAllBytes(Backup), Is.EqualTo(good));
            Assert.That(File.Exists(Temp), Is.False);
            Read(valid.State, false);
        }
    }
}
