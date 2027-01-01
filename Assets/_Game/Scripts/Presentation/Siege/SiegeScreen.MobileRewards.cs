using System;
using PokerDungeon.Application.Siege;
using PokerDungeon.Infrastructure;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        // All five test buttons enter here. Only the current run can spend an allowance.
        // No SDK, device identifier or remote service is required.
        private bool _rewardInProgress;

        private bool ApplyMobileReward(Func<bool> grant)
        {
            if (_desktop || _rewardInProgress || _run == null || !_run.MobileRewardsEnabled ||
                _settings || _guide || _run.Phase is not ("offer" or "revive")) return false;
            _rewardInProgress = true;
            try
            {
                // Batch fixtures without a disk store can still exercise the rules.
                SiegeCheckpoint prior = null;
                if (_progressStore != null)
                {
                    FinishProgressWrite();
                    prior = CaptureCheckpoint();
                }
                bool revival = _run.CanMobileRevive;
                if (!grant()) return false;
                if (revival)
                {
                    Array.Copy(_beforeRelics, _honorRelics, _honorRelics.Length);
                    EndHonors();
                }
                if (prior != null && !_progressStore.CommitReward(CaptureCheckpoint()))
                {
                    RollBackMobileReward(prior);
                    return false;
                }
                _progressFailed = false;
                _protectUntil = Time.unscaledTime + .32f;
                TraceState(revival ? "revive-applied" : "free-offer-applied");
                return true;
            }
            finally { _rewardInProgress = false; }
        }

        private void RollBackMobileReward(SiegeCheckpoint prior)
        {
            // Reuse the normal resume path. A defeated battle must be restored to the
            // decision, including all attempted hits, in case the player accepts the loss.
            if (SiegeRun.TryRestoreProgress(_json, prior.State, out var previous))
            {
                _resumeSlot = prior;
                _savedRun = previous;
                DetachRun();
                _wired = null;
                _run = null;
                ResumeProgress();
            }
            _progressFailed = true;
            TraceState("reward-save-failed");
            Shade();
            var panel = Pic(_modal, "Panel", 800, 450, 844, 356);
            Dialog(panel, 1);
            Label(panel, "보상을 저장하지 못했어요", 422, 90, 780, 64, 36, Gold, true);
            Label(panel, "횟수는 그대로예요. 저장 공간을 확인해 주세요.", 422, 161, 804, 56, 27);
            ButtonAt(panel, "확인", 422, 259, 352, 87, Redraw);
        }

        private void ShowMobileRevive()
        {
            Shade();
            var panel = Pic(_modal, "Panel", 800, 450, 1076, 546);
            panel.name = "MobileRevive";
            Dialog(panel, 1);
            ArchiveTitle(panel, 538, 83, 918, 408);
            Label(panel, "아군 전멸", 538, 83, 402, 80, 47, "#FFABAB", true);
            Label(panel, $"{_run.Wave}라운드, 다시 싸울까요?", 538, 166, 978, 68, 38, Gold, true);
            Pic(panel, null, 538, 281, 948, 136, "#170F28");
            ArchiveRule(panel, 538, 211, 948);
            ArchiveRule(panel, 538, 351, 948);
            var battle=_run.LastBattle;
            Label(panel, battle==null ? "같은 패로 전투 직전 정비에 돌아가요." : FirstLoss(battle),
                538, 249, 920, 54, 28).name="FirstLoss";
            Label(panel, battle==null ? "아군 배치를 바꾸거나 물약을 써 보세요." : ReviewAdvice(battle),
                538, 309, 926, 53, 26, Lilac).name="RetryAdvice";
            Label(panel,"부활하면 같은 패로 전투 직전 정비에 돌아가요.",538,374,950,39,22,Gold);
            ButtonAt(panel, "패배 확정", 245, 444, 356, 108, DeclineRevive, true, White, 30);
            var revive = ButtonAt(panel, "이번 라운드 부활  1/1", 736, 444, 546, 108, AcceptRevive, true, "#401C23", 32);
            SiegeInlay.ActionFace(revive,Ink("#FFB355"),Ink("#FFE393"),Ink("#DA7332"));
            revive.Find("ActionFace").SetAsFirstSibling();
            revive.name = "이번 라운드 부활";
        }

        private void AcceptRevive()
        {
            if (_run?.CanMobileRevive != true || !ApplyMobileReward(_run.TryMobileRevive)) return;
            ResetBattleCursor();
            _paused = false;
            _clock = 0;
            _phoenixWave = 0;
            ClearEffects();
            PrepareAfterRetry();
            _seenUnits = _run.Units.Count;
            Redraw();
        }

        private void DeclineRevive()
        {
            if (_desktop || _run?.ConfirmMobileDefeat() != true) return;
            _protectUntil = Time.unscaledTime + .35f;
            if (_coach) { _coach = false; RememberLesson(true); }
            CaptureCombatProgress();
            EndHonors();
            ResetBattleCursor();
            Redraw();
        }
    }
}
