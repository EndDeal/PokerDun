using System;
using System.Globalization;
using System.Linq;
using PokerDungeon.Application.Combat;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;

namespace PokerDungeon.Application.Growth
{
    [Serializable]
    public sealed class DungeonRunSnapshot
    {
        public long Gold;
        public int CoreHealth;
        public int Round;
        public int ChampionsDefeated;
        public int GrandChampionsDefeated;
        public int GrandChampionBonusesCredited;
        public int HeroesDefeated;
        public int DrawCount;
        public int BattleNumber;
        public bool HasRunSeed;
        public int RunSeed;
        public int NextRound;
        public WaveCheckpoint[] PendingWaves;
        public BossRewardCheckpoint[] PendingBossRewards;
        public int LastRoomId;
        public int AutomatedRound;
        public string CloverWeightBonus;
        public bool PrestigeSettled;
        public long ShopRandom;
        public long ReforgeRandom;
        public long RelicRandom;
        public int[] Slots;
        public RoomSnapshot[] Rooms;
        public int[] HandLevels;
        public string[] HandMultipliers;
        public string[] OwnedRelics;
        public string[] RelicChoices;
        public bool HasMerchant;
        public bool MerchantReforgeUsed;
        public bool MerchantPromotionUsed;
        public OfferSnapshot MerchantRoom;
        public string MerchantRelic;
    }

    [Serializable]
    public sealed class WaveCheckpoint
    {
        public int Round;
        public int BattleNumber;
    }

    [Serializable]
    public sealed class BossRewardCheckpoint
    {
        public int MinimumRarity;
        public string Luck;
    }

    [Serializable]
    public sealed class OfferSnapshot
    {
        public long Price;
        public RoomSnapshot Room;
    }

    [Serializable]
    public sealed class RoomSnapshot
    {
        public int Id;
        public string Name;
        public int Rarity;
        public int BaseAttack;
        public string FixedCard;
        public string PoolId;
        public PoolCardSnapshot[] Pool;
        public int ReforgeCount;
        public long InvestedGold;
        public int Effect;
        public string EffectAmount;
    }

    [Serializable]
    public sealed class PoolCardSnapshot
    {
        public string Id;
        public int Weight;
    }

    public sealed partial class DungeonRun
    {
        private const int LegacyHandCount = 13;
        private const int LegacyCloneEffect = 4;

        public DungeonRunSnapshot Capture()
        {
            return new DungeonRunSnapshot
            {
                Gold = _bankedGold, CoreHealth = CoreHealth, Round = Round, ChampionsDefeated = ChampionsDefeated,
                GrandChampionsDefeated = GrandChampionsDefeated, GrandChampionBonusesCredited = _grandChampionBonusesCredited,
                HeroesDefeated = HeroesDefeated, DrawCount = DrawCount, BattleNumber = _battleNumber,
                HasRunSeed = _runSeed.HasValue, RunSeed = _runSeed.GetValueOrDefault(),
                NextRound = _waves.Count == 0 ? 0 : NextRound,
                PendingWaves = _waves.Select(wave => new WaveCheckpoint { Round = wave.Round, BattleNumber = wave.BattleNumber }).ToArray(),
                PendingBossRewards = _pendingBossRewards.Select(reward =>
                    new BossRewardCheckpoint { MinimumRarity = (int)reward.Rarity, Luck = Encode(reward.Luck) }).ToArray(),
                LastRoomId = _lastRoomId, AutomatedRound = _automatedRound,
                CloverWeightBonus = Encode(CloverWeightBonus),
                PrestigeSettled = _prestigeSettled, ShopRandom = RandomState(_shopRandom),
                ReforgeRandom = RandomState(_reforgeRandom), RelicRandom = RandomState(_relicRandom),
                Slots = _slots.ToArray(), Rooms = _rooms.Select(CaptureRoom).ToArray(),
                HandLevels = (int[])_handLevels.Clone(), HandMultipliers = _handMultipliers.Select(Encode).ToArray(),
                OwnedRelics = OwnedRelics.Select(relic => relic.Id).ToArray(),
                RelicChoices = RelicChoices.Select(relic => relic.Id).ToArray(), HasMerchant = HasMerchant,
                MerchantRoom = CaptureOffer(MerchantRoom), MerchantRelic = MerchantRelic?.Id,
                MerchantReforgeUsed = _merchantReforgeUsed, MerchantPromotionUsed = _merchantPromotionUsed
            };
        }

