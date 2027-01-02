using System;
using System.IO;
using System.Threading.Tasks;
using PokerDungeon.Application.Siege;
using PokerDungeon.Infrastructure;
using UnityEngine;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private SiegeProgressStore _progressStore;
        private SiegeCheckpoint _resumeSlot;
        private SiegeRun _savedRun;
        private Task<bool> _progressWrite;
        private bool _progressFailed, _replacePrompt;
        private int _replaceLevel;
        private readonly int[] _traitBaseline = new int[4];
        private bool HasResume => _resumeSlot != null && _savedRun != null;
        private bool CanSuspend => _progressStore != null && !Practice &&
            _run?.Phase is "offer" or "draw" or "prepare" or "battle" or "revive";

        private void OpenProgress(string path)
        {
            _progressStore = new SiegeProgressStore(path);
            ReadResumeSlot();
            if (_progressStore.UsedBackup) TraceState("continue-backup");
            if (_progressStore.Unreadable) TraceState("continue-unreadable");
        }

        private void InitProgress()
        {
            if (!UnityEngine.Application.isBatchMode && !string.IsNullOrEmpty(UnityEngine.Application.persistentDataPath))
                OpenProgress(Path.Combine(UnityEngine.Application.persistentDataPath, "SiegeProgress.dat"));
        }

        private void BeginProgress()
        {
            if (Practice) return;
            if (!_desktop) _run.EnableMobileRewards();
            _replacePrompt = _progressFailed = false;
            _resumeSlot = null;
            _savedRun = null;
            for (int i = 0; i < 4; i++) _traitBaseline[i] = _codex.TraitTotal(i);
            ResetBattleCursor();
            SaveProgress(true);
        }

        private SiegeCheckpoint CaptureCheckpoint()
        {
            bool battle = _run.Phase is "battle" or "revive";
            return new SiegeCheckpoint
            {
                State = battle ? _beforeBattle : _run.CaptureProgress(),
                Battle = battle ? CaptureCursor() : Array.Empty<byte>(),
                Speed = _speed,
                Available = _availableAtStart,
                NewUnlocks = _newUnlocks,
                Traits = (int[])_traitBaseline.Clone(),
                UnlockIds = _unlockIds.ToArray(),
                RelicCounts = ExportHonorRelics()
            };
        }

        private void SaveProgress(bool newGame = false)
        {
            _savedOnPause=false;
            if (!CanSuspend) return;
            try
            {
                _progressWrite = _progressStore.SaveAsync(CaptureCheckpoint(), newGame);
                TraceProgressQueued();
            }
            catch (Exception error)
            {
                // A previous successful write cannot acknowledge a failed new capture.
                FinishProgressWrite();
                _progressFailed = true;
                TraceState("continue-capture " + error.GetType().Name);
                Debug.LogWarning("[Siege] 진행 기록을 만들 수 없습니다. " + error.GetType().Name, this);
            }
        }

        private void FinishProgressWrite()
        {
            if (_progressWrite == null) return;
            var task = _progressWrite;
            _progressWrite = null;
            _progressFailed = !CompleteWrite(task, "progress");
        }

        private void FlushProgress()
        {
            if (!CanSuspend) return;
            SaveProgress();
            FinishProgressWrite();
        }

        private void EndProgress()
        {
            if (Practice || _progressStore == null) return;
            FinishProgressWrite();
            _progressFailed = !_progressStore.Clear();
            if (_progressFailed) TraceState("continue-clear-failed");
            _savedRun = null;
            _resumeSlot = null;
            ResetBattleCursor();
        }

        private void SaveButton(RectTransform box, int x, int y, int width, int height)
        {
            ButtonAt(box, _progressFailed ? "저장 실패 · 다시 시도" : "저장하고 타이틀로",
                x, y, width, height, SaveToTitle, true, _progressFailed ? "#FFACA2" : Gold, 26);
        }

        private void SaveToTitle()
        {
            if (!CanSuspend || !_settings) return;
            FlushProgress();
            if (!_progressFailed)
            {
                ReadResumeSlot();
                if (!HasResume || _progressStore.UsedBackup) _progressFailed = true;
            }
            if (_progressFailed) { Redraw(); return; }
            TraceState("save-title");
            _diagnosticPage = false;
            _protectUntil = Time.unscaledTime + .25f;
            ReturnToTitle();
        }

        private void ResumeProgress()
        {
            if (!HasResume || _run != null || _replacePrompt) return;
            double started = Time.realtimeSinceStartupAsDouble;
            var frame = _resumeSlot;
            _run = _savedRun;
            ClearEventDisplay();
            if (!_desktop) _run.EnableMobileRewards();
            _difficulty = _run.Difficulty;
            _retryOpening = null;
            _coach = !_learned;
            _unlockedDifficulty = _practiced = _practiceSold = _practiceDrank = false;
            _paused = _settings = _confirmQuit = _guide = _turnAfterPurchase = false;
            _speed = frame.Speed;
            _clock = _nextLabel = _battleStart = _phoenixWave = 0;
            _lastSpend = -1;
            _readySince = Time.unscaledTime;
            _protectUntil = _readySince + .25f;
            _nextCue.Clear();
            Array.Clear(_slotEffects, 0, _slotEffects.Length);
            Array.Clear(_waveTips, 0, _waveTips.Length);
            _newUnlocks = frame.NewUnlocks;
            _availableAtStart = frame.Available;
            _unlockRun = _run;
            _unlockPage = 0;
            _unlockSettled = false;
            _unlockIds.Clear();
            _unlockIds.AddRange(frame.UnlockIds);
            frame.Traits.CopyTo(_traitBaseline, 0);
            RestoreHonorRelics(frame.RelicCounts);
            ClearEffects();
            ResetBattleCursor();
            // Only the frozen game and the exact inputs are replayed, never GUI commands or rewards.
            if (frame.Battle.Length > 0 && !RestoreBattleCursor(frame))
            {
                _run = _savedRun = null;
                _resumeSlot = null;
                _progressFailed = true;
                TraceState("continue-invalid-battle");
                Redraw();
                return;
            }
            _savedRun = null;
            _resumeSlot = null;
            _progressFailed = false;
            _seenUnits = _run.Units.Count;
            bool prepare = _run.Phase == "prepare";
            if (prepare) DrawResume(started);
            else Redraw();
            // A backup may be a few actions older than the profile. Never award those hits twice.
            for (int i = 0; i < 4; i++) _seenTraits[i] = -1;
            CaptureCombatProgress();
            // CaptureCombatProgress already observes and queues the profile outside battle and retry.
            if (_run.Phase == "battle" || _run.RetryPending) RecordDiscoveries();
            TraceState("continued");
            if (prepare) FinishResumeTrace();
        }

        private void ConfirmReplacement(RectTransform panel)
        {
            Shade();
            var box = Pic(panel, "Panel", 800, 450, 786, 406);
            Dialog(box, .98f);
            ArchiveTitle(box, 393, 80, 634, 296);
            Label(box, "새 게임 시작", 393, 80, 655, 65, 36, Gold, true);
            Label(box, SavedDescription(), 393, 157, 694, 56, 29, White, true);
            Label(box, "지금 판을 지우고 새로 시작할까요?", 393, 214, 705, 55, 26, Lilac);
            ButtonAt(box, "취소", 224, 312, 285, 98, CancelReplacement, true, White);
            ButtonAt(box, "새로 시작", 562, 312, 285, 98, () =>
            {
                if (!_replacePrompt || !HasResume) return;
                _replacePrompt = false;
                LaunchDifficulty(_replaceLevel);
            }, true, "#FFBC87");
        }

        private void CancelReplacement()
        {
            _replacePrompt = false;
            _protectUntil = Time.unscaledTime + .18f;
            Redraw();
        }

        private string SavedDescription()
        {
            string phase = HasReviveMarker(_resumeSlot.Battle) ? "부활 선택" :
                _resumeSlot.Battle.Length > 0 ? "전투" : _savedRun.Phase switch
            {
                "offer" => _savedRun.IsMarket ? "보부상" : _savedRun.EliteReward ? "보상 선택" : "시작 유물",
                "draw" => "카드 공개", _ => "정비"
            };
            return $"{DifficultyName(_savedRun.Difficulty)}   {_savedRun.Wave}라운드   {phase}";
        }

        private void ContinueMenu(RectTransform title, int y, int h, int step)
        {
            var resume = ButtonAt(title, "이어하기", 800, y, 510, h + 10, ResumeProgress, true, Gold, 31);
            var label = resume.GetComponentInChildren<TMPro.TextMeshProUGUI>();
            label.rectTransform.anchoredPosition = new Vector2(0, 16);
            label.rectTransform.sizeDelta = new Vector2(454, 42);
            Label(resume, SavedDescription(), 255, (h + 10) * .5f + 20, 476, 36, 25, "#28151A").name="ResumeDetails";
            ButtonAt(title, "새 게임", 669, y + step + 5, 248, h, StartFromTitle, true, White, 26);
            ButtonAt(title, "연습 전투", 931, y + step + 5, 248, h, StartPractice, true, White, 26);
            if (_progressStore.UsedBackup)
                Label(title, "백업에서 복구했어요.", 800, y + 3 * step + h, 780, 42, 22, Gold);
        }
    }
}
