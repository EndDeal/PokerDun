using System;
using PokerDungeon.Application.Siege;
using PokerDungeon.Infrastructure;
using UnityEngine;
using App = UnityEngine.Application;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private SiegeDiagnosticLog _diagnostics;
        private SiegeDiagnosticTiming _diagnosticTiming;
        private SiegeRun _battleOnScreen;
        private string _lastExit = "기록 없음", _lastScene = "기록 없음";
        private bool _diagnosticPage;
        private float _nextErrorLog, _nextBattleLog;
        private string _lastCommand = "-", _queuedPhase;
        private int _queuedWave, _queuedStep;
        private System.Threading.Tasks.Task<bool> _tracedWrite;

        private void StartDiagnostics()
        {
            if (App.platform != RuntimePlatform.Android || App.isBatchMode) return;
            _diagnostics = new SiegeDiagnosticLog(App.persistentDataPath);
            _diagnosticTiming = new SiegeDiagnosticTiming();
            string build = App.version;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var packages = activity.Call<AndroidJavaObject>("getPackageManager");
                using var info = packages.Call<AndroidJavaObject>("getPackageInfo", App.identifier, 0);
                build += "/" + info.Get<int>("versionCode");
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                if (version.GetStatic<int>("SDK_INT") < 30) _lastExit = "Android 11 이상에서 제공";
                else
                {
                    using var manager = activity.Call<AndroidJavaObject>("getSystemService", "activity");
                    using var exits = manager.Call<AndroidJavaObject>("getHistoricalProcessExitReasons", App.identifier, 0, 1);
                    if (exits.Call<int>("size") > 0)
                    {
                        using var exit = exits.Call<AndroidJavaObject>("get", 0);
                        int reason = exit.Call<int>("getReason"), status = exit.Call<int>("getStatus");
                        var time = DateTimeOffset.FromUnixTimeMilliseconds(exit.Call<long>("getTimestamp"));
                        string label = reason switch
                        {
                            2 => "신호로 종료", 3 => "메모리 부족", 4 => "앱 오류", 5 => "네이티브 오류",
                            6 => "응답 없음", 10 => "사용자 요청", 16 => "앱 업데이트", _ => "기타"
                        };
                        _lastExit = $"{time.LocalDateTime:MM/dd HH:mm}  {label} ({reason}/{status})";
                    }
                }
            }
            catch (Exception ex) { _lastExit = "조회 실패 " + ex.GetType().Name; }
