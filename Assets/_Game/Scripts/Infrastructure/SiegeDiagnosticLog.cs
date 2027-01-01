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

        public void ObserveLifecycle(string action)
        {
            switch (action)
            {
                case "blur": _blurred = true; break;
                case "focus": _blurred = false; break;
                case "pause": _paused = true; break;
                case "resume": _paused = false; break;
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
            if (previous < 0 || now - previous < GapSeconds || now < _nextGap) return false;
            _nextGap = now + CooldownSeconds;
            seconds = now - previous;
            return true;
        }

        public bool TryMemoryWarning(double now)
        {
            if (now < _nextWarning) return false;
            _nextWarning = now + CooldownSeconds;
            return true;
        }
    }
}
