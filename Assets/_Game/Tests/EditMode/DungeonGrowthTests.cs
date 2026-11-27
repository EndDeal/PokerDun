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
        public void AutomationSpendsAtMostOncePerRoundAndRespectsTarget()
        {
            var run = MakeRun(startingGold: 100, heroHealth: 20);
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
                Assert.That(profile.TryUpgrade(upgrade, rules, 2), Is.True);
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
            Assert.That(run.TryBuy(0, run.Offers[0]), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryPlace(6, 2), Is.EqualTo(GrowthResult.InvalidLayout));
            Assert.That(run.TryPlace(6, 5), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryPlace(2, 4), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.GetRoomAt(1).Id, Is.EqualTo(5));
            Assert.That(run.GetRoomAt(4).Id, Is.EqualTo(2));
            Assert.That(run.TryStartCombat(out var definition), Is.True);
            Assert.That(definition.SlotCount, Is.EqualTo(6));
            Assert.That(run.TryExpand(), Is.EqualTo(GrowthResult.Unavailable));
            Assert.That(run.Gold, Is.EqualTo(58));
        }

        [Test]
        public void FirstBattleCreditsGoldOnceAndDisablesTransactionsUntilSettlement()
        {
            var run = MakeRun(startingGold: 0);
            Assert.That(run.TryStartCombat(out _), Is.True);
            Assert.That(run.TryStartCombat(out _), Is.False);
            Assert.That(run.TryBuy(0, run.Offers[0]), Is.EqualTo(GrowthResult.Unavailable));
            Assert.That(run.TrySettleCombat(), Is.False);

            Finish(run.ActiveCombat);
            Assert.That(run.Gold, Is.Zero);
            Assert.That(run.TrySettleCombat(), Is.True);
            Assert.That(run.Gold, Is.EqualTo(14));
            Assert.That(run.TrySettleCombat(), Is.False);
            Assert.That(run.Gold, Is.EqualTo(14));
            Assert.That(run.TryBuy(0, run.Offers[0]), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.Gold, Is.EqualTo(2));
        }

        [Test]
        public void ShopPurchaseRefreshAndStaleClicksAreAtomic()
        {
            var run = MakeRun(startingGold: 30);
            var initialOffer = run.Offers[0];
            Assert.That(run.Offers, Has.Count.EqualTo(3));
            Assert.That(run.TryBuy(0, initialOffer), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.Offers[0], Is.Null);
            Assert.That(run.TryBuy(0, initialOffer), Is.EqualTo(GrowthResult.Unavailable));
            Assert.That(run.Rooms, Has.Count.EqualTo(6));

            var oldOffer = run.Offers[1];
            Assert.That(run.TryRefreshShop(), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.Offers.All(offer => offer != null), Is.True);
            Assert.That(run.TryBuy(1, oldOffer), Is.EqualTo(GrowthResult.Unavailable));
            Assert.That(run.Gold, Is.EqualTo(12));
            Assert.That(run.TryBuy(1, run.Offers[1]), Is.EqualTo(GrowthResult.Success));
            var freshOffer = run.Offers[0];
            Assert.That(run.TryRefreshShop(), Is.EqualTo(GrowthResult.InsufficientGold));
            Assert.That(run.TryBuy(0, freshOffer), Is.EqualTo(GrowthResult.InsufficientGold));
            Assert.That(run.Offers[0], Is.SameAs(freshOffer));
            Assert.That(run.Gold, Is.Zero);
        }

        [Test]
        public void RejectsFixedCollisionAndKeepsReplacedRoomAvailableForFreeReinstall()
        {
            var run = MakeRun(startingGold: 30);
            Assert.That(run.TryBuy(0, run.Offers[0]), Is.EqualTo(GrowthResult.Success));
            var bought = run.Rooms[5];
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
            Assert.That(run.TryBuy(0, run.Offers[0]), Is.EqualTo(GrowthResult.Success));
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
            int zoneDamage = 0;
            int firstRoom = 0;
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

        private DungeonRun MakeRun(RoomDefinition[] rooms = null, int startingGold = 0, int heroHealth = 90,
            CampaignRules campaign = null, PrestigeBonuses permanent = default)
        {
            rooms ??= CreateRooms();
            var definition = new DungeonDefinition(rooms, _cards, hand => hand == PokerHand.OnePair ? 1.5m : 1m,
                new HeroDefinition(heroHealth, 20, 10), 40, campaign != null ? 2 : 1, 2, new SuitEffectRules(0, 0.20m, 0, 0));
            var rarities = Enumerable.Range(0, 6).Select(i => new RarityRule(1 + i * 0.25m, (i + 1) * 10, i == 0 ? 1 : 0)).ToArray();
            var rules = new GrowthRules(rarities, new[] { new ShopRoom("가시의 방", 12, 12) },
                3, 6, 5, 6, 4, 10, 8, 0.20m, startingGold);
            var starting = rooms.Select((room, i) => new RoomInstance(i + 1, "가시의 방", RoomRarity.Common, room)).ToArray();
            var aceIndex = Array.FindIndex(_cards.Cards.ToArray(), card => card.CardId == "AS");
            return new DungeonRun(definition, rules, starting,
                (next, _) => new DungeonCombat(next, _ => new FixedRandom(0)), new FixedRandom(aceIndex), new FixedRandom(0),
                campaign, campaign == null ? null : new FixedRandom(0), permanent);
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
    }
}
