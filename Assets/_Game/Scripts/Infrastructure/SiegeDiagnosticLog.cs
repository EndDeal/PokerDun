using System;
using System.IO;
using System.Security;
using System.Text;

namespace PokerDungeon.Infrastructure
{
    // Two bounded, session-local text files. No shared stream or dependency on progress saves.
    public sealed class SiegeDiagnosticLog
    {
        private const int Limit = 32768;
        private readonly string _path, _previous;
        private long _length;
        public bool Available { get; private set; }
        // A full disk can prevent writes while the last session is still readable.
        public bool CanReport => File.Exists(_previous) || File.Exists(_path);

        public SiegeDiagnosticLog(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return;
            try
            {
                _path = Path.Combine(folder, "SiegeDiagnostic.log");
                _previous = _path + ".previous";
                Directory.CreateDirectory(folder);
                Rotate();
                Available = true;
            }
            catch (Exception ex) when (StorageFailure(ex)) { Available = false; }
        }

        private void Rotate()
        {
            // An interrupted first append can leave an empty file beside the only useful log.
            if (File.Exists(_path) && new FileInfo(_path).Length > 0)
            {
                if (File.Exists(_previous)) File.Delete(_previous);
                File.Move(_path, _previous);
            }
            _length = 0;
        }

        public void Write(string entry)
        {
            if (!Available || string.IsNullOrEmpty(entry)) return;
            try
            {
                if (entry.Length > 384) entry = entry.Substring(0, 384);
                string line = DateTime.UtcNow.ToString("HH:mm:ss.fff") + " " +
                    entry.Replace('\n', ' ').Replace('\r', ' ') + "\n";
                int bytes = Encoding.UTF8.GetByteCount(line);
                if (_length + bytes > Limit) Rotate();
                File.AppendAllText(_path, line);
                _length += bytes;
            }
            catch (Exception ex) when (StorageFailure(ex)) { Available = false; }
        }

        // Read only a bounded tail even if the file has been replaced outside the game.
        private static string Tail(string path)
        {
            try
            {
                if (!File.Exists(path)) return "";
                using var stream = File.OpenRead(path);
                if (stream.Length > Limit) stream.Seek(-Limit, SeekOrigin.End);
                using var reader = new StreamReader(stream);
                if (stream.Position > 0) reader.ReadLine();
                return reader.ReadToEnd();
            }
            catch (Exception ex) when (StorageFailure(ex)) { return ""; }
        }

        public string Report()
        {
            string previous = Tail(_previous), current = Tail(_path);
            if (previous.Length > 0 && previous[previous.Length - 1] != '\n' && current.Length > 0)
                return previous + "\n" + current;
            return previous + current;
        }

        private static bool StorageFailure(Exception ex) => ex is IOException || ex is SecurityException ||
            ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException;
    }

    // Sample foreground Update intervals only. A gap indicates elapsed time, not its cause.
    public sealed class SiegeDiagnosticTiming
    {
        private const double GapSeconds = 1, CooldownSeconds = 10;
        private double _lastUpdate = -1, _nextGap, _nextWarning;
        private bool _paused, _blurred;
        public int PendingGaps { get; private set; }
        public double PeakGap { get; private set; }
        public int ReportedGaps { get; private set; }

        public void ObserveLifecycle(string action)
        {
            switch (action)
            {
                case "blur": _blurred = true; break;
                case "focus": _blurred = false; break;
                case "pause": _paused = true; break;
                case "resume": _paused = false; break;
                // CheckProgress is not polled while the manual recovery panel is open.
                case "fallback": break;
                default: return;
            }
            // Android can deliver focus and pause in either order, with no Update between.
            _lastUpdate = -1;
        }

        public bool TryFrameGap(double now, out double seconds)
        {
            seconds = 0;
            if (_paused || _blurred) return false;
            double previous = _lastUpdate;
            _lastUpdate = now;
            if (previous < 0) return false;
            double interval = now - previous;
            if (interval >= GapSeconds)
            {
                PendingGaps++;
                PeakGap = Math.Max(PeakGap, interval);
            }
            // Report the first gap immediately. Count subsequent gaps even during the
            // cooldown and emit the peak on the next eligible frame, including a fast one.
            if (PendingGaps == 0 || now < _nextGap) return false;
            _nextGap = now + CooldownSeconds;
            ReportedGaps = PendingGaps;
            seconds = PeakGap;
            ResetPendingGaps();
            return true;
        }

        public void ResetPendingGaps()
        {
            PendingGaps = 0;
            PeakGap = 0;
        }

        public bool TryMemoryWarning(double now)
        {
            if (now < _nextWarning) return false;
            _nextWarning = now + CooldownSeconds;
            return true;
        }
    }

    // Only retain fixed game commands. Never copy arbitrary label text or a touch coordinate.
    public static class SiegeDiagnosticAction
    {
        public static string Code(string name) => name switch
        {
            "이어하기" => "continue",
            "저장하고 타이틀로" or "저장 실패 · 다시 시도" => "save-title",
            "새로 시작" => "replace",
            "전투 시작" => "fight",
            "일시정지" or "정지" => "pause-battle",
            "계속" => "continue-button",
            "지나가기" => "skip-market",
            "이번 라운드 부활  1/1" or "이번 라운드 부활" => "revive",
            "패배 확정" => "accept-loss",
            "다시 뽑기" => "reroll",
            "무료 다시 뽑기" or "보상 다시 뽑기" => "free-reroll",
            "무료 물약 선택 1" or "무료 물약 선택 2" or "무료 물약 선택 3" => "free-potion",
            "물약 구매" or "물약 구매 2" or "물약 구매 3" => "buy-potion",
            "판매 확정" => "sell-potion",
            "전체 회복" => "heal",
            "♥ 야수" or "♣ 언데드" or "♦ 골렘" or "♠ 악마" => "upgrade",
            "자동 배치" => "auto-position",
            "한 번에 공개" => "reveal-all",
            "Card0" or "Card1" or "Card2" or "Card3" or "Card4" or
            "PotionSlot0" or "PotionSlot1" or "PotionSlot2" or
            "Relic0" or "Relic1" or "Relic2" => name,
            _ => null
        };
    }
}
