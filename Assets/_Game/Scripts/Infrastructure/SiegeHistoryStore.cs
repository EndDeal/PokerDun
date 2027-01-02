using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security;
using System.Xml;
using PokerDungeon.Application.Siege;

namespace PokerDungeon.Infrastructure
{
    // Separate from the discovery save. This store is called only at title load and settlement.
    public sealed class SiegeHistoryStore
    {
        private const int MaxBytes = 8 * 1024 * 1024;
        private readonly string _path;
        private readonly Action<string, string, string> _replace;
        private readonly DataContractJsonSerializer _serializer = new DataContractJsonSerializer(
            typeof(SiegeHistory), new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = 500000 });
        private long _verifiedSize;
        private DateTime _verifiedWrite;

        public SiegeHistoryStore(string path) : this(path, File.Replace) { }

        internal SiegeHistoryStore(string path, Action<string, string, string> replace)
        {
            _path = path;
            _replace = replace;
        }

        public SiegeHistory Load()
        {
            if (string.IsNullOrWhiteSpace(_path)) return new SiegeHistory();
            return TryLoad(_path) ?? TryLoad(_path + ".bak") ?? new SiegeHistory();
        }

        private SiegeHistory TryLoad(string path)
        {
            try { return Read(path, out _); }
            catch (Exception ex) when (StorageError(ex)) { return null; }
        }

        private SiegeHistory Read(string path, out bool unsupported)
        {
            unsupported = false;
            var file = new FileInfo(path);
            if (!file.Exists || file.Length <= 0 || file.Length > MaxBytes) return null;
            using var input = file.OpenRead();
            SiegeHistory history;
            try { history = (SiegeHistory)_serializer.ReadObject(input); }
            catch (Exception ex) when (ex is SerializationException || ex is XmlException ||
                                       ex is OverflowException || ex is FormatException)
            {
                return null;
            }
            if (history == null) return null;
            unsupported = history.Version > 1;
            if (!history.IsValid()) return null;
            if (path == _path) Remember(file);
            return history;
        }

        private void Remember(FileInfo file)
        {
            _verifiedSize = file.Length;
            _verifiedWrite = file.LastWriteTimeUtc;
        }

        public bool Save(SiegeHistory history)
        {
            if (string.IsNullOrWhiteSpace(_path) || history == null || !history.IsValid()) return false;
            string temp = null;
            try
            {
                var file = new FileInfo(_path);
                string backup = file.FullName + ".bak";
                // Don't deserialize up to fifty runs on every write. Revalidate any externally changed file.
                bool rotate = file.Exists && _verifiedSize > 0 && file.Length == _verifiedSize &&
                              file.LastWriteTimeUtc == _verifiedWrite;
                if (file.Exists && !rotate)
                {
                    rotate = Read(_path, out bool unsupported) != null;
                    if (unsupported) return false;
                }
                Directory.CreateDirectory(file.DirectoryName);
                temp = file.FullName + "." + Guid.NewGuid().ToString("N") + ".tmp";
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    _serializer.WriteObject(stream, history);
                    if (stream.Length > MaxBytes) return false;
                    stream.Flush(true);
                }
                SiegeSaveFile.Commit(temp, file.FullName, rotate ? backup : null, _replace);
                temp = null;
                file.Refresh();
                Remember(file);
                if (!File.Exists(backup))
                {
                    try { File.Copy(file.FullName, backup); }
                    catch (Exception ex) when (StorageError(ex)) { /* The primary is already committed. */ }
                }
                return true;
            }
            catch (Exception ex) when (StorageError(ex)) { return false; }
            finally
            {
                if (temp != null)
                {
                    try { File.Delete(temp); }
                    catch (Exception ex) when (StorageError(ex)) { }
                }
            }
        }

        private static bool StorageError(Exception ex) => ex is IOException || ex is UnauthorizedAccessException ||
            ex is SecurityException || ex is ArgumentException || ex is NotSupportedException ||
            ex is SerializationException || ex is XmlException;
    }
}
