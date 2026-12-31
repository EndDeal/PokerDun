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
            if (File.Exists(_path))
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
            if (!File.Exists(path)) return "";
            using var stream = File.OpenRead(path);
            if (stream.Length > Limit) stream.Seek(-Limit, SeekOrigin.End);
            using var reader = new StreamReader(stream);
            if (stream.Position > 0) reader.ReadLine();
            return reader.ReadToEnd();
        }

        public string Report()
        {
            if (!Available) return "";
            try { return Tail(_previous) + Tail(_path); }
            catch (Exception ex) when (StorageFailure(ex)) { return ""; }
        }

        private static bool StorageFailure(Exception ex) => ex is IOException || ex is SecurityException ||
            ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException;
    }
}