        // Called only on a newly created run. The caller discards the instance if validation fails.
        public void Restore(DungeonRunSnapshot save)
        {
            if (save == null || save.Gold < 0 || save.CoreHealth < 0 || save.CoreHealth > MaxCoreHealth ||
                save.Round < 1 || save.BattleNumber < 0 || save.ChampionsDefeated < 0 || save.GrandChampionsDefeated < 0 ||
                save.GrandChampionBonusesCredited < 0 || save.GrandChampionBonusesCredited > save.GrandChampionsDefeated ||
                save.HeroesDefeated < 0 || save.DrawCount < 0 ||
                save.Slots == null || save.Slots.Length < _template.SlotCount || save.Slots.Length > Rules.MaxSlots ||
                save.Rooms == null || save.LastRoomId < 0 ||
                save.HandLevels == null || save.HandMultipliers?.Length != save.HandLevels.Length ||
                (save.HandLevels.Length != _handLevels.Length && save.HandLevels.Length != LegacyHandCount))
                throw new ArgumentException("Saved dungeon dimensions or progress are invalid.");

            var rooms = save.Rooms.Select(LoadRoom).ToArray();
            var ids = rooms.Select(room => room.Id).ToHashSet();
            var highestId = rooms.Length == 0 ? 0 : rooms.Max(room => room.Id);
            if (ids.Count != rooms.Length || ids.Any(id => id <= 0) ||
                (save.LastRoomId != 0 && save.LastRoomId < highestId) ||
                save.Slots.Any(id => id != 0 && !ids.Contains(id)) ||
                save.Slots.Where(id => id > 0).Distinct().Count() != save.Slots.Count(id => id > 0) ||
                save.HandLevels.Take(_handLevels.Length).Any(level => level < 0))
                throw new ArgumentException("Saved rooms or hand levels are invalid.");
            var multipliers = save.HandMultipliers.Take(_handMultipliers.Length).Select(Decode).ToArray();
            if (multipliers.Any(value => value <= 0)) throw new ArgumentException("Saved hand multipliers are invalid.");
            var cloverBonus = string.IsNullOrEmpty(save.CloverWeightBonus) ? 0 : Decode(save.CloverWeightBonus);
            if (cloverBonus < 0 || cloverBonus > int.MaxValue)
                throw new ArgumentException("Saved clover weight bonus is invalid.");
            var waves = save.PendingWaves ?? Array.Empty<WaveCheckpoint>();
            if ((waves.Length == 0 && save.NextRound != 0) ||
                (waves.Length > 0 && (save.CoreHealth == 0 || waves[0]?.Round != save.Round || save.NextRound <= save.Round)) ||
                waves.Any(wave => wave == null || wave.Round < save.Round || wave.Round >= save.NextRound ||
                    wave.BattleNumber < 0 || wave.BattleNumber >= save.BattleNumber) ||
                waves.Zip(waves.Skip(1), (first, second) => first.Round >= second.Round || first.BattleNumber >= second.BattleNumber).Any(invalid => invalid))
                throw new ArgumentException("Saved wave checkpoints are invalid.");
            var rewards = save.PendingBossRewards ?? Array.Empty<BossRewardCheckpoint>();
            if (rewards.Any(reward => reward == null || !Enum.IsDefined(typeof(RoomRarity), reward.MinimumRarity)) ||
                (rewards.Length != 0 && (_campaign == null || save.CoreHealth == 0 || !save.HasMerchant && (save.RelicChoices?.Length ?? 0) == 0)))
                throw new ArgumentException("Saved boss rewards are invalid.");
            var rewardLuck = rewards.Select(reward => Decode(reward.Luck)).ToArray();
            if (rewardLuck.Any(luck => luck < 0 || luck > int.MaxValue))
                throw new ArgumentException("Saved boss reward luck is invalid.");

            _rooms.Clear();
            _rooms.AddRange(rooms);
            _slots.Clear();
            _slots.AddRange(save.Slots);
            Array.Copy(save.HandLevels, _handLevels, _handLevels.Length);
            Array.Copy(multipliers, _handMultipliers, _handMultipliers.Length);
            _ownedRelics.AddRange((save.OwnedRelics ?? Array.Empty<string>()).Select(LoadRelic));
            _relicChoices.AddRange((save.RelicChoices ?? Array.Empty<string>()).Select(LoadRelic));
            MerchantRoom = LoadOffer(save.MerchantRoom);
            MerchantRelic = string.IsNullOrEmpty(save.MerchantRelic) ? null : LoadRelic(save.MerchantRelic);
            var relics = _ownedRelics.Concat(_relicChoices).Concat(MerchantRelic == null
                ? Array.Empty<RelicDefinition>() : new[] { MerchantRelic }).ToArray();
            if (relics.Distinct().Count() != relics.Length || RelicChoices.Count > 3)
                throw new ArgumentException("Saved relic choices contain duplicates.");

            _bankedGold = save.Gold;
            Round = save.Round;
            CoreHealth = save.CoreHealth;
            ChampionsDefeated = save.ChampionsDefeated;
            GrandChampionsDefeated = save.GrandChampionsDefeated;
            _grandChampionBonusesCredited = save.GrandChampionBonusesCredited;
            HeroesDefeated = save.HeroesDefeated;
            DrawCount = save.DrawCount;
            _battleNumber = save.BattleNumber;
            _runSeed = save.HasRunSeed ? save.RunSeed : (int?)null;
            _nextRound = save.NextRound;
            _lastRoomId = Math.Max(save.LastRoomId, highestId);
            _automatedRound = save.AutomatedRound;
            CloverWeightBonus = cloverBonus;
            _prestigeSettled = save.PrestigeSettled;
            HasMerchant = save.HasMerchant;
            _merchantReforgeUsed = save.MerchantReforgeUsed;
            _merchantPromotionUsed = save.MerchantPromotionUsed;
            RestoreRandom(_shopRandom, save.ShopRandom);
            RestoreRandom(_reforgeRandom, save.ReforgeRandom);
            RestoreRandom(_relicRandom, save.RelicRandom);
            if (CoreHealth > 0) BuildDefinition();
            foreach (var wave in waves)
                _waves.Add(new DungeonWave(wave.Round, wave.BattleNumber,
                    _createCombat(BuildDefinition(round: wave.Round), wave.BattleNumber, _runSeed)));
            for (var i = 0; i < rewards.Length; i++)
                _pendingBossRewards.Enqueue(((RoomRarity)rewards[i].MinimumRarity, rewardLuck[i]));
        }

