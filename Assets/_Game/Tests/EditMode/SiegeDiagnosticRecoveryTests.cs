using NUnit.Framework;
using PokerDungeon.Infrastructure;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeDiagnosticRecoveryTests
    {
        [Test]
        public void FastFrameFlushesSuppressedGapsOnceWithPeak()
        {
            var timing = new SiegeDiagnosticTiming();
            timing.TryFrameGap(0, out _);
            Assert.That(timing.TryFrameGap(1, out _), Is.True);
            Assert.That(timing.ReportedGaps, Is.EqualTo(1));
            Assert.That(timing.TryFrameGap(2.5, out _), Is.False);
            Assert.That(timing.TryFrameGap(6, out _), Is.False);
            for (int i = 1; i < 10; i++)
                Assert.That(timing.TryFrameGap(6 + i * .5, out _), Is.False);
            Assert.That(timing.TryFrameGap(11, out double peak), Is.True);
            Assert.That(peak, Is.EqualTo(3.5));
            Assert.That(timing.ReportedGaps, Is.EqualTo(2));
            Assert.That(timing.PendingGaps, Is.Zero);
            for (int i = 1; i <= 42; i++)
                Assert.That(timing.TryFrameGap(11 + i * .5, out _), Is.False);
        }

        [Test]
        public void BackgroundSummaryCanBeDrainedBeforeTheProcessStops()
        {
            var timing = new SiegeDiagnosticTiming();
            timing.TryFrameGap(1, out _);
            timing.TryFrameGap(2, out _);
            timing.TryFrameGap(5, out _);
            timing.ObserveLifecycle("pause");
            Assert.That(timing.PendingGaps, Is.EqualTo(1));
            Assert.That(timing.PeakGap, Is.EqualTo(3));
            timing.ResetPendingGaps();
            timing.ObserveLifecycle("resume");
            Assert.That(timing.TryFrameGap(400, out _), Is.False);
            Assert.That(timing.TryFrameGap(400.1, out _), Is.False);
            Assert.That(timing.PendingGaps, Is.Zero);
        }

        [Test]
        public void WaitingInManualRecoveryDoesNotCountAsFrameDelay()
        {
            var timing = new SiegeDiagnosticTiming();
            timing.TryFrameGap(5, out _);
            timing.ObserveLifecycle("fallback");
            timing.ObserveLifecycle("shown");
            Assert.That(timing.TryFrameGap(100, out _), Is.False);
            Assert.That(timing.TryFrameGap(102, out double peak), Is.True);
            Assert.That(peak, Is.EqualTo(2));
        }

        [Test]
        public void OnlyFixedGameActionsAreRetained()
        {
            Assert.That(SiegeDiagnosticAction.Code("이번 라운드 부활  1/1"), Is.EqualTo("revive"));
            Assert.That(SiegeDiagnosticAction.Code("패배 확정"), Is.EqualTo("accept-loss"));
            Assert.That(SiegeDiagnosticAction.Code("전투 시작"), Is.EqualTo("fight"));
            Assert.That(SiegeDiagnosticAction.Code("무료 물약 선택 3"), Is.EqualTo("free-potion"));
            Assert.That(SiegeDiagnosticAction.Code("Card4"), Is.EqualTo("Card4"));
            Assert.That(SiegeDiagnosticAction.Code("Card4\ntext"), Is.Null);
            Assert.That(SiegeDiagnosticAction.Code("Relic1/extra"), Is.Null);
            Assert.That(SiegeDiagnosticAction.Code(null), Is.Null);
        }
    }
}
