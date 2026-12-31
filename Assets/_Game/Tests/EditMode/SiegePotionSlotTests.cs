using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegePotionSlotTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private string _json;

        [OneTimeSetUp]
        public void LoadBalance() => _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        private static void Visit(SiegeRun run, int wave)
        {
            if (run.Wave == 1) run.Choose(run.Offer[0]);
            typeof(SiegeRun).GetProperty("Wave").SetValue(run, wave);
            typeof(SiegeRun).GetProperty("Mana").SetValue(run, 200);
            typeof(SiegeRun).GetMethod("BeginWave", Private).Invoke(run, null);
        }

        private static SiegePotion[] Slots(SiegeRun run) => Enumerable.Range(0, 3).Select(run.PotionAt).ToArray();

        // Isolate effects from the merchant rotation. Inventory placement is tested through actual purchases.
        private SiegeRun Battle(int wave, params SiegePotion[] items)
        {
            var run = SiegeRun.Create(0, _json);
            if (wave == 1) run.Choose(run.Offer[0]);
            else
            {
                Visit(run, wave);
                run.Choose(-1);
            }
            var slots = (SiegePotion[])typeof(SiegeRun).GetField("_potions", Private).GetValue(run);
            Array.Clear(slots, 0, slots.Length);
            items.CopyTo(slots, 0);
            run.Reveal(-1);
            run.Fight();
            Assert.That(run.Phase, Is.EqualTo("battle"));
            return run;
        }

        private static void Health(SiegeUnit unit, int hp, int max = 100)
        {
            typeof(SiegeUnit).GetProperty("MaxHp").SetValue(unit, max);
            typeof(SiegeUnit).GetProperty("Hp").SetValue(unit, hp);
        }

        [TestCase(SiegePotion.Fire)]
        [TestCase(SiegePotion.Lightning)]
        [TestCase(SiegePotion.Acid)]
        public void LastKillBetweenTicksStopsTheHourglass(SiegePotion item)
        {
            var run = Battle(1, item, SiegePotion.Guard);
            var allies = run.Units.Where(u => u.Ally).ToArray();
            foreach (var ally in allies) Health(ally, 20);
            var foes = run.Units.Where(u => !u.Ally).ToArray();
            Assert.That(foes.Length, Is.Positive);
            foreach (var enemy in foes) Health(enemy, 1);
            var units = (List<SiegeUnit>)typeof(SiegeRun).GetField("_units", Private).GetValue(run);
            units.RemoveAll(u => !u.Ally && u != foes[0]);
            var relics = (List<int>)typeof(SiegeRun).GetField("_relics", Private).GetValue(run);
            if (!relics.Contains(2)) relics.Add(2);
            typeof(SiegeRun).GetField("_elapsed", Private).SetValue(run, 3.999d);
            Assert.That(run.UsePotion(1), Is.True);
            Assert.That(run.UsePotion(0), Is.True);
            Assert.That(run.PotionSecondsLeft, Is.Zero);
            run.Tick(.1f);
            Assert.That(run.Phase, Is.EqualTo("battle"));
            Assert.That(allies.All(u => u.Hp == 20), Is.True);
            run.Tick(2f);
            Assert.That(run.Wave, Is.EqualTo(2));
        }

        private static void CheckCue(SiegeCue cue, string kind, SiegeUnit target, int amount)
        {
            Assert.That(cue.Kind, Is.EqualTo(kind));
            Assert.That(cue.ActorId, Is.EqualTo(target.Id));
            Assert.That(cue.TargetId, Is.EqualTo(target.Id));
            Assert.That(cue.Amount, Is.EqualTo(amount));
        }

        [TestCase(0, SiegePotion.Guard)]
        [TestCase(1, SiegePotion.Fire)]
        [TestCase(2, SiegePotion.Frost)]
        [TestCase(3, SiegePotion.Heal)]
        [TestCase(5, SiegePotion.Lightning)]
        [TestCase(10, SiegePotion.Acid)]
        public void EverySixVisitsCoverAllKindsWithoutChangingOtherStreams(int seed, SiegePotion first)
        {
            var run = SiegeRun.Create(seed, _json);
            var control = SiegeRun.Create(seed, _json);
            Assert.That(run.ShopPotion, Is.EqualTo(SiegePotion.None));
            var offers = new List<SiegePotion>();
            for (int wave = 5; wave <= 50; wave += 5)
            {
                Visit(run, wave);
                Visit(control, wave);
                var item = run.ShopPotion;
                offers.Add(item);
                for (int read = 0; read < 20; read++) Assert.That(run.ShopPotion, Is.EqualTo(item));
                Assert.That(run.Offer, Is.EqualTo(control.Offer));
                Assert.That(run.SaleSlot, Is.EqualTo(control.SaleSlot));
                Assert.That(run.CurrentPotionPrice, Is.EqualTo(control.CurrentPotionPrice));
                run.Choose(-1);
                control.Choose(-1);
                Assert.That(run.ShopPotion, Is.EqualTo(SiegePotion.None));
                run.Reveal(-1);
                control.Reveal(-1);
                Assert.That(run.Cards, Is.EqualTo(control.Cards));
                Assert.That(run.Summons, Is.EqualTo(control.Summons));
            }
            Assert.That(offers[0], Is.EqualTo(first));
            for (int i = 0; i <= offers.Count - 6; i++)
                Assert.That(offers.Skip(i).Take(6), Is.EquivalentTo(new[] { SiegePotion.Guard, SiegePotion.Heal,
                    SiegePotion.Fire, SiegePotion.Lightning, SiegePotion.Acid, SiegePotion.Frost }));
        }

        [Test]
        public void MixedInventoryKeepsItsHolesAndRefillsFromTheLeft()
        {
            var run = SiegeRun.Create(1, _json);
            Assert.That(Slots(run), Is.EqualTo(new[] { SiegePotion.Guard, SiegePotion.None, SiegePotion.None }));
            foreach (int wave in new[] { 5, 10 })
            {
                Visit(run, wave);
                int price = run.CurrentPotionPrice;
                Assert.That(run.BuyPotion(), Is.True);
                Assert.That(run.Mana, Is.EqualTo(200 - price));
                Assert.That(run.BuyPotion(), Is.False);
                run.Choose(-1);
            }
            Assert.That(Slots(run), Is.EqualTo(new[] { SiegePotion.Guard, SiegePotion.Fire, SiegePotion.Heal }));
            Assert.That(run.UsePotion(1), Is.False);
            run.Reveal(-1);
            Assert.That(run.UsePotion(1), Is.False);
            run.Fight();
            Assert.That(run.UsePotion(1), Is.True);
            Assert.That(run.UsePotion(1), Is.False);
            Assert.That(Slots(run), Is.EqualTo(new[] { SiegePotion.Guard, SiegePotion.None, SiegePotion.Heal }));
            Assert.That(run.Potions, Is.EqualTo(2));
            Visit(run, 15);
            Assert.That(run.BuyPotion(), Is.True);
            Assert.That(Slots(run), Is.EqualTo(new[] { SiegePotion.Guard, SiegePotion.Frost, SiegePotion.Heal }));
            Assert.That(run.Potions, Is.EqualTo(3));
            var replay = SiegeRun.Create(1, _json);
            Assert.That(Slots(replay), Is.EqualTo(new[] { SiegePotion.Guard, SiegePotion.None, SiegePotion.None }));
        }

        [Test]
        public void HealOnlySpendsOnWoundsAndReportsActualCappedRecovery()
        {
            var run = Battle(1, SiegePotion.Heal, SiegePotion.Heal, SiegePotion.Guard);
            var cues = new List<SiegeCue>();
            run.Cue += cues.Add;
            int mana = run.Mana;
            var allies = run.Units.Where(u => u.Ally).ToArray();
            var foes = run.Units.Where(u => !u.Ally).ToArray();
            int[] before = foes.Select(x => x.Hp).ToArray();
            Assert.That(run.CanUsePotionAt(0), Is.False);
            Assert.That(run.UsePotion(0), Is.False);
            Assert.That(run.Potions, Is.EqualTo(3));
            Assert.That(run.UsePotion(), Is.True, "Skip healing at full health and spend guard.");
            Assert.That(run.PotionAt(2), Is.EqualTo(SiegePotion.None));
            Health(allies[0], 1, 101);
            Health(allies[1], 97);
            Assert.That(run.UsePotion(1), Is.True);
            Assert.That(allies[0].Hp, Is.EqualTo(20));
            Assert.That(allies[1].Hp, Is.EqualTo(100));
            Assert.That(foes.Select(x => x.Hp), Is.EqualTo(before));
            Assert.That(cues.Count, Is.EqualTo(2));
            CheckCue(cues[0], "potionHeal", allies[0], 19);
            CheckCue(cues[1], "potionHeal", allies[1], 3);
            Health(allies[0], 0);
            Assert.That(run.UsePotion(0), Is.False);
            Assert.That(run.Mana, Is.EqualTo(mana));
            Assert.That(run.Potions, Is.EqualTo(1));
        }

        [Test]
        public void FireTargetsMaximumHealthAndClampsOverkillWithoutAMonsterAttacker()
        {
            var run = Battle(1, SiegePotion.Fire, SiegePotion.Fire);
            var owned = (List<int>)typeof(SiegeRun).GetField("_relics", Private).GetValue(run);
            owned.Add(20);
            var cues = new List<SiegeCue>();
            run.Cue += cues.Add;
            int mana = run.Mana;
            var foes = run.Units.Where(u => !u.Ally).ToArray();
            foreach (var foe in foes) Health(foe, 100);
            Health(foes[2], 2, 200);
            Assert.That(run.UsePotion(1), Is.True);
            CheckCue(cues.Single(), "potionFire", foes[2], 2);
            Assert.That(run.Mana, Is.EqualTo(mana + 8));
            Assert.That(run.UsePotion(0), Is.True);
            CheckCue(cues[1], "potionFire", foes[0], 45);
            Assert.That(foes.Select(u => u.Hp), Is.EqualTo(new[] { 55, 100, 0, 100 }));
            run.Tick(.02f);
            Assert.That(run.Mana, Is.EqualTo(mana + 8));
            Assert.That(run.Units.Contains(foes[2]), Is.False);
        }

        [Test]
        public void LightningTakesThreeDistinctCurrentHealthLeadersBeforeAnyDamage()
        {
            var run = Battle(1, SiegePotion.Lightning);
            var foes = run.Units.Where(u => !u.Ally).ToArray();
            Health(foes[0], 10, 800);
            Health(foes[1], 200, 200);
            Health(foes[2], 50);
            Health(foes[3], 50);
            var cues = new List<SiegeCue>();
            run.Cue += cues.Add;
            Assert.That(run.UsePotion(0), Is.True);
            Assert.That(cues.Count, Is.EqualTo(3));
            CheckCue(cues[0], "potionLightning", foes[1], 50);
            CheckCue(cues[1], "potionLightning", foes[2], 25);
            CheckCue(cues[2], "potionLightning", foes[3], 25);
            Assert.That(foes.Select(u => u.Hp), Is.EqualTo(new[] { 10, 150, 25, 25 }));
        }

        [TestCase(SiegePotion.Fire, "potionFire", 90)]
        [TestCase(SiegePotion.Lightning, "potionLightning", 50)]
        [TestCase(SiegePotion.Acid, "potionAcid", 28)]
        public void AllBossFormsResistHalfOfDirectPotionDamage(SiegePotion item, string effect, int damage)
        {
            foreach (int wave in new[] { 10, 20, 30, 40, 50 })
            {
                var run = Battle(wave, item);
                var boss = run.Units.Single(u => u.Key == "king");
                foreach (var enemy in run.Units.Where(u => !u.Ally)) Health(enemy, 0);
                Health(boss, 400, 400);
                var cues = new List<SiegeCue>();
                run.Cue += cues.Add;
                Assert.That(run.UsePotion(0), Is.True);
                CheckCue(cues.Single(), effect, boss, damage);
                Assert.That(boss.Hp, Is.EqualTo(400 - damage));
            }
        }

        [TestCase(10)]
        [TestCase(30)]
        [TestCase(50)]
        public void AcidPaysEachKillOnceAndTheBossStillGivesOneReward(int wave)
        {
            var run = Battle(wave, SiegePotion.Acid, SiegePotion.Fire, SiegePotion.Guard);
            var owned = (List<int>)typeof(SiegeRun).GetField("_relics", Private).GetValue(run);
            owned.Add(9);
            owned.Add(20);
            var foes = run.Units.Where(u => !u.Ally).ToArray();
            foreach (var enemy in foes) Health(enemy, 2);
            var cues = new List<SiegeCue>();
            var triggers = new List<SiegeRelicCue>();
            run.Cue += cues.Add;
            run.RelicTriggered += triggers.Add;
            int mana = run.Mana + 20 + (foes.Length - 1) * 8;
            Assert.That(run.UsePotion(0), Is.True);
            Assert.That(cues.Count, Is.EqualTo(foes.Length));
            for (int i = 0; i < foes.Length; i++) CheckCue(cues[i], "potionAcid", foes[i], 2);
            Assert.That(run.Mana, Is.EqualTo(mana));
            Assert.That(run.CrownActive, Is.True);
            Assert.That(run.BossTelegraph, Is.Null);
            Assert.That(triggers.Single().RelicId, Is.EqualTo(9));
            Assert.That(run.CanUsePotion, Is.False);
            Assert.That(run.UsePotion(2), Is.False);
            run.Tick(120f);
            Assert.That(run.EliteReward, Is.True);
            Assert.That(run.Mana, Is.EqualTo(mana));
            Assert.That(run.Offer.Count, Is.EqualTo(3));
            Assert.That(run.ShopPotion, Is.EqualTo(SiegePotion.None));
            Assert.That(run.UsePotion(1), Is.False);
            var reward = run.Offer[0];
            run.Choose(reward);
            run.Choose(reward);
            Assert.That(run.Phase, Is.EqualTo(wave == 50 ? "won" : "draw"));
            Assert.That(run.Relics.Count(i => i == reward), Is.EqualTo(1));
            Assert.That(run.Mana, Is.EqualTo(mana));
            Assert.That(run.Potions, Is.EqualTo(2));
        }

        [TestCase(30)]
        [TestCase(50)]
        public void FrostStopsEnemyMovementAndBossCastsForNinetyStepsButNotGuardOrAllies(int wave)
        {
            var run = Battle(wave, SiegePotion.Frost, SiegePotion.Frost, SiegePotion.Guard);
            var foes = run.Units.Where(u => !u.Ally).ToArray();
            foreach (var unit in run.Units)
                typeof(SiegeUnit).GetProperty("Cooldown", Private).SetValue(unit, 30d);
            var initial = foes.Select(u => (u.X, u.Y)).ToArray();
            var ally = run.Units.First(u => u.Ally);
            var cues = new List<SiegeCue>();
            run.Cue += cues.Add;
            Assert.That(run.UsePotion(0), Is.True);
            Assert.That(run.UsePotion(1), Is.False);
            Assert.That(run.UsePotion(), Is.True);
            Assert.That(run.PotionAt(2), Is.EqualTo(SiegePotion.None));
            Assert.That(cues.Count, Is.EqualTo(foes.Length));
            for (int i = 0; i < foes.Length; i++) CheckCue(cues[i], "potionFrost", foes[i], 0);
            run.Tick(0f);
            Assert.That(run.FrostSecondsLeft, Is.EqualTo(1.5));
            run.Tick(89.1f / 72);
            Assert.That(run.FrostSecondsLeft, Is.EqualTo(1d / 60).Within(1e-8));
            Assert.That(run.UsePotion(1), Is.False);
            run.Tick(1f / 72);
            Assert.That(run.FrostSecondsLeft, Is.Zero);
            Assert.That(run.PotionSecondsLeft, Is.EqualTo(1.5).Within(1e-8));
            Assert.That(run.BossProgress, Is.Zero);
            Assert.That(foes.Select(u => (u.X, u.Y)), Is.EqualTo(initial));
            var cooldown = typeof(SiegeUnit).GetProperty("Cooldown", Private);
            Assert.That((double)cooldown.GetValue(ally), Is.LessThan(30d));
            Assert.That(foes.All(u => (double)cooldown.GetValue(u) == 30d), Is.True);
            run.Tick(1f / 72);
            Assert.That(run.BossProgress, Is.Positive);
            Assert.That(run.UsePotion(1), Is.True);
            foreach (var foe in foes) Health(foe, 0);
            run.Tick(.1f);
            Assert.That(run.FrostSecondsLeft, Is.Zero);
            Assert.That(run.PotionSecondsLeft, Is.Zero);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void InvalidSlotsAndConcludedBattlesCannotConsumePotions(bool wipe)
        {
            var run = Battle(10, SiegePotion.Guard, SiegePotion.Frost, SiegePotion.Fire);
            foreach (int slot in new[] { -1, 3, int.MaxValue })
            {
                Assert.That(run.PotionAt(slot), Is.EqualTo(SiegePotion.None));
                Assert.That(run.CanUsePotionAt(slot), Is.False);
                Assert.That(run.UsePotion(slot), Is.False);
            }
            if (wipe)
            {
                foreach (var ally in run.Units.Where(u => u.Ally)) Health(ally, 0);
            }
            else Health(run.Units.Single(u => u.Key == "king"), 0);
            Assert.That(run.CanUsePotion, Is.False);
            for (int slot = 0; slot < 3; slot++) Assert.That(run.UsePotion(slot), Is.False);
            Assert.That(run.Potions, Is.EqualTo(3));
        }

        [TestCase("PotionCapacity", "4")]
        [TestCase("PotionHeal", "0")]
        [TestCase("PotionFire", "1.01")]
        [TestCase("LightningTargets", "0")]
        [TestCase("PotionLightning", "-0.2")]
        [TestCase("PotionAcid", "0")]
        [TestCase("PotionBossScale", "2")]
        [TestCase("FrostSeconds", "-1")]
        public void InvalidPotionDataFailsAtLoad(string field, string value)
        {
            int start = _json.IndexOf("\"" + field + "\"", StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThan(0));
            int colon = _json.IndexOf(':', start) + 1;
            int comma = _json.IndexOf(',', colon);
            Assert.Throws<InvalidDataException>(() =>
                SiegeBalance.Parse(_json.Remove(colon, comma - colon).Insert(colon, value)));
        }
    }
}