#endif
            _diagnostics.Write($"start {DateTime.UtcNow:yyyy-MM-dd} UTC build={build} unity={App.unityVersion} exit={_lastExit} " +
                $"{SystemInfo.deviceModel} {SystemInfo.operatingSystem} {SystemInfo.processorType} " +
                $"ram={SystemInfo.systemMemorySize} gpu={SystemInfo.graphicsDeviceType}");
            App.logMessageReceived += RecordError;
            App.lowMemory += MemoryWarning;
        }

        private void StopDiagnostics()
        {
            App.logMessageReceived -= RecordError;
            App.lowMemory -= MemoryWarning;
            TraceState("destroy");
            _diagnostics = null;
            _diagnosticTiming = null;
        }

        private void MemoryWarning()
        {
            if (_diagnostics?.Available == true && _diagnosticTiming.TryMemoryWarning(Time.realtimeSinceStartupAsDouble))
                TraceState("low-memory");
        }

        private void RecordError(string message, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            if (Time.unscaledTime < _nextErrorLog) return;
            _nextErrorLog = Time.unscaledTime + 2;
            // Keep a game method name only. Exception text and file paths can contain private data.
            int start = stack?.IndexOf("PokerDungeon.", StringComparison.Ordinal) ?? -1;
            int end = start < 0 ? -1 : stack.IndexOfAny(new[] { '(', ' ', '\n', '\r' }, start);
            string method = end > start ? stack.Substring(start, Math.Min(end - start, 100)) : "";
            int colon = message?.IndexOf(':') ?? -1;
            string kind = colon > 0 && colon < 80 && message.Substring(0,colon).EndsWith("Exception",StringComparison.Ordinal)
                ? message.Substring(0,colon) : type.ToString();
            TraceState(kind+" "+method);
        }

        private void TraceCompletedAction(string name)
        {
            if (_diagnostics?.Available != true) return;
            string code = SiegeDiagnosticAction.Code(name);
            if (code == null) return;
            _lastCommand = code;
            // A returned callback is not proof that a purchase or a write succeeded.
            // The next completion line includes this code when a save is outstanding.
            if (_progressWrite == null)
                _diagnostics.Write($"action-returned {code} wave={_run?.Wave} phase={_run?.Phase}");
        }

        private void TraceProgressQueued()
        {
            if (_diagnostics?.Available != true || _run == null) return;
            _tracedWrite = _progressWrite;
            _queuedWave = _run.Wave;
            _queuedPhase = _run.Phase;
            _queuedStep = _queuedPhase is "battle" or "revive" ? _savedStep : 0;
        }

        private void TraceProgressResult(System.Threading.Tasks.Task<bool> write, string failure)
        {
            if (_diagnostics?.Available != true) return;
            // The live wave may already have advanced. Only label the matching snapshot.
            string result = failure == null ? "progress-ok" : "progress-failed";
            string reason = failure == null ? "" : " reason=" + failure;
            if (_tracedWrite == write)
            {
                _tracedWrite = null;
                _diagnostics.Write($"{result} wave={_queuedWave} phase={_queuedPhase} step={_queuedStep} last={_lastCommand}{reason}");
            }
            else
                _diagnostics.Write($"{result} observed-wave={_run?.Wave} observed-phase={_run?.Phase} last={_lastCommand}{reason}");
        }

        private string ResumeLocation()
        {
            if (!HasResume) return _progressStore?.Unreadable == true ? "unreadable" : "none";
            var cursor = _resumeSlot.Battle;
            string phase = HasReviveMarker(cursor) ? "revive" : cursor.Length > 0 ? "battle" : _savedRun.Phase;
            string source = _progressStore?.UsedBackup == true ? "backup" : "primary";
            return $"{source}/{_savedRun.Wave}/{phase}";
        }

        // Measure synchronous work separately from the gap between foreground frames.
        private void TraceSlowOperation(string operation,double started)
        {
            if (_diagnostics?.Available!=true) return;
            double elapsed=Time.realtimeSinceStartupAsDouble-started;
            if (elapsed>=.1) TraceState($"slow-{operation} ms={elapsed*1000:0}");
        }

        private void TraceState(string action)
        {
            if (_diagnostics?.Available != true) return;
            _diagnosticTiming.ObserveLifecycle(action);
            if (_diagnosticTiming.PendingGaps > 0 && (action is "pause" or "blur" or "destroy" or "fallback"))
            {
                action += $" gaps={_diagnosticTiming.PendingGaps} peak-ms={_diagnosticTiming.PeakGap * 1000:0}";
                _diagnosticTiming.ResetPendingGaps();
            }
            if (action == "continued" && _rewardInProgress) action = "reward-rollback";
            if (action.StartsWith("tap ", StringComparison.Ordinal))
                action = "tap " + (SiegeDiagnosticAction.Code(action.Substring(4)) ?? "other");
            if (action.StartsWith("cancel ", StringComparison.Ordinal))
                action = "cancel " + (SiegeDiagnosticAction.Code(action.Substring(7)) ?? "other");
            int step = _run?.Phase is "battle" or "revive" ? _run.BattleSteps : 0;
            string state = _run == null ? "title slot=" + ResumeLocation() :
                $"wave={_run.Wave} phase={_run.Phase} market={_run.IsMarket} time={_clock:0.0} " +
                $"level={_run.Difficulty} practice={Practice} survivors={_run.Survivors} mana={_run.Mana} units={_run.Units.Count} step={step}";
            string progress = _progressWrite != null ? "pending" : _progressFailed ? "failed" : "idle";
            _diagnostics.Write($"{action} {state} pause={_paused} settings={_settings} guide={_guide} " +
                $"turn={_turnSlot} recovery={_screenRecovery} save={_saveFailed}/{_historyFailed} progress={progress} last={_lastCommand}");
        }

        private void Presented()
        {
            _battleOnScreen = _run?.Phase == "battle" ? _run : null;
            if (_diagnostics == null) return;
            if (_run == null) _lastScene = "타이틀";
            else
            {
                string phase = _run.Phase switch
                {
                    "draw" => "패 공개", "prepare" => "정비", "battle" => "전투",
                    "offer" => _run.IsMarket ? "상점" : "유물 선택", "revive" => "부활 선택",
                    "won" => "승리", "lost" => "패배", _ => "진행 중"
                };
                _lastScene = $"{_run.Wave}라운드  {phase}";
            }
            _nextBattleLog = Time.unscaledTime + 10;
            TraceState("shown");
        }

        private void CheckProgress()
        {
            // Measure across phase changes too, especially battle -> market. No timers or polling I/O.
            if (_diagnostics?.Available == true &&
                _diagnosticTiming.TryFrameGap(Time.realtimeSinceStartupAsDouble, out double gap))
                TraceState($"frame-gap ms={gap * 1000:0} count={_diagnosticTiming.ReportedGaps}");

            // Tick may have completed just before a presentation or save callback threw.
            // Rebuild the screen only. Never tick, settle or purchase a second time.
            if (_battleOnScreen == null || _battleOnScreen != _run) return;
            if (_run.Phase != "battle")
            {
                TraceState("repair-stale-battle");
                _battleOnScreen = null;
                Redraw();
            }
            else if (_diagnostics != null && !_paused && !_guide && !_settings && Time.unscaledTime >= _nextBattleLog)
            {
                _nextBattleLog = Time.unscaledTime + 10;
                TraceState("battle-progress");
            }
        }

        private void DiagnosticsPage()
        {
            var box = Pic(_modal,"Panel",800,450,990,536);
            box.name = "Diagnostics";
            Dialog(box,.94f);
            ArchiveTitle(box,495,65,834,222);
            Label(box,"진단 기록",495,65,810,70,36,Gold,true);
            Pic(box,null,495,193,886,142,ArchiveInk);
            Pic(box,null,316,193,2,110,"#685163");
            Label(box,"최근 앱 종료",185,157,270,54,25,Gold);
            Label(box,_lastExit,622,157,630,54,26);
            Label(box,"이번 실행",185,229,270,54,25,Gold);
            Label(box,_lastScene,622,229,630,54,26);
            ArchiveRule(box,495,286,834);
            bool available = _diagnostics?.Available == true;
            bool canCopy = _diagnostics?.CanReport == true;
            var note = Label(box, available ? "기기 정보와 진행 기록은 이 기기에만 저장됩니다" :
                canCopy ? "새 기록을 저장할 수 없습니다. 남아 있는 기록을 복사할 수 있습니다" :
                "이 기기에서는 기록을 저장할 수 없습니다",495,341,886,60,24,Lilac);
            ButtonAt(box,"기록 복사",305,437,338,91,() =>
            {
                string report = _diagnostics.Report();
                if (report.Length == 0) { note.text = "기록을 읽을 수 없습니다"; return; }
                GUIUtility.systemCopyBuffer = report;
                note.text = "진단 기록을 복사했습니다";
            },canCopy,Gold,27);
            ButtonAt(box,"돌아가기",685,437,338,91,CloseDiagnostics,true,White,27);
        }

        private void CloseDiagnostics() { _diagnosticPage = false; Redraw(); }
    }
}