        public DungeonDefinition InspectLayout() => BuildDefinition();

        private static long RandomState(IRandomSource source) => (source as ISnapshotRandomSource)?.State ?? 0;

        private static void RestoreRandom(IRandomSource source, long state)
        {
            if (source is ISnapshotRandomSource snapshot) snapshot.State = state;
        }

        private static OfferSnapshot CaptureOffer(ShopOffer offer) => offer == null
            ? new OfferSnapshot() : new OfferSnapshot { Price = offer.Price, Room = CaptureRoom(offer.Room) };

        private static RoomSnapshot CaptureRoom(RoomInstance room) => new RoomSnapshot
        {
            Id = room.Id, Name = room.Name, Rarity = (int)room.Rarity, BaseAttack = room.BaseAttack,
            FixedCard = room.FixedCardId, PoolId = room.PoolId, ReforgeCount = room.ReforgeCount, InvestedGold = room.InvestedGold,
            Effect = (int)room.Effect.Kind, EffectAmount = Encode(room.Effect.Amount),
            Pool = room.Pool?.GetEntries().Select(entry => new PoolCardSnapshot { Id = entry.CardId, Weight = entry.Weight }).ToArray()
        };

        private ShopOffer LoadOffer(OfferSnapshot offer) => offer == null || offer.Price == 0
            ? null : offer.Price > 0 ? new ShopOffer(LoadRoom(offer.Room), offer.Price)
                : throw new ArgumentException("Invalid saved offer price.");

        private RoomInstance LoadRoom(RoomSnapshot room)
        {
            if (room == null || room.BaseAttack <= 0 || room.ReforgeCount < 0)
                throw new ArgumentException("Invalid saved room.");
            var hasPool = room.Pool != null && room.Pool.Length > 0;
            if (hasPool == !string.IsNullOrWhiteSpace(room.FixedCard) || (hasPool && string.IsNullOrWhiteSpace(room.PoolId)))
                throw new ArgumentException("Invalid saved card settings.");
            var pool = hasPool ? new WeightedCardPool(_template.Cards,
                room.Pool.Select(card => new CardPoolEntry(card.Id, card.Weight)).ToArray()) : null;
            var fixedCard = hasPool ? null : _template.Cards.GetCard(room.FixedCard).CardId;
            var name = room.Name;
            RoomEffect effect;
            if (room.Effect == LegacyCloneEffect)
            {
                var explosion = Rules.ShopRooms.FirstOrDefault(template => template.Effect.Kind == RoomEffectKind.Explosion);
                name = explosion?.Name ?? "폭발의 방";
                effect = explosion?.Effect ?? new RoomEffect(RoomEffectKind.Explosion, 0.15m);
            }
            else
            {
                effect = new RoomEffect((RoomEffectKind)room.Effect, Decode(room.EffectAmount));
            }
            return new RoomInstance(room.Id, name, (RoomRarity)room.Rarity, room.BaseAttack, fixedCard,
                hasPool ? room.PoolId : null, pool, room.ReforgeCount, effect, room.InvestedGold);
        }

        private RelicDefinition LoadRelic(string id) =>
            _campaign?.Relics.FirstOrDefault(relic => relic.Id == id) ?? throw new ArgumentException($"Unknown relic '{id}'.");

        private static string Encode(decimal value) => value.ToString(CultureInfo.InvariantCulture);
        private static decimal Decode(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);
    }
}
