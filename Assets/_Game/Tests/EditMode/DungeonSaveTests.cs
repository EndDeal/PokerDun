using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Combat;
using PokerDungeon.Application.Growth;
using PokerDungeon.Domain.Combat;
using PokerDungeon.Domain.Poker;
using PokerDungeon.Infrastructure.Data;
using UnityEditor;
using UnityEngine;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class DungeonSaveTests
    {
        [Test]
        public void JsonRoundTripPreservesRoomsSlotsInvestmentAndTheNextRandomDraw()
        {
            var data = AssetDatabase.LoadAssetAtPath<BasicDungeonDataAsset>(
                "Assets/_Game/Data/ScriptableObjects/BasicDungeonData.asset");
            var definition = data.LoadDefinition();
            var permanent = new PrestigeBonuses(150, 0, 0, 0, 0);
            var run = data.CreateRun(definition, permanent);
            Assert.That(run.TryExpand(), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryDrawRoom(out var first), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryDrawRoom(out var second), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryPlace(second.Id, 5), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryReforge(second.Id), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryPromote(second.Id), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TrySell(first.Id, out _), Is.EqualTo(GrowthResult.Success));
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
            Assert.That(restored.GetSlot(second.Id), Is.EqualTo(5));
            Assert.That(restored.GetRoomAt(5).Rarity, Is.EqualTo(run.GetRoomAt(5).Rarity));
            Assert.That(restored.GetRoomAt(5).InvestedGold, Is.EqualTo(run.GetRoomAt(5).InvestedGold));
            Assert.That(restored.GetRoomAt(5).FixedCardId, Is.EqualTo(run.GetRoomAt(5).FixedCardId));
            Assert.That(restored.GetRoomAt(5).Pool?.GetEntries().Select(entry => entry.CardId),
                Is.EqualTo(run.GetRoomAt(5).Pool?.GetEntries().Select(entry => entry.CardId)));
            Assert.That(restored.GetRoom(first.Id), Is.Null);
            Assert.That(restored.GetHandMultiplier(PokerHand.HighCard), Is.EqualTo(1.20m));
            Assert.That(save.ReadProfile().BestRound, Is.EqualTo(11));
            Assert.That(save.ReadProfile().Stones, Is.EqualTo(7));
            Assert.That(save.Options.Speed, Is.EqualTo(4));
            Assert.That(save.Options.Sound, Is.False);
            Assert.That(run.TryDrawRoom(out var originalNext), Is.EqualTo(GrowthResult.Success));
            Assert.That(restored.TryDrawRoom(out var restoredNext), Is.EqualTo(GrowthResult.Success));
            Assert.That((restoredNext.Id, restoredNext.Name, restoredNext.Rarity, restoredNext.FixedCardId),
                Is.EqualTo((originalNext.Id, originalNext.Name, originalNext.Rarity, originalNext.FixedCardId)));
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

        [Test]
        public void LegacySaveWithoutNewV04FieldsRestoresSafely()
        {
            var data = AssetDatabase.LoadAssetAtPath<BasicDungeonDataAsset>(
                "Assets/_Game/Data/ScriptableObjects/BasicDungeonData.asset");
            var definition = data.LoadDefinition();
            var run = data.CreateRun(definition);
            Assert.That(run.TryDrawRoom(out var room), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryPlace(room.Id, 0), Is.EqualTo(GrowthResult.Success));
            var json = JsonUtility.ToJson(new GameSaveData
            {
                Run = run.Capture(), Stones = 2, BestRound = 4,
                UpgradeLevels = new int[5], Options = new SavedOptions { Sound = true, Speed = 1 }
            });
            var legacyJson = json
                .Replace($"\"DrawCount\":{run.DrawCount},", "")
                .Replace($"\"GrandChampionsDefeated\":{run.GrandChampionsDefeated},", "");
            var save = JsonUtility.FromJson<GameSaveData>(legacyJson);
            var restored = data.CreateRun(definition);
            restored.Restore(save.Run);
            Assert.That(restored.Gold, Is.EqualTo(run.Gold));
            Assert.That(restored.GetRoomAt(0)?.Id, Is.EqualTo(room.Id));
            Assert.That(restored.DrawCount, Is.Zero);
            Assert.That(restored.GrandChampionsDefeated, Is.Zero);
            Assert.That(restored.CurrentDrawPrice, Is.EqualTo(10));
        }

        [Test]
        public void OlderCloneAndSpecialHandSaveKeepsOwnedRoomsOffersAndStandardUpgrades()
        {
            var data = AssetDatabase.LoadAssetAtPath<BasicDungeonDataAsset>(
                "Assets/_Game/Data/ScriptableObjects/BasicDungeonData.asset");
            var definition = data.LoadDefinition();
            var save = data.CreateRun(definition).Capture();
            save.Gold = 90;
            save.Round = 11;
            save.LastRoomId = 1;
            save.Slots[0] = 1;
            save.Rooms = new[]
            {
                new RoomSnapshot { Id = 1, Name = "복제의 방", BaseAttack = 18, FixedCard = "AS",
                    Rarity = (int)RoomRarity.Rare, Effect = 4, EffectAmount = "0", InvestedGold = 32 }
            };
            save.HandLevels[(int)PokerHand.HighCard] = 2;
            save.HandMultipliers[(int)PokerHand.HighCard] = "1.44";
            save.HandLevels = save.HandLevels.Concat(new[] { 7, 8, 9 }).ToArray();
            save.HandMultipliers = save.HandMultipliers.Concat(new[] { "65", "80", "100" }).ToArray();
            save.HasMerchant = true;
            save.MerchantRoom = new OfferSnapshot
            {
                Price = 32, Room = new RoomSnapshot { Name = "복제의 방", BaseAttack = 18, FixedCard = "KD",
                    Rarity = (int)RoomRarity.Rare, Effect = 4, EffectAmount = "0" }
            };
            var restored = data.CreateRun(definition);
            restored.Restore(JsonUtility.FromJson<DungeonRunSnapshot>(JsonUtility.ToJson(save)));
            var room = restored.GetRoomAt(0);
            Assert.That((room.Id, room.Name, room.FixedCardId, room.Rarity, room.InvestedGold, room.Effect.Kind, room.Effect.Amount),
                Is.EqualTo((1, "폭발의 방", "AS", RoomRarity.Rare, 32L, RoomEffectKind.Explosion, 0.15m)));
            Assert.That(restored.MerchantRoom.Room.Effect.Kind, Is.EqualTo(RoomEffectKind.Explosion));
            Assert.That(restored.MerchantRoom.Price, Is.EqualTo(32));
            Assert.That(restored.Gold, Is.EqualTo(90));
            Assert.That(restored.Round, Is.EqualTo(11));
            Assert.That(restored.GetHandLevel(PokerHand.HighCard), Is.EqualTo(2));
            Assert.That(restored.GetHandMultiplier(PokerHand.HighCard), Is.EqualTo(1.44m));
            Assert.That(restored.Capture().HandLevels, Has.Length.EqualTo(10));
            Assert.That(restored.TryStartCombat(out _), Is.True);
            AdvanceToFirstReveal(restored);
            Assert.That(restored.ActiveCombat.Events.Any(item => item.Kind == CombatEventKind.Explosion), Is.True);
        }

        [Test]
        public void RestoringPendingWaveUsesTheSavedRunSeedEvenWhenTheNewInstanceHasAnotherSeed()
        {
            var data = AssetDatabase.LoadAssetAtPath<BasicDungeonDataAsset>(
                "Assets/_Game/Data/ScriptableObjects/BasicDungeonData.asset");
            var definition = data.LoadDefinition();
            var run = data.CreateRun(definition, runSeed: 0);
            Assert.That(run.TryDrawRoom(out var room), Is.EqualTo(GrowthResult.Success));
            Assert.That(run.TryPlace(room.Id, 0), Is.EqualTo(GrowthResult.Success));
            var layout = run.Capture();
            layout.Rooms[0].FixedCard = null;
            layout.Rooms[0].PoolId = "seed-test";
            layout.Rooms[0].Pool = definition.Cards.Cards.Take(4)
                .Select(card => new PoolCardSnapshot { Id = card.CardId, Weight = 1 }).ToArray();
            run = data.CreateRun(definition, runSeed: 0);
            run.Restore(layout);
            Assert.That(run.TryStartCombat(out _), Is.True);
            var saved = JsonUtility.FromJson<DungeonRunSnapshot>(JsonUtility.ToJson(run.Capture()));
            Assert.That(saved.HasRunSeed, Is.True);
            Assert.That(saved.RunSeed, Is.Zero);
            var expected = AdvanceToFirstReveal(run);

            var restored = data.CreateRun(definition, runSeed: 8000);
            restored.Restore(saved);
            Assert.That(restored.ActiveWaves.Single().Round, Is.EqualTo(1));
            Assert.That(restored.Capture().RunSeed, Is.Zero);
            Assert.That(AdvanceToFirstReveal(restored), Is.EqualTo(expected));
        }

        private static string AdvanceToFirstReveal(DungeonRun run)
        {
            var wave = run.ActiveWaves.Single();
            Assert.That(run.TryAdvanceWave(wave), Is.True);
            Assert.That(run.TryAdvanceWave(wave), Is.True);
            return wave.Combat.Events.Single(item => item.Kind == CombatEventKind.CardRevealed).Card.CardId;
        }
    }
}
