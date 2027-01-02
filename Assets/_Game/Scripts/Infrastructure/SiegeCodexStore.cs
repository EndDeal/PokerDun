using System;
using System.IO;
using System.Threading.Tasks;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security;
using System.Xml;
using PokerDungeon.Application.Siege;

namespace PokerDungeon.Infrastructure
{
    public sealed class SiegeCodexStore
    {
        private const int Version = 1;
        // Allow up to 40 species x 4 independent record holders plus lifetime totals.
        private const int MaxBytes = 64 * 1024;
        private readonly string _path;
        private readonly Action<string, string, string> _replace;

        [DataContract]
        private sealed class Record
        {
            [DataMember(IsRequired = true)] public int Version;
            [DataMember(IsRequired = true)] public string[] Units;
            [DataMember(IsRequired = true)] public int[] Relics;
            [DataMember] public int HighestDifficulty;
            [DataMember] public int[] Traits; // Absent on discovery-only saves.
            [DataMember] public SiegeCareer Career; // Absent before v28.
            [DataMember(EmitDefaultValue = false)] public SiegePersonalBests PersonalBests;
        }

        public SiegeCodexStore(string filePath) : this(filePath, File.Replace) { }

        internal SiegeCodexStore(string filePath, Action<string, string, string> replace)
        {
            _path = filePath;
            _replace = replace;
        }

        public SiegeCodex Load()
        {
            if (string.IsNullOrWhiteSpace(_path)) return new SiegeCodex();
            return TryLoad(_path) ?? TryLoad(_path + ".bak") ?? new SiegeCodex();
        }

        private static SiegeCodex TryLoad(string path)
        {
            try { return Read(path, out _); }
            catch (Exception ex) when (StorageError(ex)) { return null; }
        }

        private static SiegeCodex Read(string path, out bool unsupported)
        {
            unsupported = false;
            if (!File.Exists(path)) return null;
            using var stream = File.OpenRead(path);
            if (stream.Length == 0 || stream.Length > MaxBytes) return null;
            Record record;
            try
            {
                var serializer = new DataContractJsonSerializer(typeof(Record));
                record = (Record)serializer.ReadObject(stream);
            }
            catch (Exception ex) when (ex is SerializationException || ex is XmlException ||
                                       ex is FormatException || ex is OverflowException)
            {
                return null;
            }
            if (record == null) return null;
            unsupported = record.Version > Version;
            if (record.Version != Version || record.Units == null || record.Relics == null) return null;

            // A bad entry invalidates the snapshot. Never publish a partially loaded collection.
            var book = new SiegeCodex();
            foreach (var key in record.Units)
                if (!book.DiscoverUnit(key)) return null;
            foreach (int id in record.Relics)
                if (!book.DiscoverRelic(id)) return null;
            if (record.Traits != null)
            {
                if (record.Traits.Length != 4) return null;
                for (int clan = 0; clan < record.Traits.Length; clan++)
                {
                    if (record.Traits[clan] < 0) return null;
                    book.AddTraits(clan, record.Traits[clan]);
                }
            }
            if (record.HighestDifficulty < 0 || record.HighestDifficulty > 12) return null;
            if (record.Career != null && !book.RestoreCareer(record.Career)) return null;
            if (record.PersonalBests != null && !book.RestorePersonalBests(record.PersonalBests)) return null;
            for (int d = 0; d < record.HighestDifficulty; d++) book.CompleteDifficulty(d);
            return book;
        }

        private Task<bool> _lastSave;

        // Capture the mutable book on the game thread. Only private arrays and file I/O
        // cross the thread boundary. Queue snapshots in discovery order for this store.
        private static Record Snapshot(SiegeCodex book) => new Record
        {
            Version = Version,
            Units = book.CopyUnitKeys(),
            HighestDifficulty = book.HighestDifficulty,
            Relics = book.CopyRelicIds(),
            Career = book.Career,
            PersonalBests = book.PersonalBests,
            Traits = new[] { book.TraitTotal(0), book.TraitTotal(1), book.TraitTotal(2), book.TraitTotal(3) }
        };

        public Task<bool> SaveAsync(SiegeCodex book)
        {
            if (book == null || string.IsNullOrWhiteSpace(_path)) return Task.FromResult(false);
            var record = Snapshot(book);
            _lastSave = _lastSave == null || _lastSave.IsCompleted
                ? Task.Run(() => Write(record))
                : _lastSave.ContinueWith(_ => Write(record), TaskScheduler.Default);
            return _lastSave;
        }

        public bool Save(SiegeCodex book)
        {
            if (book == null || string.IsNullOrWhiteSpace(_path)) return false;
            // A failed queued write must not poison the synchronous retry of a newer snapshot.
            var pending = _lastSave;
            if (pending != null)
            {
                try { pending.GetAwaiter().GetResult(); }
                catch (Exception) when (pending.IsFaulted || pending.IsCanceled) { /* Retry below. */ }
                _lastSave = null;
            }
            return Write(Snapshot(book));
        }

        private bool Write(Record record)
        {
            string temp = null;
            try
            {
                string path = Path.GetFullPath(_path);
                string backup = path + ".bak";
                var previous = Read(path, out bool unsupported);
                if (unsupported) return false;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    new DataContractJsonSerializer(typeof(Record)).WriteObject(stream, record);
                    if (stream.Length > MaxBytes) return false;
                    stream.Flush(true);
                }

                // Never rotate a broken primary over the last readable backup.
                SiegeSaveFile.Commit(temp, path, previous == null ? null : backup, _replace);
                temp = null;
                // Keep the first discovery recoverable even before the next successful save.
                if (!File.Exists(backup))
                {
                    try { File.Copy(path, backup); }
                    catch (Exception ex) when (StorageError(ex)) { /* Primary already committed. */ }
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

        private static bool StorageError(Exception ex) =>
            ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException ||
            ex is ArgumentException || ex is NotSupportedException || ex is SerializationException;
    }
}
