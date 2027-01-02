using System;
using System.IO;
using NUnit.Framework;
using PokerDungeon.Infrastructure;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeMobileDiagnosticTests
    {
        [Test]
        public void ForegroundGapAndMemoryWarningHaveIndependentLimits()
        {
            var timing = new SiegeDiagnosticTiming();
            Assert.That(timing.TryFrameGap(30, out _), Is.False);
            Assert.That(timing.TryFrameGap(30.75, out _), Is.False);
            Assert.That(timing.TryMemoryWarning(31.75), Is.True);
            Assert.That(timing.TryFrameGap(31.75, out double seconds), Is.True);
            Assert.That(seconds, Is.EqualTo(1));
            for (int i = 1; i < 10; i++)
            {
                Assert.That(timing.TryMemoryWarning(31.75 + i), Is.False);
                Assert.That(timing.TryFrameGap(31.75 + i, out _), Is.False);
            }
            Assert.That(timing.TryMemoryWarning(41.75), Is.True);
            Assert.That(timing.TryFrameGap(41.75, out seconds), Is.True);
            Assert.That(seconds, Is.EqualTo(1));
        }

        [TestCase("focus", "resume")]
        [TestCase("resume", "focus")]
        public void ForegroundRequiresBothSignalsAndAFirstFrame(string first, string last)
        {
            var timing = new SiegeDiagnosticTiming();
            timing.TryFrameGap(0, out _);
            timing.ObserveLifecycle("blur");
            timing.ObserveLifecycle("pause");
            timing.ObserveLifecycle(first);
            Assert.That(timing.TryFrameGap(10, out _), Is.False);
            Assert.That(timing.TryFrameGap(20, out _), Is.False);
            timing.ObserveLifecycle(last);
            Assert.That(timing.TryFrameGap(60, out _), Is.False);
            timing.ObserveLifecycle("battle-ended");
            timing.ObserveLifecycle("shown");
            Assert.That(timing.TryFrameGap(62.5, out double seconds), Is.True);
            Assert.That(seconds, Is.EqualTo(2.5));
        }

        [TestCase("blur", "focus")]
        [TestCase("pause", "resume")]
        public void NoFramesInBackgroundDoesNotCountAsStall(string leave, string back)
        {
            var timing = new SiegeDiagnosticTiming();
            timing.TryFrameGap(1, out _);
            timing.ObserveLifecycle(leave);
            timing.ObserveLifecycle(back);
            Assert.That(timing.TryFrameGap(600, out _), Is.False);
            Assert.That(timing.TryFrameGap(601, out _), Is.True);
        }
    }

    public sealed class SiegeMobileDiagnosticStorageTests
    {
        private string _folder;
        private string Current => Path.Combine(_folder, "SiegeDiagnostic.log");

        [SetUp]
        public void CreateFolder()
        {
            _folder = Path.Combine(Path.GetTempPath(), "SiegeMobileTrace-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TearDown]
        public void RemoveFolder() => Directory.Delete(_folder, true);

        [Test]
        public void EmptyFileAfterInterruptedRestartDoesNotErasePreviousSession()
        {
            File.WriteAllText(Current + ".previous", "low-memory wave=9\n");
            File.WriteAllBytes(Current, Array.Empty<byte>());
            var log = new SiegeDiagnosticLog(_folder);
            log.Write("start");
            Assert.That(log.Report(), Does.StartWith("low-memory wave=9\n").And.EndWith("start\n"));
        }

        [Test]
        public void PartialLastLineIsSeparateFromRestart()
        {
            File.WriteAllText(Current, "battle-ended wave=10");
            var log = new SiegeDiagnosticLog(_folder);
            log.Write("start");
            Assert.That(log.Report(), Does.StartWith("battle-ended wave=10\n").And.EndWith("start\n"));
        }

        [Test]
        public void WriteFailureKeepsLastSessionAvailableToCopy()
        {
            File.WriteAllText(Current, "frame-gap ms=1800\n");
            var log = new SiegeDiagnosticLog(_folder);
            Directory.CreateDirectory(Current);
            log.Write("start");
            Assert.That(log.Available, Is.False);
            Assert.That(log.CanReport, Is.True);
            Assert.That(log.Report(), Is.EqualTo("frame-gap ms=1800\n"));
        }

        [Test]
        public void MissingStorageDoesNotEnableCopy()
        {
            var log = new SiegeDiagnosticLog(null);
            Assert.That(log.CanReport, Is.False);
            Assert.That(log.Report(), Is.Empty);
        }
    }
}
