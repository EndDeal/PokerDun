using System;
using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Combat;
using PokerDungeon.Application.Growth;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;
using PokerDungeon.Domain.Poker;
using PokerDungeon.Infrastructure.Data;
using UnityEditor;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class DungeonGrowthTests
    {
        private static readonly string[] StartingCards = { "AS", "2H", "5C", "9D", "KD" };
        private CardCatalog _cards;

        [SetUp]
        public void LoadCatalog()
        {
            _cards = AssetDatabase.LoadAssetAtPath<PokerDataAsset>(
                "Assets/_Game/Data/ScriptableObjects/BasePokerData.asset").Load().Cards;
        }

        [Test]
        public void MerchantWithoutAnExclusiveRoomDrawsFromTheSharedPoolAtItsMinimumRarity()
        {
            var campaign = new CampaignRules(0, 0, 0, new HeroDefinition(20, 20, 30, true), 0,
                Array.Empty<RelicDefinition>(), merchantRoom: null, merchantRarity: RoomRarity.Uncommon);
            var run = MakeRun(new[] { new RoomDefinition("first", 30, 1, "AS") }, campaign: campaign,
                rarityWeights: new[] { 50, 50, 0, 0, 0, 0 });
            var state = run.Capture();
            state.Round = 5;
            run.Restore(state);
            Assert.That(run.TryStartCombat(out _), Is.True);
            Finish(run.ActiveCombat);
            Assert.That(run.TrySettleCombat(), Is.True);
            Assert.That(run.HasMerchant, Is.True);
            Assert.That(run.MerchantRoom.Room.Name, Is.EqualTo(run.Rules.ShopRooms[0].Name));
            Assert.That(run.MerchantRoom.Room.Rarity, Is.EqualTo(RoomRarity.Uncommon));
            Assert.That(run.MerchantRoom.Price, Is.EqualTo(run.Rules.ShopRooms[0].BasePrice));
        }

        [Test]
        public void AutomationSpendsAtMostOncePerRoundAndRespectsTarget()
        {
            var run = MakeRun(startingGold: 100, heroHealth: 20,
                permanent: new PrestigeBonuses(0, 0, 0, 0, 0, automationUnlocked: true));
            Assert.That(run.TryStartCombat(out _), Is.True);
            Finish(run.ActiveCombat);
            Assert.That(run.TrySettleCombat(), Is.True);
            var gold = run.Gold;
            var settings = new AutomationSettings { PromoteRoom = 1, ReforgeRoom = 1, TargetCard = "KD" };
            run.AutomateMaintenance(settings);
            Assert.That(run.GetRoomAt(0).Rarity, Is.EqualTo(RoomRarity.Uncommon));
            Assert.That(run.GetRoomAt(0).ReforgeCount, Is.Zero);
            Assert.That(run.Gold, Is.EqualTo(gold - 10));
            run.AutomateMaintenance(settings);
            Assert.That(run.Gold, Is.EqualTo(gold - 10));
        }

        [Test]
        public void PrestigeOnlySettlesOnceAfterCollapseAndRecordsTheReachedRound()
        {
            var rules = new PrestigeRules(1, 3, 12, 1, 1, 10, 1, 0.1m, 0.1m);
            var profile = new PrestigeProgress();
            var run = MakeRun(heroHealth: 250);
            Assert.That(run.TrySettlePrestige(profile, rules, out _), Is.False);
            for (var i = 0; i < 2; i++)
            {
                Assert.That(run.TryStartCombat(out _), Is.True);
                Finish(run.ActiveCombat);
                Assert.That(run.TrySettleCombat(), Is.True);
            }
            Assert.That(run.TrySettlePrestige(profile, rules, out var earned), Is.True);
            Assert.That(earned, Is.EqualTo(2));
            Assert.That(profile.BestRound, Is.EqualTo(2));
            Assert.That(profile.CompletedRuns, Is.EqualTo(1));
            Assert.That(run.TrySettlePrestige(profile, rules, out _), Is.False);
            Assert.That(profile.Stones, Is.EqualTo(2));
        }

        [Test]
        public void PermanentBonusesSurviveNewRunWithAllFiveEffects()
        {
            var rules = new PrestigeRules(3, 3, 12, 1, 1, 10, 1, 0.1m, 0.1m);
            var profile = new PrestigeProgress(5, 6);
            foreach (PermanentUpgrade upgrade in Enum.GetValues(typeof(PermanentUpgrade)))
            {
                if (upgrade == PermanentUpgrade.Automation) continue;
                Assert.That(profile.TryUpgrade(upgrade, rules, 2), Is.True);
            }
            Assert.That(profile.Stones, Is.Zero);
            var copied = new PrestigeProgress(profile.Stones, profile.BestRound, profile.CopyLevels());
            var run = MakeRun(permanent: copied.GetBonuses(rules));
            Assert.That(run.Gold, Is.EqualTo(10));
            Assert.That(run.SlotCount, Is.EqualTo(6));
            Assert.That(run.TryStartCombat(out var data), Is.True);
            Assert.That(data.Rooms[0].EffectiveAttack, Is.EqualTo(11m));
            Assert.That(data.SuitEffects.DiamondBonus, Is.EqualTo(0.22m));
            var events = new System.Collections.Generic.List<CombatEvent>();
            while (run.ActiveCombat.TryAdvance(run.ActiveCombat.Step)) events.AddRange(run.ActiveCombat.Events);
            Assert.That(events.Single(e => e.Kind == CombatEventKind.ZoneAttacked).Amount, Is.EqualTo(61));
        }

        [Test]
        public void ChampionSlainOpensRelicChoiceThenMerchantAndAppliesPassives()
        {
            var run = MakeRun(startingGold: 100, heroHealth: 20, campaign: MakeCampaign(20));
            for (var round = 1; round <= 5; round++)
            {
                Assert.That(run.Round, Is.EqualTo(round));
                Assert.That(run.TryStartCombat(out var wave), Is.True);
                Assert.That(wave.Hero.IsChampion, Is.EqualTo(round == 5));
                Assert.That(wave.HeroCount, Is.EqualTo(round == 5 ? 1 : 2));
                Finish(run.ActiveCombat);
                Assert.That(run.TrySettleCombat(), Is.True);
            }
            Assert.That(run.ChampionsDefeated, Is.EqualTo(1));
            Assert.That(run.RelicChoices.Count, Is.EqualTo(3));
            Assert.That(run.RelicChoices.Select(relic => relic.Id).Distinct().Count(), Is.EqualTo(3));
            Assert.That(run.HasMerchant, Is.False);
            Assert.That(run.TryStartCombat(out _), Is.False);

            var relic = run.RelicChoices[0];
            Assert.That(run.TryChooseRelic(relic), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryChooseRelic(relic), Is.EqualTo(GrowthResult.Unavailable));
            Assert.That(run.HasMerchant, Is.True);
            Assert.That(run.MerchantRelic, Is.Not.SameAs(relic));
            var stock = run.MerchantRoom;
            Assert.That(run.TryBuyMerchantRoom(stock), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryBuyMerchantRoom(stock), Is.EqualTo(GrowthResult.Unavailable));
            Assert.That(run.Rooms.Last().Rarity, Is.EqualTo(RoomRarity.Rare));
            Assert.That(run.TryStartCombat(out var next), Is.True);
            Assert.That(next.Rooms[0].EffectiveAttack, Is.EqualTo(11m));
            Assert.That(run.HasMerchant, Is.False);
            Finish(run.ActiveCombat);
            Assert.That(run.TrySettleCombat(), Is.True);
            while (run.Round <= 10)
            {
                Assert.That(run.TryStartCombat(out _), Is.True);
                Finish(run.ActiveCombat);
                Assert.That(run.TrySettleCombat(), Is.True);
            }
            Assert.That(run.RelicChoices.Contains(relic), Is.False);
        }

        [Test]
        public void ChampionEscapeAdvancesWithoutRelicOrMerchant()
        {
            var run = MakeRun(heroHealth: 20, campaign: MakeCampaign(300));
            for (var i = 0; i < 5; i++)
            {
                Assert.That(run.TryStartCombat(out _), Is.True);
                Finish(run.ActiveCombat);
                Assert.That(run.TrySettleCombat(), Is.True);
            }
            Assert.That(run.Round, Is.EqualTo(6));
            Assert.That(run.CoreHealth, Is.EqualTo(20));
            Assert.That(run.ChampionsDefeated, Is.Zero);
            Assert.That(run.RelicChoices, Is.Empty);
            Assert.That(run.HasMerchant, Is.False);
        }

        [Test]
        public void MerchantServicesRequireAnUnlockedVisitAndRecordTheirActualCostsOnce()
        {
            var run = MakeRun(startingGold: 200, heroHealth: 20, campaign: MakeCampaign(20));
            Assert.That(run.TryMerchantReforge(1), Is.EqualTo(GrowthResult.Unavailable));
            Assert.That(run.TryMerchantPromote(1), Is.EqualTo(GrowthResult.Unavailable));
            for (var i = 0; i < 5; i++)
            {
                Assert.That(run.TryStartCombat(out _), Is.True);
                Finish(run.ActiveCombat);
                Assert.That(run.TrySettleCombat(), Is.True);
            }
            Assert.That(run.TryChooseRelic(run.RelicChoices[0]), Is.EqualTo(GrowthResult.Success));

            var startingCard = _cards.GetCard(run.GetRoom(1).FixedCardId);
            Assert.That(run.TryMerchantReforge(1), Is.EqualTo(GrowthResult.Success));
            var changed = _cards.GetCard(run.GetRoom(1).FixedCardId);
            Assert.That(changed.Rank, Is.EqualTo(startingCard.Rank));
            Assert.That(changed.Suit, Is.Not.EqualTo(startingCard.Suit));
            Assert.That(run.TryMerchantPromote(1), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.GetRoom(1).Rarity, Is.EqualTo(RoomRarity.Uncommon));
            Assert.That(run.GetRoom(1).InvestedGold, Is.EqualTo(15));

            var restored = MakeRun(heroHealth: 20, campaign: MakeCampaign(20));
            restored.Restore(run.Capture());
            Assert.That(restored.HasMerchant, Is.True);
            Assert.That(restored.TryMerchantReforge(1), Is.EqualTo(GrowthResult.Unavailable));
            Assert.That(restored.TryMerchantPromote(1), Is.EqualTo(GrowthResult.Unavailable));
            Assert.That(restored.TrySell(1, out var refund), Is.EqualTo(GrowthResult.Success));
            Assert.That(refund, Is.EqualTo(7));
        }

        [Test]
        public void CloverBoostsMaintenanceWeightsAndExpiresWhenTheNextFightStarts()
        {
            var rooms = CreateRooms();
            rooms[0] = new RoomDefinition("first-clover", 10, 1, "AC");
            rooms[2] = new RoomDefinition("third-spade", 10, 1, "5S");
            var run = MakeRun(rooms, startingGold: 100, heroHealth: 10, cloverWeight: 1000,
                rarityWeights: new[] { 50, 50, 0, 0, 0, 0 }, shopRandom: new FractionRandom());

            Assert.That(run.TryDrawRoom(out var before), Is.EqualTo(GrowthResult.Success));
            Assert.That(before.Rarity, Is.EqualTo(RoomRarity.Common));
            Assert.That(run.TryStartCombat(out _), Is.True);
            Finish(run.ActiveCombat);
            Assert.That(run.TrySettleCombat(), Is.True);
            Assert.That(run.CloverWeightBonus, Is.EqualTo(0.10m));
            Assert.That(run.TryDrawRoom(out var after), Is.EqualTo(GrowthResult.Success));
            Assert.That(after.Rarity, Is.EqualTo(RoomRarity.Uncommon));

            var snapshot = UnityEngine.JsonUtility.FromJson<DungeonRunSnapshot>(UnityEngine.JsonUtility.ToJson(run.Capture()));
            var restored = MakeRun(rooms, heroHealth: 10, cloverWeight: 1000);
            restored.Restore(snapshot);
            Assert.That(restored.CloverWeightBonus, Is.EqualTo(0.10m));
            snapshot.CloverWeightBonus = null;
            var legacy = MakeRun(rooms, heroHealth: 10);
            legacy.Restore(snapshot);
            Assert.That(legacy.CloverWeightBonus, Is.Zero);

            Assert.That(run.TryStartCombat(out _), Is.True);
            Assert.That(run.CloverWeightBonus, Is.Zero);
        }

        [Test]
        public void WeightedRoomsBoostAttackAndNumericEffectsFromTheSameRarity()
        {
            var pool = new WeightedCardPool(_cards, new[] { new CardPoolEntry("5C", 1),
                new CardPoolEntry("7C", 1), new CardPoolEntry("9C", 1) });
            var curse = new RoomEffect(RoomEffectKind.Curse, 0.2m);
            var run = MakeRun(new[]
            {
                new RoomDefinition("weighted", 10, 1, "test-pool", pool, curse),
                new RoomDefinition("fixed", 10, 1, "AS", curse)
            }, weightedRoomBonus: 0.20m);
            var layout = run.InspectLayout();

            Assert.That(layout.Rooms[0].EffectiveAttack, Is.EqualTo(12m));
            Assert.That(layout.Rooms[1].EffectiveAttack, Is.EqualTo(10m));
            Assert.That(layout.Rooms[0].Effect.Amount, Is.EqualTo(0.24m));
            Assert.That(layout.Rooms[1].Effect.Amount, Is.EqualTo(0.2m));
        }

        [Test]
        public void CloverBoostsTheMerchantAboveItsMinimumRarityAfterTheChampion()
        {
            var rooms = CreateRooms();
            rooms[0] = new RoomDefinition("first-clover", 10, 1, "AC");
            rooms[2] = new RoomDefinition("third-spade", 10, 1, "5S");
            var run = MakeRun(rooms, heroHealth: 20, campaign: MakeCampaign(18), cloverWeight: 1000,
                rarityWeights: new[] { 50, 0, 50, 50, 0, 0 }, relicRandom: new FractionRandom());

            for (var i = 0; i < 5; i++)
            {
                Assert.That(run.TryStartCombat(out _), Is.True);
                Finish(run.ActiveCombat);
                Assert.That(run.TrySettleCombat(), Is.True);
            }
            Assert.That(run.HasMerchant, Is.False);
            Assert.That(run.CloverWeightBonus, Is.EqualTo(0.10m));
            Assert.That(run.TryChooseRelic(run.RelicChoices[0]), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.MerchantRoom.Room.Rarity, Is.EqualTo(RoomRarity.Epic));
        }

        private static CampaignRules MakeCampaign(int health) => new CampaignRules(0, 0, 0,
            new HeroDefinition(health, 20, 30, true, 0.85m), 0, new[]
            {
                new RelicDefinition("attack", "검", "공격 +10%", RelicEffect.Attack, 0.1m, 10),
                new RelicDefinition("gold", "주화", "골드 +10%", RelicEffect.Gold, 0.1m, 10),
                new RelicDefinition("guard", "인장", "코어 보호", RelicEffect.CoreGuard, 0.1m, 10),
                new RelicDefinition("dig", "망치", "공격 +5%", RelicEffect.Attack, 0.05m, 10)
            }, new ShopRoom("특별 방", 15, 15), RoomRarity.Rare);

        [Test]
        public void OpeningOneSlotAllowsMovingRoomsAndLocalCardDuplicates()
        {
            var run = MakeRun(startingGold: 100);
            Assert.That(run.TryExpand(), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.SlotCount, Is.EqualTo(6));
            Assert.That(run.ZoneCount, Is.EqualTo(2));
            Assert.That(run.GetRoomAt(5), Is.Null);
            Assert.That(run.TryDrawRoom(out _), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryPlace(6, 2), Is.EqualTo(GrowthResult.InvalidLayout));
            Assert.That(run.TryPlace(6, 5), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryPlace(2, 4), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.GetRoomAt(1).Id, Is.EqualTo(5));
            Assert.That(run.GetRoomAt(4).Id, Is.EqualTo(2));
            Assert.That(run.TryStartCombat(out var definition), Is.True);
            Assert.That(definition.SlotCount, Is.EqualTo(6));
            Assert.That(run.TryExpand(), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.Gold, Is.EqualTo(16));
        }

        [Test]
        public void FirstBattleShowsGoldImmediatelyAndBanksItOnceWithoutDuplicatingOnReplay()
        {
            var run = MakeRun(startingGold: 0);
            Assert.That(run.TryStartCombat(out _), Is.True);
            Assert.That(run.TryDrawRoom(out _), Is.EqualTo(GrowthResult.Unavailable));
            Assert.That(run.TrySettleCombat(), Is.False);

            Finish(run.ActiveCombat);
            Assert.That(run.Gold, Is.EqualTo(14));
            Assert.That(run.Capture().Gold, Is.Zero);
            Assert.That(run.TrySettleCombat(), Is.True);
            Assert.That(run.Gold, Is.EqualTo(14));
            Assert.That(run.TrySettleCombat(), Is.False);
            Assert.That(run.Gold, Is.EqualTo(14));
            Assert.That(run.TryDrawRoom(out _), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.Gold, Is.EqualTo(2));
        }

        [Test]
        public void SingleDrawChargesItsFixedPriceAndRejectsInsufficientGold()
        {
            var run = MakeRun(startingGold: 30);
            Assert.That(run.TryDrawRoom(out var first), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryDrawRoom(out var second), Is.EqualTo(GrowthResult.Success));
            Assert.That(first.InvestedGold, Is.EqualTo(12));
            Assert.That(second.Id, Is.GreaterThan(first.Id));
            Assert.That(run.TryDrawRoom(out var rejected), Is.EqualTo(GrowthResult.InsufficientGold));
            Assert.That(rejected, Is.Null);
            Assert.That(run.HandCount, Is.EqualTo(2));
            Assert.That(run.Gold, Is.EqualTo(6));
        }

        [Test]
        public void HandLimitAllowsSwapsAndRejectsAnExtraDrawOrStow()
        {
            var run = MakeRun(startingGold: 150);
            RoomInstance newest = null;
            for (var i = 0; i < DungeonRun.HandCapacity; i++)
                Assert.That(run.TryDrawRoom(out newest), Is.EqualTo(GrowthResult.Success));
            var gold = run.Gold;
            Assert.That(run.TryDrawRoom(out _), Is.EqualTo(GrowthResult.HandFull));
            Assert.That(run.TryStow(1), Is.EqualTo(GrowthResult.HandFull));
            Assert.That(run.Gold, Is.EqualTo(gold));
            Assert.That(run.TryPlace(newest.Id, 0), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.GetRoomAt(0).Id, Is.EqualTo(newest.Id));
            Assert.That(run.HandCount, Is.EqualTo(5));
            Assert.That(run.GetSlot(1), Is.EqualTo(-1));
        }

        [Test]
        public void SalesRefundHalfOfActualInvestmentAndNeverReuseSoldIds()
        {
            var run = MakeRun(startingGold: 100, drawPrice: 13);
            Assert.That(run.TryDrawRoom(out var room), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryPromote(room.Id), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryReforge(room.Id), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.GetRoom(room.Id).InvestedGold, Is.EqualTo(29));

            Assert.That(run.TrySell(room.Id, out var refund), Is.EqualTo(GrowthResult.Success));
            Assert.That(refund, Is.EqualTo(14));
            Assert.That(run.TrySell(room.Id, out _), Is.EqualTo(GrowthResult.Unavailable));
            Assert.That(run.Gold, Is.EqualTo(85));
            Assert.That(run.TryDrawRoom(out var next), Is.EqualTo(GrowthResult.Success));
            Assert.That(next.Id, Is.GreaterThan(room.Id));
            Assert.That(run.GetRoomAt(0).Id, Is.EqualTo(1));
        }

        [Test]
        public void SellingDuringCombatKeepsThatWaveAndUpdatesTheSavedNextLayout()
        {
            var run = MakeRun(startingGold: 50);
            Assert.That(run.TryDrawRoom(out var room), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryPlace(room.Id, 0), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryStartCombat(out var battle), Is.True);
            Assert.That(run.TrySell(room.Id, out var refund), Is.EqualTo(GrowthResult.Success));
            Assert.That(refund, Is.EqualTo(6));
            Assert.That(battle.Rooms[0].Id, Is.EqualTo(room.Id.ToString()));
            Assert.That(run.GetRoomAt(0), Is.Null);

            var snapshot = run.Capture();
            var restored = MakeRun();
            restored.Restore(snapshot);
            Assert.That(restored.GetRoom(room.Id), Is.Null);
            Assert.That(restored.Gold, Is.EqualTo(44));
            Assert.That(restored.Capture().BattleNumber, Is.EqualTo(1));
            Assert.That(restored.ActiveWaves.Single().Combat.Definition.Rooms, Has.Count.EqualTo(4));
        }

        [Test]
        public void ParallelWavesLockBothOccupiedZonesAndUseTheLayoutWhenEntering()
        {
            var run = MakeRun(startingGold: 200, heroHealth: 500);
            Assert.That(run.TryExpand(), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryPlace(5, 5), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryStartCombat(out _), Is.True);
            var first = run.ActiveWaves.Single();
            Assert.That(run.TryAdvanceWave(first), Is.True);
            Assert.That(run.TryAdvanceWave(first), Is.True);
            Assert.That(run.IsZoneOccupied(0), Is.True);
            Assert.That(run.TryPromote(1), Is.EqualTo(GrowthResult.Unavailable));
            Assert.That(run.TryReforge(1), Is.EqualTo(GrowthResult.Unavailable));
            Assert.That(run.TryStow(1), Is.EqualTo(GrowthResult.Unavailable));
            Assert.That(run.TryPlace(1, 5), Is.EqualTo(GrowthResult.Unavailable));
            Assert.That(run.TryPromote(5), Is.EqualTo(GrowthResult.Success));
            while (first.Combat.ZoneIndex == 0) Assert.That(run.TryAdvanceWave(first), Is.True);

            Assert.That(first.Combat.Events.Single(item => item.Kind == CombatEventKind.RoomAttacked).Amount, Is.EqualTo(13));
            Assert.That(run.IsZoneOccupied(0), Is.False);
            Assert.That(run.TryPromote(1), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryStartCombat(out _), Is.True);
            var second = run.ActiveWaves[1];
            Assert.That(second.Round, Is.EqualTo(2));
            Assert.That(run.TryAdvanceWave(second), Is.True);
            Assert.That(run.TryAdvanceWave(second), Is.True);
            Assert.That(run.IsZoneOccupied(0), Is.True);
            Assert.That(run.IsZoneOccupied(1), Is.True);
            Assert.That(run.TryPlace(5, 4), Is.EqualTo(GrowthResult.Unavailable));
            Assert.That(run.TryExpand(), Is.EqualTo(GrowthResult.Unavailable));
        }

        [Test]
        public void ParallelEscapesShareOneCoreAndCollapseSettlesOnlyOnce()
        {
            var run = MakeRun(heroHealth: 500);
            Assert.That(run.TryStartCombat(out _), Is.True);
            Assert.That(run.TryStartCombat(out _), Is.True);
            var waves = run.ActiveWaves.ToArray();
            foreach (var wave in waves) Finish(wave.Combat);

            Assert.That(run.TrySettleCombat(waves[0]), Is.True);
            Assert.That(run.CoreHealth, Is.EqualTo(20));
            Assert.That(run.TrySettleCombat(waves[0]), Is.False);
            Assert.That(run.TrySettleCombat(waves[1]), Is.True);
            Assert.That(run.CoreHealth, Is.Zero);
            Assert.That(run.ActiveWaves, Is.Empty);
            Assert.That(run.CanStartCombat, Is.False);
            Assert.That(run.Round, Is.EqualTo(2));
        }

        [Test]
        public void CheckpointRestartsOnlyTheRemainingWaveAfterAYoungerWaveSettles()
        {
            var run = MakeRun();
            Assert.That(run.TryStartCombat(out _), Is.True);
            Assert.That(run.TryStartCombat(out _), Is.True);
            var first = run.ActiveWaves[0];
            var second = run.ActiveWaves[1];
            Finish(first.Combat);
            Finish(second.Combat);
            Assert.That(run.TrySettleCombat(second), Is.True);
            var json = UnityEngine.JsonUtility.ToJson(run.Capture());
            var restored = MakeRun();
            restored.Restore(UnityEngine.JsonUtility.FromJson<DungeonRunSnapshot>(json));
            Assert.That(restored.Round, Is.EqualTo(1));
            Assert.That(restored.NextRound, Is.EqualTo(3));
            Assert.That(restored.ActiveWaves.Single().Combat.Step, Is.Zero);
            Assert.That(restored.Gold, Is.EqualTo(14));
            Finish(restored.ActiveCombat);
            Assert.That(restored.TrySettleCombat(), Is.True);
            Assert.That(restored.Round, Is.EqualTo(3));
            Assert.That(restored.Gold, Is.EqualTo(28));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void OverlappingBossRewardsPreserveTheOpenMerchantAndTheQueuedSelection(bool advanceWithoutBattle)
        {
            var campaign = MakeCampaign(8);
            var rooms = CreateRooms();
            rooms[0] = new RoomDefinition("first-clover", 10, 1, "AC");
            var run = MakeRun(rooms, campaign: campaign, cloverWeight: 1000);
            var save = run.Capture();
            save.Round = 5;
            run.Restore(save);
            for (var round = 5; round <= 10; round++)
                Assert.That(run.TryStartCombat(out _), Is.True);

            var first = run.ActiveWaves[0];
            var second = run.ActiveWaves[5];
            Finish(first.Combat);
            Assert.That(run.TrySettleCombat(first), Is.True);
            var relic = run.RelicChoices[0];
            Assert.That(run.TryChooseRelic(relic), Is.EqualTo(GrowthResult.Success));
            var firstOffer = run.MerchantRoom;

            Finish(second.Combat);
            Assert.That(run.TrySettleCombat(second), Is.True);
            Assert.That(run.MerchantRoom, Is.SameAs(firstOffer));
            Assert.That(run.RelicChoices, Is.Empty);
            Assert.That(run.HasPendingBossReward, Is.True);

            var restored = MakeRun(rooms, campaign: campaign, cloverWeight: 1000);
            restored.Restore(UnityEngine.JsonUtility.FromJson<DungeonRunSnapshot>(
                UnityEngine.JsonUtility.ToJson(run.Capture())));
            var luck = restored.CloverWeightBonus;
            Assert.That(luck, Is.GreaterThan(0));
            var advanced = advanceWithoutBattle ? restored.TryAdvanceBossReward() : restored.TryStartCombat(out _);
            Assert.That(advanced, Is.True);
            Assert.That(restored.CloverWeightBonus, Is.EqualTo(luck));
            Assert.That(restored.HasMerchant, Is.False);
            Assert.That(restored.HasPendingBossReward, Is.False);
            Assert.That(restored.RelicChoices, Has.Count.EqualTo(3));
            Assert.That(restored.RelicChoices.Any(choice => choice.Id == relic.Id), Is.False);
            Assert.That(restored.ChampionsDefeated, Is.EqualTo(2));
        }

        [Test]
        public void AutomationRequiresAPermanentOneTimeUnlockAndReadsLegacyProfiles()
        {
            var rules = new PrestigeRules(3, 3, 12, 1, 1, 10, 1, 0.1m, 0.1m, automationUnlockPrice: 20);
            var profile = new PrestigeProgress(20, levels: new[] { 0, 0, 0, 0, 0 });
            var locked = MakeRun(startingGold: 100, permanent: profile.GetBonuses(rules));
            Assert.That(locked.TryStartCombat(out _), Is.True);
            Finish(locked.ActiveCombat);
            Assert.That(locked.TrySettleCombat(), Is.True);
            locked.AutomateMaintenance(new AutomationSettings { PromoteRoom = 1 });
            Assert.That(locked.GetRoomAt(0).Rarity, Is.EqualTo(RoomRarity.Common));
            Assert.That(profile.TryUpgrade(PermanentUpgrade.Automation, rules, 10), Is.True);
            Assert.That(profile.Stones, Is.Zero);
            Assert.That(profile.TryUpgrade(PermanentUpgrade.Automation, rules, 10), Is.False);
            var copied = new PrestigeProgress(levels: profile.CopyLevels());
            Assert.That(MakeRun(permanent: copied.GetBonuses(rules)).AutomationUnlocked, Is.True);
        }

        [Test]
        public void FormalRulesAllowFiftySlotsAndTenZones()
        {
            var run = MakeRun(startingGold: 20000, maxSlots: GrowthRules.MaximumDungeonSlots);
            for (var i = run.SlotCount; i < GrowthRules.MaximumDungeonSlots; i++)
                Assert.That(run.TryExpand(), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.SlotCount, Is.EqualTo(50));
            Assert.That(run.ZoneCount, Is.EqualTo(10));
            Assert.That(run.TryExpand(), Is.EqualTo(GrowthResult.Limit));
        }

        [Test]
        public void RejectsFixedCollisionAndKeepsReplacedRoomAvailableForFreeReinstall()
        {
            var run = MakeRun(startingGold: 30);
            Assert.That(run.TryDrawRoom(out var bought), Is.EqualTo(GrowthResult.Success));
            var original = run.GetRoomAt(0);
            Assert.That(run.GetSlot(bought.Id), Is.EqualTo(-1));
            Assert.That(run.TryPlace(bought.Id, 1), Is.EqualTo(GrowthResult.InvalidLayout));
            Assert.That(run.TryPlace(bought.Id, 0), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.GetSlot(original.Id), Is.EqualTo(-1));
            Assert.That(run.TryPlace(original.Id, 0), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.GetRoomAt(0), Is.SameAs(original));
            Assert.That(run.Rooms, Has.Count.EqualTo(6));
            Assert.That(run.Gold, Is.EqualTo(18));
        }

        [Test]
        public void RejectsAPlacementThatExhaustsAnExistingWeightedPool()
        {
            var rooms = CreateRooms();
            var pool = new WeightedCardPool(_cards, new[] { new CardPoolEntry("AS", 1) });
            rooms[0] = new RoomDefinition("room-1", 10, 1, "single", pool);
            var run = MakeRun(rooms, startingGold: 30);
            Assert.That(run.TryDrawRoom(out _), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryPlace(6, 1), Is.EqualTo(GrowthResult.InvalidLayout));
            Assert.That(run.GetRoomAt(1).FixedCardId, Is.EqualTo("2H"));
            Assert.That(run.GetSlot(6), Is.EqualTo(-1));
        }

        [Test]
        public void FullFixedReforgeChangesRankAndSuitAndIncreasesThatRoomsPrice()
        {
            var run = MakeRun(startingGold: 17);
            var original = run.GetRoomAt(0);
            var originalCard = _cards.GetCard(original.FixedCardId);
            Assert.That(run.TryReforge(original.Id), Is.EqualTo(GrowthResult.Success));
            var updated = run.GetRoomAt(0);
            var updatedCard = _cards.GetCard(updated.FixedCardId);
            Assert.That(updatedCard.Rank, Is.Not.EqualTo(originalCard.Rank));
            Assert.That(updatedCard.Suit, Is.Not.EqualTo(originalCard.Suit));
            Assert.That(StartingCards.Skip(1), Does.Not.Contain(updatedCard.CardId));
            Assert.That(updated.BaseAttack, Is.EqualTo(original.BaseAttack));
            Assert.That(updated.Rarity, Is.EqualTo(original.Rarity));
            Assert.That(run.GetReforgePrice(updated), Is.EqualTo(10));
            Assert.That(run.GetReforgePrice(run.GetRoomAt(1)), Is.EqualTo(6));
            Assert.That(run.TryReforge(updated.Id), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.Gold, Is.EqualTo(1));
            var current = run.GetRoomAt(0);
            Assert.That(run.TryReforge(current.Id), Is.EqualTo(GrowthResult.InsufficientGold));
            Assert.That(run.GetRoomAt(0), Is.SameAs(current));
        }

        [Test]
        public void RaritySaleAndReforgePricesScaleWithRoomRarity()
        {
            var rooms = CreateRooms();
            var definition = new DungeonDefinition(rooms, _cards, hand => hand == PokerHand.OnePair ? 1.5m : 1m,
                new HeroDefinition(100, 20, 10), 40, 1, new SuitEffectRules(0, 0.20m, 0, 0));
            var rarities = new[]
            {
                new RarityRule(1m, 10, 65, 5, 6),
                new RarityRule(1.25m, 20, 22, 14, 10),
                new RarityRule(1.6m, 36, 9, 28, 16),
                new RarityRule(2.1m, 60, 3, 52, 24),
                new RarityRule(2.8m, 100, 1, 90, 36),
                new RarityRule(3.7m, 0, 1, 150, 50)
            };
            var rules = new GrowthRules(rarities, new[] { new ShopRoom("가시의 방", 12, 12) },
                12, 5, 6, 4, 10, 8, 0.20m, 500, 15);
            var starting = rooms.Select((room, i) => new RoomInstance(i + 1, "가시의 방", RoomRarity.Common, room, room.Effect)).ToArray();
            var run = new DungeonRun(definition, rules, starting,
                (next, _, _) => new DungeonCombat(next, new FixedRandom(0)), new FixedRandom(0), new FixedRandom(0));

            var salePrices = new[] { 5, 14, 28, 52, 90, 150 };
            var reforgePrices = new[] { 6, 10, 16, 24, 36, 50 };
            for (var tier = 0; tier < rarities.Length; tier++)
            {
                var room = run.GetRoomAt(0);
                Assert.That(room.Rarity, Is.EqualTo((RoomRarity)tier));
                Assert.That(run.GetSalePrice(room), Is.EqualTo(salePrices[tier]));
                Assert.That(run.GetReforgePrice(room), Is.EqualTo(reforgePrices[tier]));
                if (room.Rarity != RoomRarity.Mythic)
                    Assert.That(run.TryPromote(room.Id), Is.EqualTo(GrowthResult.Success));
            }

            var roomId = run.GetRoomAt(0).Id;
            var goldBeforeReforge = run.Gold;
            Assert.That(run.TryReforge(roomId), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.Gold, Is.EqualTo(goldBeforeReforge - 50));
            Assert.That(run.GetReforgePrice(run.GetRoomAt(0)), Is.EqualTo(54));
            var goldBeforeSell = run.Gold;
            Assert.That(run.TrySell(roomId, out var refund), Is.EqualTo(GrowthResult.Success));
            Assert.That(refund, Is.EqualTo(150));
            Assert.That(run.Gold, Is.EqualTo(goldBeforeSell + 150));
        }

        [Test]
        public void WeightedReforgeChangesAllCardFacesAndPreservesWeightsAndMode()
        {
            var entries = new[] { new CardPoolEntry("3D", 0), new CardPoolEntry("4H", 1), new CardPoolEntry("JS", 5) };
            var room = new RoomDefinition("room-1", 10, 1, "weighted", new WeightedCardPool(_cards, entries));
            var rooms = CreateRooms();
            rooms[0] = room;
            var run = MakeRun(rooms, startingGold: 10);
            Assert.That(run.TryReforge(1), Is.EqualTo(GrowthResult.Success));
            var updated = run.GetRoomAt(0);
            Assert.That(updated.FixedCardId, Is.Null);
            Assert.That(updated.PoolId, Is.EqualTo("weighted"));
            var next = updated.Pool.GetEntries().ToArray();
            Assert.That(next.Select(entry => entry.Weight), Is.EqualTo(entries.Select(entry => entry.Weight)));
            Assert.That(next.Any(candidate => StartingCards.Skip(1).Contains(candidate.CardId) ||
                entries.Any(entry => entry.CardId == candidate.CardId)), Is.False);
            for (var i = 0; i < next.Length; i++)
            {
                var former = _cards.GetCard(entries[i].CardId);
                var current = _cards.GetCard(next[i].CardId);
                Assert.That(current.Rank, Is.Not.EqualTo(former.Rank));
                Assert.That(current.Suit, Is.Not.EqualTo(former.Suit));
            }
            Assert.That(run.Gold, Is.EqualTo(4));
        }

        [Test]
        public void NoValidReforgeLeavesGoldAndTheOriginalRoomUntouched()
        {
            var rooms = CreateRooms();
            var entireDeck = _cards.Cards.Select(card => new CardPoolEntry(card.CardId, 1)).ToArray();
            rooms[0] = new RoomDefinition("room-1", 10, 1, "deck", new WeightedCardPool(_cards, entireDeck));
            var run = MakeRun(rooms, startingGold: 30);
            var room = run.GetRoomAt(0);
            Assert.That(run.TryReforge(room.Id), Is.EqualTo(GrowthResult.NoReforgeCandidate));
            Assert.That(run.GetRoomAt(0), Is.SameAs(room));
            Assert.That(run.Gold, Is.EqualTo(30));
        }

        [Test]
        public void PromotionAndMultiplicativeHandUpgradesApplyToTheNextCombat()
        {
            var run = MakeRun(startingGold: 150, heroHealth: 220);
            Assert.That(run.TryPromote(1), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.GetRoomAt(0).Rarity, Is.EqualTo(RoomRarity.Uncommon));
            Assert.That(run.GetRoomAt(0).FixedCardId, Is.EqualTo("AS"));
            Assert.That(run.TryUpgradeHand(PokerHand.HighCard), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryUpgradeHand(PokerHand.HighCard), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.GetHandMultiplier(PokerHand.HighCard), Is.EqualTo(1.44m));
            Assert.That(run.GetHandMultiplier(PokerHand.OnePair), Is.EqualTo(1.5m));
            Assert.That(run.GetHandLevel(PokerHand.HighCard), Is.EqualTo(2));
            Assert.That(run.Gold, Is.EqualTo(112));
            Assert.That(run.TryStartCombat(out _), Is.True);

            var combat = run.ActiveCombat;
            long zoneDamage = 0;
            long firstRoom = 0;
            while (combat.TryAdvance(combat.Step))
            {
                foreach (var result in combat.Events)
                {
                    if (result.Kind == CombatEventKind.RoomAttacked && result.RoomIndex == 0)
                    {
                        firstRoom = result.Amount;
                    }
                    if (result.Kind == CombatEventKind.ZoneAttacked)
                    {
                        Assert.That(result.Hand, Is.EqualTo(PokerHand.HighCard));
                        zoneDamage = result.Amount;
                    }
                }
            }
            Assert.That(firstRoom, Is.EqualTo(13));
            Assert.That(zoneDamage, Is.EqualTo(76));
        }

        [Test]
        public void MythicGradeCapsPromotionAndCoreHealthCarriesIntoTheNextFight()
        {
            var run = MakeRun(startingGold: 500, heroHealth: 250);
            for (var i = 0; i < 5; i++)
            {
                Assert.That(run.TryPromote(1), Is.EqualTo(GrowthResult.Success));
            }
            Assert.That(run.GetRoomAt(0).Rarity, Is.EqualTo(RoomRarity.Mythic));
            var balance = run.Gold;
            Assert.That(run.TryPromote(1), Is.EqualTo(GrowthResult.Limit));
            Assert.That(run.Gold, Is.EqualTo(balance));
            Assert.That(run.TryStartCombat(out _), Is.True);
            Finish(run.ActiveCombat);
            Assert.That(run.TrySettleCombat(), Is.True);
            Assert.That(run.CoreHealth, Is.EqualTo(20));
            Assert.That(run.TryStartCombat(out var next), Is.True);
            Assert.That(next.CoreHealth, Is.EqualTo(20));
            Finish(run.ActiveCombat);
            Assert.That(run.TrySettleCombat(), Is.True);
            Assert.That(run.CoreHealth, Is.Zero);
            Assert.That(run.CanManage, Is.False);
            Assert.That(run.TryStartCombat(out _), Is.False);
        }

        [Test]
        public void ProgressiveDrawPriceIncreasesPerDrawAndPersistsInSnapshot()
        {
            var run = MakeRun(startingGold: 36, drawPrice: 10, drawPriceStep: 2);
            Assert.That(run.CurrentDrawPrice, Is.EqualTo(10));
            Assert.That(run.TryDrawRoom(out _), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.CurrentDrawPrice, Is.EqualTo(12));
            Assert.That(run.DrawCount, Is.EqualTo(1));
            Assert.That(run.TryDrawRoom(out _), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.CurrentDrawPrice, Is.EqualTo(14));

            var restored = MakeRun(startingGold: 36, drawPrice: 10, drawPriceStep: 2);
            restored.Restore(run.Capture());
            Assert.That(restored.DrawCount, Is.EqualTo(2));
            Assert.That(restored.CurrentDrawPrice, Is.EqualTo(14));
            Assert.That(restored.TryDrawRoom(out _), Is.EqualTo(GrowthResult.Success));
            Assert.That(restored.Gold, Is.Zero);
            Assert.That(restored.TryDrawRoom(out _), Is.EqualTo(GrowthResult.InsufficientGold));
        }

        [Test]
        public void CloverLuckBoostsHigherRarityRelicChoices()
        {
            var relics = new[]
            {
                new RelicDefinition("common", "일반 유물", "효과", RelicEffect.Attack, 0.1m, 20),
                new RelicDefinition("rare", "희귀 유물", "효과", RelicEffect.Gold, 0.2m, 30, RoomRarity.Rare)
            };
            var campaign = new CampaignRules(0, 0, 0, new HeroDefinition(8, 20, 30, true), 0, relics,
                new ShopRoom("보부상 방", 15, 20), RoomRarity.Rare);
            var rooms = new[] { new RoomDefinition("first-clover", 10, 1, "AC") };
            foreach (var clover in new[] { 0, 1000 })
            {
                var run = MakeRun(rooms, campaign: campaign, cloverWeight: clover,
                    rarityWeights: new[] { 50, 0, 50, 0, 0, 0 }, relicRandom: new FractionRandom());
                var state = run.Capture();
                state.Round = 5;
                run.Restore(state);
                Assert.That(run.TryStartCombat(out _), Is.True);
                Finish(run.ActiveCombat);
                Assert.That(run.TrySettleCombat(), Is.True);
                Assert.That(run.RelicChoices[0], Is.SameAs(relics[clover == 0 ? 0 : 1]));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GrandChampionGrantsOnlyEligibleRelicsAndAOnceOnlyStoneBonus(bool highRarityExhausted)
        {
            var relics = new[]
            {
                new RelicDefinition("common-1", "일반 유물", "효과", RelicEffect.Attack, 0.1m, 20, RoomRarity.Common),
                new RelicDefinition("rare-1", "희귀 유물", "효과", RelicEffect.Gold, 0.2m, 30, RoomRarity.Rare),
                new RelicDefinition("epic-1", "영웅 유물", "효과", RelicEffect.HandDamage, 0.2m, 40, RoomRarity.Epic)
            };
            var grand = new HeroDefinition(200, 40, 90, true, 1m, "용사");
            var campaign = new CampaignRules(0, 0, 0,
                new HeroDefinition(100, 20, 30, true, 1m, "영웅"), 50, relics,
                new ShopRoom("보부상 방", 15, 20), RoomRarity.Rare,
                grandChampion: grand, grandChampionRelicRarity: RoomRarity.Rare);

            var normal = new HeroDefinition(20, 10, 10);
            foreach (var round in new[] { 5, 10, 15, 20, 25, 50 })
            {
                var wave = campaign.GetWave(round, normal, 2);
                Assert.That(wave.Count, Is.EqualTo(1));
                Assert.That(wave.Hero.IsGrandChampion, Is.EqualTo(round % 25 == 0));
            }

            var rooms = new[] { new RoomDefinition("strong-room", 300, 1, "AC") };
            var goldRun = MakeRun(rooms, campaign: campaign);
            var snap25 = goldRun.Capture();
            snap25.Round = 25;
            if (highRarityExhausted) snap25.OwnedRelics = relics.Skip(1).Select(relic => relic.Id).ToArray();
            goldRun.Restore(snap25);
            Assert.That(goldRun.TryStartCombat(out _), Is.True);
            Finish(goldRun.ActiveCombat);
            Assert.That(goldRun.TrySettleCombat(), Is.True);
            Assert.That(goldRun.Gold, Is.EqualTo(highRarityExhausted ? 108 : 90));
            Assert.That(goldRun.GrandChampionsDefeated, Is.EqualTo(1));
            Assert.That(goldRun.HasMerchant, Is.EqualTo(highRarityExhausted));
            Assert.That(goldRun.RelicChoices, Is.EqualTo(highRarityExhausted
                ? System.Array.Empty<RelicDefinition>() : relics.Skip(1).ToArray()));

            var prestige = new PrestigeRules(10, 3, 100, 1, 1, 10, 1, 0.1m, 0.1m, grandChampionReward: 5);
            var profile = new PrestigeProgress();
            var legacy = MakeRun(rooms, campaign: campaign);
            legacy.Restore(goldRun.Capture());
            Assert.That(legacy.CollectGrandChampionBonus(new PrestigeProgress(), prestige), Is.EqualTo(5));
            Assert.That(goldRun.CollectGrandChampionBonus(profile, prestige), Is.EqualTo(5));
            Assert.That(goldRun.CollectGrandChampionBonus(profile, prestige), Is.Zero);
            var restored = MakeRun(rooms, campaign: campaign);
            var afterReward = UnityEngine.JsonUtility.FromJson<DungeonRunSnapshot>(
                UnityEngine.JsonUtility.ToJson(goldRun.Capture()));
            restored.Restore(afterReward);
            Assert.That(restored.CollectGrandChampionBonus(profile, prestige), Is.Zero);

            afterReward.CoreHealth = 0;
            var collapsed = MakeRun(rooms, campaign: campaign);
            collapsed.Restore(afterReward);
            Assert.That(collapsed.TrySettlePrestige(profile, prestige, out var collapseReward), Is.True);
            Assert.That(collapseReward, Is.EqualTo(2));
            Assert.That(profile.Stones, Is.EqualTo(7));
            Assert.That(collapsed.CollectGrandChampionBonus(profile, prestige), Is.Zero);
        }

        [Test]
        public void GrandChampionEscapeDoesNotGrantBossRewards()
        {
            var run = MakeRun(new[] { new RoomDefinition("weak-room", 1, 1, "AC") },
                campaign: new CampaignRules(0, 0, 0, new HeroDefinition(8, 20, 30, true), 0,
                    System.Array.Empty<RelicDefinition>(), new ShopRoom("보부상 방", 15, 20), RoomRarity.Rare,
                    grandChampion: new HeroDefinition(200, 15, 90, true)));
            var state = run.Capture();
            state.Round = 25;
            run.Restore(state);
            Assert.That(run.TryStartCombat(out _), Is.True);
            Finish(run.ActiveCombat);
            Assert.That(run.TrySettleCombat(), Is.True);
            Assert.That(run.Round, Is.EqualTo(26));
            Assert.That(run.CoreHealth, Is.EqualTo(25));
            Assert.That(run.Gold, Is.Zero);
            Assert.That(run.GrandChampionsDefeated, Is.Zero);
            Assert.That(run.RelicChoices, Is.Empty);
            Assert.That(run.HasMerchant, Is.False);
        }

        private DungeonRun MakeRun(RoomDefinition[] rooms = null, int startingGold = 0, int heroHealth = 90,
            CampaignRules campaign = null, PrestigeBonuses permanent = default, int cloverWeight = 0,
            int[] rarityWeights = null, IRandomSource shopRandom = null, IRandomSource relicRandom = null,
            decimal weightedRoomBonus = 0, int drawPrice = 12, int drawPriceStep = 0, int maxSlots = 15)
        {
            rooms ??= CreateRooms();
            var definition = new DungeonDefinition(rooms, _cards, hand => hand == PokerHand.OnePair ? 1.5m : 1m,
                new HeroDefinition(heroHealth, 20, 10), 40, campaign != null ? 2 : 1, new SuitEffectRules(0, 0.20m, 0, cloverWeight));
            var rarities = Enumerable.Range(0, 6).Select(i =>
                new RarityRule(1 + i * 0.25m, (i + 1) * 10, rarityWeights?[i] ?? (i == 0 ? 1 : 0))).ToArray();
            var rules = new GrowthRules(rarities, new[] { new ShopRoom("가시의 방", 12, 12) },
                drawPrice, 5, 6, 4, 10, 8, 0.20m, startingGold, maxSlots, weightedRoomBonus: weightedRoomBonus, drawPriceStep: drawPriceStep);
            var starting = rooms.Select((room, i) => new RoomInstance(i + 1, "가시의 방", RoomRarity.Common, room, room.Effect)).ToArray();
            var aceIndex = Array.FindIndex(_cards.Cards.ToArray(), card => card.CardId == "AS");
            return new DungeonRun(definition, rules, starting,
                (next, _, _) => new DungeonCombat(next, new FixedRandom(0)), shopRandom ?? new FixedRandom(aceIndex), new FixedRandom(0),
                campaign, campaign == null ? null : relicRandom ?? new FixedRandom(0), permanent);
        }

        private static RoomDefinition[] CreateRooms() => StartingCards
            .Select((card, i) => new RoomDefinition($"room-{i + 1}", 10, 1, card)).ToArray();

        private static void Finish(DungeonCombat combat)
        {
            for (var i = 0; i < 25 && combat.TryAdvance(combat.Step); i++)
            {
            }
            Assert.That(combat.IsFinished, Is.True);
        }

        private sealed class FixedRandom : IRandomSource
        {
            private readonly int _roll;

            public FixedRandom(int roll) => _roll = roll;
            public int NextInt(int max) => max == 52 ? _roll : 0;
        }

        private sealed class FractionRandom : IRandomSource
        {
            public int NextInt(int max) => (int)(max * 0.485m);
        }
    }
}
