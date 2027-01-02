using System;
using System.IO;
using NUnit.Framework;
using PokerDungeon.Infrastructure;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeDiagnosticTests
    {
        private string _dir;

        [SetUp]
        public void Setup()
        {
            _dir = Path.Combine(Path.GetTempPath(), "SiegeTrace-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void Cleanup() => Directory.Delete(_dir, true);

        [Test]
        public void RestartKeepsPreviousEventsAndLimitsTotalSize()
        {
            var first = new SiegeDiagnosticLog(_dir);
            first.Write("battle-ended wave=10 phase=offer");
            var next = new SiegeDiagnosticLog(_dir);
            next.Write("restart\nsecond");
            Assert.That(next.Report(), Does.Contain("wave=10").And.Contain("restart second"));
            string payload = new string('진', 512);
            for (int i = 0; i < 90; i++) next.Write(payload);
            next.Write("last");
            Assert.That(next.Report(), Does.EndWith("last\n").And.Not.Contain("battle-ended"));
            var files = Directory.GetFiles(_dir);
            Assert.That(files, Has.Length.EqualTo(2));
            foreach (var file in files) Assert.That(new FileInfo(file).Length, Is.LessThanOrEqualTo(32768));
        }

        [Test]
        public void StorageErrorNeverReplacesProgressOrThrows()
        {
            string file = Path.Combine(_dir, "SiegeCodex.json");
            File.WriteAllText(file, "progress");
            var journal = new SiegeDiagnosticLog(file);
            journal.Write("paused");
            Assert.That(journal.Available, Is.False);
            Assert.That(journal.Report(), Is.Empty);
            Assert.That(File.ReadAllText(file), Is.EqualTo("progress"));
        }
    }
}
