using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        // Keep references in summon order even after a casualty leaves the field.
        // Per-hit bookkeeping only updates counters. Allocate the report once at settlement.
        private readonly List<SiegeUnit> _participants = new List<SiegeUnit>(128);
        public IReadOnlyList<SiegeUnit> Participants => _participants;
        private int _potionDamage;
        private bool _recorded;

        internal SiegeRecord Settle(DateTime ended, int titleId, int backId)
        {
            if (IsPractice || _recorded || Phase is not ("won" or "lost")) return null;
            var fighters = new SiegeFighterRecord[_participants.Count];
            for (int i = 0; i < fighters.Length; ++i)
                fighters[i] = new SiegeFighterRecord(_participants[i]);
            var record = new SiegeRecord(this, ended, _relics.ToArray(), fighters, _potionDamage, titleId, backId);
            _recorded = true;
            _participants.Clear();
            return record;
        }
    }

    [DataContract]
    public sealed class SiegeFighterRecord
    {
        [DataMember(IsRequired = true)] public int Id { get; private set; }
        [DataMember(IsRequired = true)] public string Key { get; private set; }
        [DataMember(IsRequired = true)] public int Wave { get; private set; }
        [DataMember(IsRequired = true)] public int Dealt { get; private set; }
        [DataMember(IsRequired = true)] public int Taken { get; private set; }
        [DataMember(IsRequired = true)] public int Blocked { get; private set; }
        [DataMember(IsRequired = true)] public int Kills { get; private set; }

        internal SiegeFighterRecord(SiegeUnit unit)
        {
            Id = unit.Id;
            Key = unit.Key;
            Wave = unit.SummonedAt;
            Dealt = unit.Dealt;
            Taken = unit.Taken;
            Blocked = unit.Blocked;
            Kills = unit.Kills;
        }

        internal bool Valid => Id > 0 && Key?.Length == 2 && SiegeHand.Clans.IndexOf(Key[0]) >= 0 &&
            Key[1] >= '0' && Key[1] <= '9' && Wave >= 1 && Dealt >= 0 && Taken >= 0 &&
            Blocked >= 0 && Blocked <= int.MaxValue - Taken && Kills >= 0 && Kills <= Dealt;
    }

    [DataContract]
    public sealed class SiegeRecord
    {
        // Preserve the local time seen at settlement, even if the device later changes time zone.
        [DataMember(Name = "EndedTicks", IsRequired = true)] private long _endedTicks;
        public DateTime Ended => new DateTime(_endedTicks, DateTimeKind.Local);
        [DataMember(IsRequired = true)] public int Difficulty { get; private set; }
        [DataMember(IsRequired = true)] public bool Won { get; private set; }
        [DataMember(IsRequired = true)] public int Wave { get; private set; }
        // Older records did not track survivors. Preserve that distinction when saving again.
        [DataMember(Name = "CastleHp", EmitDefaultValue = false)] private int? _legacyCastle;
        [DataMember(Name = "Survivors", EmitDefaultValue = false)] private int? _survivors;
        public int Survivors => _survivors ?? -1;
        [DataMember(IsRequired = true)] public int PotionDamage { get; private set; }
        [DataMember(IsRequired = true)] public int[] Relics { get; private set; }
        [DataMember(IsRequired = true)] public SiegeFighterRecord[] Fighters { get; private set; }
        [DataMember(EmitDefaultValue = false)] public SiegeBattleReview LastBattle { get; private set; }
        // Missing and unequipped both read as -1. Zero is a real cosmetic.
        [DataMember(Name = "TitleId", EmitDefaultValue = false)] private int? _titleId;
        [DataMember(Name = "BackId", EmitDefaultValue = false)] private int? _backId;
        public int TitleId => _titleId ?? -1;
        public int BackId => _backId ?? -1;

        internal SiegeRecord(SiegeRun run, DateTime ended, int[] relics, SiegeFighterRecord[] fighters,
            int potionDamage, int titleId, int backId)
        {
            _endedTicks = (ended.Kind == DateTimeKind.Utc ? ended.ToLocalTime() : ended).Ticks;
            Difficulty = run.Difficulty;
            Won = run.Phase == "won";
            Wave = run.Wave;
            _survivors = run.Survivors;
            PotionDamage = potionDamage;
            Relics = relics;
            Fighters = fighters;
            LastBattle = run.LastBattle;
            if (titleId >= 0) _titleId = titleId;
            if (backId >= 0) _backId = backId;
        }

        internal bool IsValid()
        {
            if (TitleId is < -1 or > 11 || BackId is < -1 or > 11 ||
                LastBattle != null && !LastBattle.IsValid(Wave, Won)) return false;
            if (_endedTicks < 0 || _endedTicks > DateTime.MaxValue.Ticks || Difficulty < 0 || Difficulty > 12 ||
                Wave < 1 || Wave > 50 || PotionDamage < 0 || Won && Wave != 50 ||
                Relics == null || Relics.Length > 16 || Fighters == null || Fighters.Length > 4096) return false;
            if (_survivors.HasValue == _legacyCastle.HasValue ||
                _legacyCastle < 0 || Won && _legacyCastle == 0 ||
                _survivors < 0 || _survivors > Fighters.Length || Won && _survivors == 0) return false;
            ulong seen = 0;
            foreach (int id in Relics)
            {
                if ((uint)id >= SiegeBalance.RelicCount || (seen & (1UL << id)) != 0) return false;
                seen |= 1UL << id;
            }
            int previous = 0;
            foreach (var unit in Fighters)
            {
                if (unit == null || !unit.Valid || unit.Wave > Wave || unit.Id <= previous) return false;
                previous = unit.Id;
            }
            return true;
        }
    }

    [DataContract]
    public sealed class SiegeHistory
    {
        public const int Capacity = 50;
        [DataMember(IsRequired = true)] public int Version { get; private set; } = 1;
        [DataMember(Name = "Records", IsRequired = true)] private List<SiegeRecord> _records = new List<SiegeRecord>(Capacity);
        public IReadOnlyList<SiegeRecord> Records => _records;

        public bool Add(SiegeRun run, DateTime ended, int titleId = -1, int backId = -1)
        {
            if (titleId is < -1 or > 11 || backId is < -1 or > 11) return false;
            var record = run?.Settle(ended, titleId, backId);
            if (record == null) return false;
            if (_records.Count == Capacity) _records.RemoveAt(Capacity - 1);
            _records.Insert(0, record);
            return true;
        }

        public bool IsValid()
        {
            if (Version != 1 || _records == null || _records.Count > Capacity) return false;
            foreach (var record in _records)
                if (record == null || !record.IsValid()) return false;
            return true;
        }
    }
}
