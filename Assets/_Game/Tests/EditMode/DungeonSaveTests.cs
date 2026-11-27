using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Growth;
using PokerDungeon.Domain.Poker;
using PokerDungeon.Infrastructure.Data;
using UnityEditor;
using UnityEngine;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class DungeonSaveTests
    {
        [Test]
        public void JsonRoundTripPreservesRoomsSlotsGoldOffersAndTheNextRandomDraw()
        {
            var data = AssetDatabase.LoadAssetAtPath<BasicDungeonDataAsset>(
                "Assets/_Game/Data/ScriptableObjects/BasicDungeonData.asset");
            var definition = data.LoadDefinition();
            var permanent = new PrestigeBonuses(150, 0, 0, 0, 0);
            var run = data.CreateRun(definition, permanent);
            Assert.That(run.TryExpand(), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryBuy(0, run.Offers[0]), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryPlace(6, 5), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryReforge(2), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryPromote(2), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryUpgradeHand(PokerHand.HighCard), Is.EqualTo(GrowthResult.Success));

            var json = JsonUtility.ToJson(new GameSaveData
            {
                Run = run.Capture(), Stones = 7, BestRound = 11,
                UpgradeLevels = new[] { 1, 2, 0, 0, 0 }, Options = new SavedOptions { Sound = false, Speed = 4 }
            });
            var save = JsonUtility.FromJson<GameSaveData>(json);
            var restored = data.CreateRun(definition, permanent);
            restored.Restore(save.Run);
            Assert.That(restored.Gold, Is.EqualTo(run.Gold));
            Assert.That(restored.GetSlot(6), Is.EqualTo(5));
            Assert.That(restored.GetRoomAt(1).Rarity, Is.EqualTo(RoomRarity.Uncommon));
            Assert.That(restored.GetRoomAt(1).Pool.GetEntries().Select(entry => entry.CardId),
                Is.EqualTo(run.GetRoomAt(1).Pool.GetEntries().Select(entry => entry.CardId)));
            Assert.That(restored.Offers[0], Is.Null);
            Assert.That(restored.GetHandMultiplier(PokerHand.HighCard), Is.EqualTo(1.20m));
            Assert.That(save.ReadProfile().BestRound, Is.EqualTo(11));
            Assert.That(save.ReadProfile().Stones, Is.EqualTo(7));
            Assert.That(save.Options.Speed, Is.EqualTo(4));
            Assert.That(save.Options.Sound, Is.False);
            Assert.That(run.TryRefreshShop(), Is.EqualTo(GrowthResult.Success));
            Assert.That(restored.TryRefreshShop(), Is.EqualTo(GrowthResult.Success));
            Assert.That(restored.Offers.Select(offer => (offer.Room.Name, offer.Room.Rarity, offer.Room.FixedCardId, offer.Price)),
                Is.EqualTo(run.Offers.Select(offer => (offer.Room.Name, offer.Room.Rarity, offer.Room.FixedCardId, offer.Price))));
        }

        [Test]
        public void BackupRecoversThePreviousSaveWhenTheLatestJsonIsCorrupt()
        {
            var path = Path.Combine(Path.GetTempPath(), $"PokerDungeon-{Guid.NewGuid():N}.json");
            try
            {
                var save = new GameSaveData { Stones = 3, UpgradeLevels = new int[5] };
                GameSaveStore.Write(path, save);
                save.Stones = 6;
                GameSaveStore.Write(path, save);
                Assert.That(GameSaveStore.Read(path).Stones, Is.EqualTo(6));
                File.WriteAllText(path, "broken JSON");
                Assert.That(GameSaveStore.Read(path).Stones, Is.EqualTo(3));
            }
            finally
            {
                foreach (var suffix in new[] { "", ".bak", ".tmp" })
                    if (File.Exists(path + suffix)) File.Delete(path + suffix);
            }
        }
    }
}
