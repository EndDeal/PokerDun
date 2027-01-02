using System;
using System.IO;
using System.Security;
using System.Threading.Tasks;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Infrastructure
{
    // Immutable-by-ownership copy. Hand the writer private arrays, never live game objects.
    public sealed class SiegeCheckpoint
    {
        public byte[] State;
        public int[] UnlockIds, Traits, RelicCounts;
        public const int MaxSpeed = 4;
        public int Available, NewUnlocks, Speed;
        public byte[] Battle = Array.Empty<byte>();
    }

    public sealed class SiegeProgressStore
    {
        private const int Version = 0x01314750;
        private const int MaxBattle = 4096;
        private const int Limit = SiegeRun.MaxProgressBytes + MaxBattle + 1024;
        private readonly string _path;
        private Task<bool> _pending;
        private bool _primaryValid, _replacing;
        public bool UsedBackup { get; private set; }
        public bool Unreadable { get; private set; }

        public SiegeProgressStore(string path) => _path = path;

        public SiegeCheckpoint Load(string json, out SiegeRun run)
        {
            WaitForWrite();
            var frame = Read(_path, json, out run);
            _primaryValid = frame != null;
            _replacing = false;
            if (!_primaryValid) frame = Read(_path + ".bak", json, out run);
            UsedBackup = !_primaryValid && frame != null;
            Unreadable = frame == null && (File.Exists(_path) || File.Exists(_path + ".bak"));
            return frame;
        }

        // Snapshot encoding happens on the caller. Only ordered, already encoded writes touch disk.
        public Task<bool> SaveAsync(SiegeCheckpoint frame, bool newGame = false)
        {
            var bytes = Encode(frame);
            if (bytes == null) return Task.FromResult(false);
            return _pending = _pending == null || _pending.IsCompleted
                ? Task.Run(() => Write(bytes, newGame))
                : _pending.ContinueWith(_ => Write(bytes, newGame), TaskScheduler.Default);
        }

        private void WaitForWrite()
        {
            _pending?.GetAwaiter().GetResult();
            _pending = null;
        }

        // A scarce reward is a checkpoint boundary. Commit synchronously before exposing
        // the result to input, and never roll back the allowance via the previous backup.
        public bool CommitReward(SiegeCheckpoint frame)
        {
            WaitForWrite();
            var bytes = Encode(frame);
            return bytes != null && Write(bytes, true, true);
        }

        // Called before the history is settled. A late asynchronous save cannot revive this slot.
        public bool Clear()
        {
            WaitForWrite();
            try
            {
                File.Delete(_path + ".bak");
                File.Delete(_path);
                UsedBackup = Unreadable = _primaryValid = false;
                return true;
            }
            catch (Exception e) when (StorageError(e)) { return false; }
        }

        private bool Write(byte[] data, bool newGame, bool reward = false)
        {
            string temp = _path + ".tmp", backup = _path + ".bak";
            bool committed = false;
            // If disk access fails, the next successful command still starts a new backup chain.
            _replacing |= newGame;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path)));
                using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    output.Write(data, 0, data.Length);
                    output.Flush(true);
                }
                // Keep the old primary usable until the atomic replacement. A backup recovered
                // from a damaged primary is the sole good copy and must survive a failed write.
                if (reward && _primaryValid) File.Delete(backup);
                // Never back up a damaged primary or the game explicitly replaced by the player.
                SiegeSaveFile.Commit(temp, _path, _primaryValid && !_replacing ? backup : null, File.Replace);
                _primaryValid = true;
                committed = true;
                if (_replacing || !File.Exists(backup))
                {
                    File.Copy(_path, temp);
                    SiegeSaveFile.Commit(temp, backup, null, File.Replace);
                }
                _replacing = false;
                return true;
            }
            catch (Exception e) when (StorageError(e))
            {
                // The primary commit is final. Keep _replacing set to repair a failed mirror
                // on the next save rather than granting twice after a backup-only error.
                return reward && committed;
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch (Exception e) when (StorageError(e)) { }
            }
        }

        private static bool StorageError(Exception e) =>
            e is IOException or UnauthorizedAccessException or SecurityException or NotSupportedException or ArgumentException;

        private static uint Check(byte[] data, int length)
        {
            uint value = 2166136261;
            for (int i = 0; i < length; i++) value = unchecked((value ^ data[i]) * 16777619);
            return value;
        }

        private static bool Valid(SiegeCheckpoint c)
        {
            if (c?.State == null || c.State.Length == 0 || c.State.Length > SiegeRun.MaxProgressBytes ||
                c.Speed is < 1 or > SiegeCheckpoint.MaxSpeed || c.NewUnlocks is < 0 or > 15 || c.Available is < 0 or > SiegeBalance.RelicCount ||
                c.UnlockIds == null || c.UnlockIds.Length > SiegeBalance.RelicCount ||
                c.Traits?.Length != 4 || c.RelicCounts?.Length != SiegeBalance.RelicCount ||
                c.Battle == null || c.Battle.Length > MaxBattle) return false;
            ulong seen = 0;
            foreach (int id in c.UnlockIds)
            {
                if ((uint)id >= SiegeBalance.RelicCount || (seen & (1UL << id)) != 0) return false;
                seen |= 1UL << id;
            }
            foreach (int value in c.Traits) if (value < 0) return false;
            foreach (int value in c.RelicCounts) if (value < 0) return false;
            return true;
        }

        private static byte[] Encode(SiegeCheckpoint c)
        {
            if (!Valid(c)) return null;
            using var stream = new MemoryStream(c.State.Length + c.Battle.Length + 600);
            using var w = new BinaryWriter(stream);
            w.Write(Version);
            w.Write(c.Speed);
            w.Write(c.Available);
            w.Write(c.NewUnlocks);
            w.Write(c.UnlockIds.Length);
            foreach (int value in c.UnlockIds) w.Write(value);
            foreach (int value in c.Traits) w.Write(value);
            foreach (int value in c.RelicCounts) w.Write(value);
            w.Write(c.Battle.Length);
            w.Write(c.Battle);
            w.Write(c.State);
            w.Write(Check(stream.GetBuffer(), (int)stream.Length));
            return stream.ToArray();
        }

        private static SiegeCheckpoint Read(string path, string json, out SiegeRun run)
        {
            run = null;
            try
            {
                if (!File.Exists(path)) return null;
                using var file = File.OpenRead(path);
                if (file.Length < 32 || file.Length > Limit) return null;
                using var r = new BinaryReader(file);
                byte[] bytes = r.ReadBytes((int)file.Length);
                int length = bytes.Length - 4;
                if (length < 28 || Check(bytes, length) != BitConverter.ToUInt32(bytes, length)) return null;
                using var data = new MemoryStream(bytes, 0, length, false);
                using var reader = new BinaryReader(data);
                if (reader.ReadInt32() != Version) return null;
                var c = new SiegeCheckpoint { Speed = reader.ReadInt32(), Available = reader.ReadInt32(),
                    NewUnlocks = reader.ReadInt32() };
                int count = reader.ReadInt32();
                if ((uint)count > SiegeBalance.RelicCount) return null;
                int[] Values(int n)
                {
                    var result = new int[n];
                    for (int i = 0; i < n; i++) result[i] = reader.ReadInt32();
                    return result;
                }
                c.UnlockIds = Values(count);
                c.Traits = Values(4);
                c.RelicCounts = Values(SiegeBalance.RelicCount);
                int replay = reader.ReadInt32();
                if ((uint)replay > MaxBattle) return null;
                c.Battle = reader.ReadBytes(replay);
                c.State = reader.ReadBytes((int)(data.Length - data.Position));
                if (!Valid(c) || !SiegeRun.TryRestoreProgress(json, c.State, out run)) return null;
                return c;
            }
            catch (Exception e) when (StorageError(e)) { return null; }
        }
    }
}
