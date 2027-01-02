using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        // A checkpoint is a value copy made on the game thread. No events, UI references,
        // profile totals or live collections are passed to the file writer.
        public const int MaxProgressBytes = 256 * 1024;
        private const int LegacyProgressVersion = 0x01524450; // PDR, version 1
        private const int RewardProgressVersion = 0x02524450; // v22, no opening volley
        private const int ProgressVersion = 0x03524450; // Explicit rules and optional failed-attempt review
        private const int AdventureVersion = 0x04524450; // original deal, special edit and event decisions
        private const int VeteranVersion = 0x05524450; // v28 boss rules, confirmed hands and survivor records
        private const int TacticVersion = 0x06524450; // v30, first targets from the preparation layout
        private const int OpeningVersion = 0x07524450; // v35, opening strikes scale with the victim's maximum HP
        private const string Faces = "23456789TJQKA";
        private static readonly string[] EnemyKeys =
            { "knight", "guard", "mage", "king", "raider", "bastion", "bomber", "midboss", "finalboss" };

        public bool CanSaveProgress => !IsPractice && Phase is "offer" or "draw" or "prepare";

        // Detect accidental damage before parsing any counts. This is not authentication.
        private static uint Checksum(byte[] bytes, int count)
        {
            uint hash = 2166136261;
            for (int i = 0; i < count; i++) hash = unchecked((hash ^ bytes[i]) * 16777619);
            return hash;
        }

        public byte[] CaptureProgress()
        {
            if (!CanSaveProgress) return null;
            using var stream = new MemoryStream(1024 + _participants.Count * 64);
            using var w = new BinaryWriter(stream);
            // An older campaign keeps its combat rules even if a retry now carries review data.
            bool extended = Adventures || _volleyRules || HasRetryReview;
            w.Write(PercentOpenings ? OpeningVersion : TacticsEnabled ? TacticVersion : Veterans ? VeteranVersion :
                Adventures ? AdventureVersion : extended ? ProgressVersion : RewardProgressVersion);
            w.Write(_seed);
            w.Write(Difficulty);
            w.Write(Wave);
            w.Write(Phase == "offer" ? 0 : Phase == "draw" ? 1 : 2);
            w.Write(_combat.State);
            w.Write(_nextId);
            w.Write(Mana);
            w.Write(InterestEarned);
            w.Write(_potionDamage);
            w.Write(_retained);
            w.Write(_cold);
            w.Write(_coinHands);
            w.Write((byte)_echoFace);
            w.Write(_discountUsed);
            w.Write(PhoenixUsed);
            w.Write(EliteReward);
            w.Write(CrownActive);
            w.Write(EliteStrikeState);
            for (int i = 0; i < Levels.Length; i++)
            {
                w.Write(Levels[i]);
                w.Write(_traitCounts[i]);
            }
            WriteRelics(w, Opening);
            WriteRelics(w, _market);
            w.Write(_nextMarket);
            WriteRelics(w, _relics);
            WriteRelics(w, _offer);
            w.Write(SaleSlot);
            w.Write(Rerolled);
            w.Write(BoughtRelic);
            w.Write(IsMarket ? _soldPotions : 0);
            w.Write(_reservedPotions);
            foreach (var potion in _potions) w.Write((byte)potion);
            if (Adventures) WriteAdventure(w);
            int visible = 0;
            for (int i = 0; i < _cards.Length; i++)
                if (_cards[i] != null) visible |= 1 << i;
            w.Write(visible);
            if (visible != 0)
            {
                w.Write(_raisedRank);
                w.Write(_swappedRelic);
                foreach (var card in _hand)
                    w.Write((byte)(Faces.IndexOf(card[0]) * 4 + SiegeHand.Clans.IndexOf(card[1])));
            }
            w.Write(_confirmedUnits?.Count ?? 0);
            if (_confirmedUnits != null)
                foreach (string key in _confirmedUnits) w.Write(KeyIndex(key));

            // Save each ally once, even after death. Active actors are the same objects
            // as their history entries. Enemy identities are local to the current wave.
            w.Write(_participants.Count);
            foreach (var ally in _participants)
            {
                w.Write(ally.SummonedAt);
                w.Write(ally.Dealt);
                w.Write(ally.Taken);
                w.Write(ally.Blocked);
                w.Write(ally.Kills);
                WriteFighter(w, ally);
            }
            foreach (var unit in _units)
                if (!unit.Ally) WriteFighter(w, unit);
            // Keep the original payload intact. No platform flag is persisted.
            w.Write((byte)_freeOpeningUsed);
            w.Write((byte)_freeMarketUsed);
            w.Write((byte)_freeEliteUsed);
            w.Write((byte)_freePotionUsed);
            w.Write(MobileReviveUsed);
            if (extended)
            {
                w.Write(_volleyRules);
                // Retry review is optional and extends to the end of the stream.
                if (Veterans) WriteChronicle(w);
                WriteRetryReview(w);
            }
            w.Write(Checksum(stream.GetBuffer(), (int)stream.Position));
            return stream.ToArray();
        }

        private static void WriteRelics(BinaryWriter w, IReadOnlyList<int> ids)
        {
            w.Write(ids.Count);
            for (int i = 0; i < ids.Count; i++) w.Write((byte)ids[i]);
        }

        private static byte KeyIndex(string key) => (byte)(key.Length == 2
            ? SiegeHand.Clans.IndexOf(key[0]) * 10 + key[1] - '0' : 40 + Array.IndexOf(EnemyKeys, key));

        private void WriteFighter(BinaryWriter w, SiegeUnit unit)
        {
            w.Write(unit.Id);
            w.Write(KeyIndex(unit.Key));
            w.Write(unit.SummonRelicId);
            w.Write(Math.Max(0, unit.Hp));
            if (unit.Hp <= 0)
            {
                // A fallen ally may return through the cemetery. Retain resets attack timing,
                // but the original pace and fractional damage must survive a save as well.
                if (Adventures)
                {
                    w.Write(unit.Pace);
                    w.Write(unit.Carry);
                }
                return;
            }
            w.Write(unit.MaxHp);
            w.Write(unit.Damage);
            w.Write(unit.Cooldown);
            w.Write(unit.Pace);
            w.Write(unit.Veteran);
            w.Write(unit.Carry);
            w.Write(unit.PosX);
            w.Write(unit.PosY);
            bool placed = _placements.TryGetValue(unit.Id, out var pin);
            w.Write(placed);
            if (placed)
            {
                // After an elite victory the current position and the saved formation differ.
                w.Write(pin.X);
                w.Write(pin.Y);
            }
        }

        public static bool TryRestoreProgress(string json, byte[] data, out SiegeRun run)
        {
            run = null;
            // Reject malformed envelopes before allocating a stream, parsing the balance
            // or instantiating any fighters. BinaryWriter always uses little endian.
            if (data == null || data.Length < 8 || data.Length > MaxProgressBytes) return false;
            int version = BinaryPrimitives.ReadInt32LittleEndian(data);
            if (version is not (OpeningVersion or TacticVersion or VeteranVersion or AdventureVersion or ProgressVersion or RewardProgressVersion or LegacyProgressVersion) ||
                BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(data.Length - 4)) != Checksum(data, data.Length - 4))
                return false;
            try
            {
                using var stream = new MemoryStream(data, 4, data.Length - 8, false);
                using var r = new BinaryReader(stream);
                bool tactics = version is TacticVersion or OpeningVersion;
                bool veterans = version == VeteranVersion || tactics;
                bool adventures = version == AdventureVersion || veterans;
                var restored = new SiegeRun(SiegeBalance.Parse(json), r, adventures, veterans)
                {
                    TacticsEnabled = tactics,
                    PercentOpenings = version == OpeningVersion
                };
                if (version != LegacyProgressVersion) restored.ReadRewardUsage(r);
                bool extended = version == ProgressVersion || adventures;
                restored._volleyRules = extended && Flag(r);
                restored.AssignVolley();
                if (restored.Veterans) restored.ReadChronicle(r);
                if (extended) restored.ReadRetryReview(r);
                if (stream.Position != stream.Length) return false;
                run = restored;
                return true;
            }
            catch (Exception error) when (error is InvalidDataException or IOException or ArgumentException
                or SerializationException or OverflowException or KeyNotFoundException)
            {
                return false;
            }
        }

        private void ReadRewardUsage(BinaryReader r)
        {
            _freeOpeningUsed = r.ReadByte();
            _freeMarketUsed = r.ReadByte();
            _freeEliteUsed = r.ReadByte();
            _freePotionUsed = r.ReadByte();
            MobileReviveUsed = Flag(r);
            Require(_freeOpeningUsed <= _balance.FreeOpeningLimit && _freeMarketUsed <= _balance.FreeMarketLimit &&
                _freeEliteUsed <= _balance.FreeEliteLimit && _freePotionUsed <= _balance.FreePotionLimit);
            // A current visit with neither a reroll nor a sold potion cannot account
            // for a spent allowance. Earlier visits may have spent it even after a sale.
            int visits = Wave / 5;
            Require(_freeMarketUsed <= visits - (IsMarket && !Rerolled ? 1 : 0));
            Require(_freePotionUsed <= visits - (IsMarket && !BoughtPotion ? 1 : 0));
            Require(_freeEliteUsed == 0 || Wave > 10 || Wave == 10 && EliteReward);
            Require(!MobileReviveUsed || Wave > 1 || Phase == "prepare");
        }

        private static void Require(bool valid)
        {
            if (!valid) throw new InvalidDataException("Invalid siege checkpoint");
        }

        private static int Number(BinaryReader r, int min = 0, int max = 100000000)
        {
            int n = r.ReadInt32();
            Require(n >= min && n <= max);
            return n;
        }

        private static bool Flag(BinaryReader r)
        {
            byte b = r.ReadByte();
            Require(b <= 1);
            return b == 1;
        }

        private static int[] ReadRelics(BinaryReader r, int min, int max)
        {
            var ids = new int[Number(r, min, max)];
            for (int i = 0; i < ids.Length; i++)
            {
                int id = r.ReadByte();
                Require(id < SiegeBalance.RelicCount && Array.IndexOf(ids, id, 0, i) < 0);
                ids[i] = id;
            }
            return ids;
        }

        private static string ReadKey(BinaryReader r, int limit)
        {
            int index = r.ReadByte();
            Require(index < limit);
            return index < 40 ? SiegeHand.Clans[index / 10].ToString() + (char)('0' + index % 10)
                : EnemyKeys[index - 40];
        }

        // Avoid BeginWave, Spawn, Reveal and purchase handlers. Their RNG, costs and
        // activation side effects have already been accounted for in the snapshot.
        private SiegeRun(SiegeBalance balance, BinaryReader r, bool adventures, bool veterans)
        {
            Veterans = veterans;
            _balance = balance;
            SummonSources = _summonSources.AsReadOnly();
            _seed = r.ReadInt32();
            if (adventures) PlanEncounters();
            Difficulty = Number(r, 0, balance.DifficultyLife.Length - 1);
            Wave = Number(r, 1, balance.Layouts.Length);
            Phase = Number(r, 0, 2) switch { 0 => "offer", 1 => "draw", _ => "prepare" };
            _combat = new SiegeRandom(r.ReadInt32());
            _nextId = Number(r, 1, 65535);
            Mana = Number(r);
            InterestEarned = Number(r);
            _potionDamage = Number(r);
            _retained = Number(r, 0, 4096);
            _cold = Number(r, 0, Wave);
            _coinHands = Number(r, 0, 1);
            _echoFace = (char)r.ReadByte();
            Require(_echoFace == 0 || Faces.IndexOf(_echoFace) >= 0);
            _discountUsed = Flag(r);
            PhoenixUsed = Flag(r);
            EliteReward = Flag(r);
            CrownActive = Flag(r);
            EliteStrikeState = Number(r, -1, 1);
            Require(!EliteReward || Phase == "offer" && Wave % 10 == 0 && Wave < balance.Layouts.Length);
            Require(!CrownActive || EliteReward);
            Require(EliteStrikeState == 0 || EliteReward && ElitePattern != 0);
            for (int i = 0; i < Levels.Length; i++)
            {
                Levels[i] = Number(r, 0, 1000);
                _traitCounts[i] = Number(r);
            }
            Opening = ReadRelics(r, 3, 3);
            _market = ReadRelics(r, 3, SiegeBalance.RelicCount);
            _eligibleRelics = _market.Where(id => !balance.MarketOnlyRelics.Contains(id)).OrderBy(id => id).ToArray();
            var defaults = new SiegeCodex();
            for (int i = 0; i < SiegeBalance.RelicCount; i++)
                Require(!defaults.CanOfferRelic(i, balance) || _market.Contains(i));
            Require(Opening.All(id => id != 9 && _eligibleRelics.Contains(id)));
            _nextMarket = Number(r, 0, _market.Length);
            foreach (int id in ReadRelics(r, 0, Adventures ? 18 : 16))
            {
                Require(_market.Contains(id) && CanAcquire(id));
                _relics.Add(id);
            }
            bool first = Wave == 1 && Phase == "offer";
            Require(first ? _relics.Count == 0 : _relics.Count > 0 && Opening.Contains(_relics[0]));
            Require(!PhoenixUsed || Has(39));
            int offers = Phase == "offer" ? 3 : 0;
            _offer.AddRange(ReadRelics(r, offers, offers));
            Require(Phase != "offer" || first || IsMarket || EliteReward);
            Require(!first || Opening.SequenceEqual(_offer));
            Require(_offer.All(id => IsMarket ? _market.Contains(id) : _eligibleRelics.Contains(id)));
            SaleSlot = Number(r, -1, IsMarket ? offers + ShopPotionCount - 1 : -1);
            Rerolled = Flag(r);
            BoughtRelic = Flag(r);
            Require(IsMarket || !Rerolled && !BoughtRelic);
            Require(_offer.Count(Has) == (BoughtRelic ? 1 : 0));
            _potions = new SiegePotion[balance.PotionCapacity];
            _lightningTargets = new SiegeUnit[balance.LightningTargets];
            _potionStock = PotionStock(_seed);
            if (IsMarket) StockShopPotions();
            _soldPotions = Number(r, 0, IsMarket ? (1 << ShopPotionCount) - 1 : 0);
            _reservedPotions = Number(r, 0, Phase == "prepare" ? (1 << _potions.Length) - 1 : 0);
            for (int i = 0; i < _potions.Length; i++)
            {
                int kind = r.ReadByte();
                Require(kind <= (int)(Adventures ? SiegePotion.Joker : SiegePotion.Regen) &&
                    (!IsPotionReserved(i) || kind > 0 && kind <= (int)SiegePotion.Regen));
                _potions[i] = (SiegePotion)kind;
            }
            if (Adventures) ReadAdventure(r);
            ReadHand(r);
            int confirmed = Number(r, 0, 49);
            if (confirmed > 0) _confirmedUnits = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < confirmed; i++) Require(_confirmedUnits.Add(ReadKey(r, 49)));
            ReadArmy(r);
        }

        private void ReadHand(BinaryReader r)
        {
            int mask = Number(r, 0, 31);
            Require(Phase == "draw" ? Adventures || mask < 31 : mask == (EliteReward || Phase == "prepare" ? 31 : 0));
            if (mask == 0) { Require(_specialUsed == SiegePotion.None); return; }
            _raisedRank = Flag(r);
            _swappedRelic = Number(r, -1, 47);
            Require(_swappedRelic == -1 || _swappedRelic >= 40 && Has(_swappedRelic));
            _hand = new string[5];
            for (int i = 0; i < _hand.Length; i++)
            {
                int card = r.ReadByte();
                Require(card < 52);
                _hand[i] = Faces[card / 4].ToString() + SiegeHand.Clans[card % 4];
                Require(Array.IndexOf(_hand, _hand[i]) == i);
                if ((mask & (1 << i)) != 0) _cards[i] = _hand[i];
            }
            if (Adventures) RestoreEditedHand(mask);
            RefreshHandPreview();
        }

        private void ReadArmy(BinaryReader r)
        {
            int participants = Number(r, _retained, 4096);
            // Even a fallen ally has five counters, three Int32 fields and a one-byte key.
            Require(participants <= (r.BaseStream.Length - r.BaseStream.Position) / 33);
            for (int i = 0; i < participants; i++)
            {
                int wave = Number(r, 1, Wave), dealt = Number(r), taken = Number(r);
                int blocked = Number(r), kills = Number(r, 0, dealt);
                var ally = ReadFighter(r, null);
                Require(i == 0 || ally.Id > _participants[i - 1].Id);
                ally.SummonedAt = wave;
                ally.Dealt = dealt;
                ally.Taken = taken;
                ally.Blocked = blocked;
                ally.Kills = kills;
                _participants.Add(ally);
            }
            if (EliteReward) Require(Survivors > 0);
            else
            {
                Require(Survivors == _retained + (Phase == "prepare" ? _summons.Count : 0));
                foreach (char enemy in Layout(Wave)) ReadFighter(r, SiegeBalance.EnemyKey(enemy));
                _units.Sort((a, b) => a.Id.CompareTo(b.Id));
                for (int i = 1; i < _units.Count; i++) Require(_units[i - 1].Id < _units[i].Id);
            }
        }

        private SiegeUnit ReadFighter(BinaryReader r, string enemy)
        {
            int id = Number(r, 1, _nextId);
            string key = ReadKey(r, enemy == null ? 40 : 47);
            Require(enemy == null || key == enemy);
            int source = Number(r, -1, SiegeBalance.RelicCount - 1);
            Require(source == -1 || enemy == null && Has(source));
            int hp = Number(r, enemy == null ? 0 : 1);
            if (hp == 0)
            {
                double savedPace = Adventures ? r.ReadDouble() : 1;
                double savedCarry = Adventures ? r.ReadDouble() : 0;
                Require(savedPace >= .9 && savedPace <= 1.11 && Math.Abs(savedCarry) <= .5);
                return new SiegeUnit(id, _balance[key], source, 0, savedPace, false) { Carry = savedCarry };
            }
            int max = Number(r, hp);
            double damage = r.ReadDouble(), cooldown = r.ReadDouble(), pace = r.ReadDouble();
            bool veteran = Flag(r);
            double carry = r.ReadDouble(), x = r.ReadDouble(), y = r.ReadDouble();
            Require(damage > 0 && damage <= 1000000 && cooldown >= 0 && cooldown <= 100);
            Require(pace >= .9 && pace <= 1.11 && Math.Abs(carry) <= .5);
            Require(x >= 0 && x <= 4096 && y >= 0 && y <= 256);
            var unit = new SiegeUnit(id, _balance[key], source, cooldown, pace, veteran)
            {
                Hp = hp, MaxHp = max, Damage = damage, Carry = carry, PosX = x, PosY = y
            };
            _units.Add(unit);
            if (Flag(r))
            {
                double px = r.ReadDouble(), py = r.ReadDouble();
                Require(unit.Ally && InFormation(px, py) && (EliteReward || px == x && py == y));
                _placements.Add(id, (unit, px, py));
            }
            return unit;
        }
    }
}
