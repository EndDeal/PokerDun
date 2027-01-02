using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;
using PokerDungeon.Infrastructure;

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
        private SiegeRun Prepare(int wave, params SiegePotion[] items)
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
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            return run;
        }

        private SiegeRun Battle(int wave, params SiegePotion[] items)
        {
            var run = Prepare(wave, items);
            run.Fight();
            Assert.That(run.Phase, Is.EqualTo("battle"));
            return run;
        }

        private static void Health(SiegeUnit unit, int hp, int max = 100)
        {
            typeof(SiegeUnit).GetProperty("MaxHp").SetValue(unit, max);
            typeof(SiegeUnit).GetProperty("Hp").SetValue(unit, hp);
        }

        private static void ReserveBackwards(SiegeRun run)
        {
            for (int slot = 2; slot >= 0; slot--)
            {
                Assert.That(run.TogglePotionReservation(slot), Is.True);
                Assert.That(run.IsPotionReserved(slot), Is.True);
            }
        }

        [TestCase(SiegePotion.Guard)]
        [TestCase(SiegePotion.Frost)]
        public void FullHealthAndDuplicateTimersKeepTheirBottles(SiegePotion timed)
        {
            var run = Prepare(1, SiegePotion.Heal, timed, timed);
            ReserveBackwards(run);
            run.Fight();
            Assert.That(Enumerable.Range(0, 3).Select(run.OpeningPotionAt),
                Is.EqualTo(new[] { SiegePotion.None, timed, SiegePotion.None }));
            Assert.That(Slots(run), Is.EqualTo(new[] { SiegePotion.Heal, SiegePotion.None, timed }));
            Assert.That(run.UsePotion(2), Is.False);
            var ally = run.Units.First(u => u.Ally);
            Health(ally, 10);
            Assert.That(run.UsePotion(0), Is.True);
            Assert.That(ally.Hp, Is.GreaterThan(10));
            Assert.That(run.OpeningPotionAt(0), Is.EqualTo(SiegePotion.None));
        }

        [Test]
        public void OpeningKillSkipsLaterReservationsAndClearsThemForTheNextWave()
        {
            var run = Prepare(1, SiegePotion.Acid, SiegePotion.Guard, SiegePotion.Fire);
            foreach (var enemy in run.Units.Where(u => !u.Ally)) Health(enemy, 1);
            ReserveBackwards(run);
            run.Fight();
            Assert.That(Enumerable.Range(0, 3).Select(run.OpeningPotionAt),
                Is.EqualTo(new[] { SiegePotion.Acid, SiegePotion.None, SiegePotion.None }));
            Assert.That(Slots(run), Is.EqualTo(new[] { SiegePotion.None, SiegePotion.Guard, SiegePotion.Fire }));
            Assert.That(run.PotionSecondsLeft, Is.Zero);
            run.Tick(2f);
            Assert.That(run.Wave, Is.EqualTo(2));
            run.Reveal(-1);
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            Assert.That(Enumerable.Range(0, 3).Any(run.IsPotionReserved), Is.False);
            run.Fight();
            Assert.That(Enumerable.Range(0, 3).Select(run.OpeningPotionAt), Is.All.EqualTo(SiegePotion.None));
            Assert.That(run.Potions, Is.EqualTo(2));
        }

        [Test]
        public void OpeningDamageRunsInBeltOrderGrantsEmptyBeltOnceAndPersistsSeparately()
        {
            var run = Prepare(1, SiegePotion.Fire, SiegePotion.Lightning, SiegePotion.Acid);
            var foes = run.Units.Where(u => !u.Ally).ToArray();
            foreach (var enemy in foes) Health(enemy, 100);
            var relics = (List<int>)typeof(SiegeRun).GetField("_relics", Private).GetValue(run);
            if (!relics.Contains(55)) relics.Add(55);
            int mana = run.Mana;
            var cues = new List<SiegeCue>();
            run.Cue += cues.Add;
            ReserveBackwards(run);
            Assert.That(cues, Is.Empty);
            Assert.That(run.Mana, Is.EqualTo(mana));
            run.Fight();
            run.Fight();
            var hits = cues.Where(c => c.Kind.StartsWith("potion", StringComparison.Ordinal)).ToArray();
            Assert.That(hits.Select(c => c.Kind).Distinct(),
                Is.EqualTo(new[] { "potionFire", "potionLightning", "potionAcid" }));
            int damage = foes.Sum(u => 100 - u.Hp);
            Assert.That(hits.Sum(c => c.Amount), Is.EqualTo(damage));
            Assert.That(run.Potions, Is.Zero);
            Assert.That(run.Mana, Is.EqualTo(mana + SiegeBalance.Parse(_json).BottleMana));

            // Settle before any combat tick so the only damage came from the opening bottles.
            typeof(SiegeRun).GetProperty("Phase").SetValue(run, "lost");
            var history = new SiegeHistory();
            Assert.That(history.Add(run, DateTime.Now), Is.True);
            string path = Path.Combine("Temp", "SiegeOpening-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                Assert.That(new SiegeHistoryStore(path).Save(history), Is.True);
                var record = new SiegeHistoryStore(path).Load().Records.Single();
                Assert.That(record.PotionDamage, Is.EqualTo(damage));
                Assert.That(record.Fighters, Is.Not.Empty);
                Assert.That(record.Fighters.Sum(f => f.Dealt), Is.Zero);
            }
            finally { File.Delete(path); }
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
        [TestCase(7, SiegePotion.Fire)]
        [TestCase(10, SiegePotion.Frost)]
        [TestCase(1, SiegePotion.Heal)]
        [TestCase(2, SiegePotion.Lightning)]
        [TestCase(4, SiegePotion.Acid)]
        [TestCase(17, SiegePotion.Rage)]
        [TestCase(6, SiegePotion.Regen)]
        public void EveryEightVisitsCoverAllKindsWithoutChangingOtherStreams(int seed, SiegePotion first)
        {
            var run = SiegeRun.Create(seed, _json);
            var control = SiegeRun.Create(seed, _json);
            Assert.That(run.ShopPotion, Is.EqualTo(SiegePotion.None));
            var offers = new List<SiegePotion>();
            for (int wave = 5; wave <= 50; wave += 5)
            {
                Visit(run, wave);
                Visit(control, wave);
                var items = Enumerable.Range(0, 3).Select(run.ShopPotionAt).ToArray();
                Assert.That(items, Has.No.Member(SiegePotion.None));
                Assert.That(items.Distinct().Count(), Is.EqualTo(3));
                Assert.That(run.ShopPotion, Is.EqualTo(items[0]));
                offers.Add(items[0]);
                for (int read = 0; read < 20; read++)
                    Assert.That(Enumerable.Range(0, 3).Select(run.ShopPotionAt), Is.EqualTo(items));
                Assert.That(Enumerable.Range(0, 3).Select(control.ShopPotionAt), Is.EqualTo(items));
                Assert.That(Enumerable.Range(0, 3).Select(run.PotionPriceAt),
                    Is.EqualTo(Enumerable.Range(0, 3).Select(control.PotionPriceAt)));
                Assert.That(run.Offer, Is.EqualTo(control.Offer));
                Assert.That(run.SaleSlot, Is.EqualTo(control.SaleSlot));
                Assert.That(run.CurrentPotionPrice, Is.EqualTo(control.CurrentPotionPrice));
                run.Choose(-1);
                control.Choose(-1);
                Assert.That(run.ShopPotion, Is.EqualTo(SiegePotion.None));
                Assert.That(Enumerable.Range(0, 3).Select(run.ShopPotionAt), Is.All.EqualTo(SiegePotion.None));
                run.Reveal(-1);
                control.Reveal(-1);
                Assert.That(run.Cards, Is.EqualTo(control.Cards));
                Assert.That(run.Summons, Is.EqualTo(control.Summons));
            }
            Assert.That(offers[0], Is.EqualTo(first));
            for (int i = 0; i <= offers.Count - 8; i++)
                Assert.That(offers.Skip(i).Take(8), Is.EquivalentTo(new[] { SiegePotion.Guard, SiegePotion.Heal,
                    SiegePotion.Fire, SiegePotion.Lightning, SiegePotion.Acid, SiegePotion.Frost,
                    SiegePotion.Rage, SiegePotion.Regen }));
        }

        [TestCase(0, 0, 1, 2)]
        [TestCase(1, 0, 2, 1)]
        [TestCase(5, 1, 0, 2)]
        [TestCase(26, 1, 2, 0)]
        [TestCase(33, 2, 0, 1)]
        [TestCase(40, 2, 1, 0)]
        public void EveryBottleOrderFitsAnEmptyBeltAndStillAllowsOneRelic(int seed, int first, int second, int third)
        {
            var run = SiegeRun.Create(seed, _json);
            Visit(run, 5);
            Assert.That(run.SellPotion(0), Is.True);
            Assert.That(run.Mana, Is.EqualTo(212));
            var order = new[] { first, second, third };
            var stock = Enumerable.Range(0, 3).Select(run.ShopPotionAt).ToArray();
            int mana = run.Mana;
            for (int i = 0; i < 3; i++)
            {
                int slot = order[i];
                mana -= run.PotionPriceAt(slot);
                Assert.That(run.CanBuyPotionAt(slot), Is.True);
                Assert.That(run.BuyPotion(slot), Is.True);
                Assert.That(run.BoughtPotion, Is.True);
                Assert.That(run.BuyPotion(slot), Is.False);
                Assert.That(run.Mana, Is.EqualTo(mana));
                Assert.That(run.Potions, Is.EqualTo(i + 1));
                Assert.That(Slots(run).Take(i + 1), Is.EqualTo(order.Take(i + 1).Select(j => stock[j])));
                for (int j = 0; j < 3; j++)
                {
                    Assert.That(run.ShopPotionAt(order[j]), Is.EqualTo(stock[order[j]]));
                    Assert.That(run.BoughtPotionAt(order[j]), Is.EqualTo(j <= i));
                    Assert.That(run.CanBuyPotionAt(order[j]), Is.EqualTo(j > i));
                }
                Assert.That(run.CanBuyPotion, Is.EqualTo(run.CanBuyPotionAt(0)));
            }
            int relic = run.Offer[0];
            mana -= run.RelicPrice(relic);
            Assert.That(run.BuyRelic(relic), Is.True);
            Assert.That(run.BuyRelic(run.Offer[1]), Is.False);
            Assert.That(run.Mana, Is.EqualTo(mana));
            run.Choose(-1);
            Assert.That(Slots(run), Is.EqualTo(order.Select(i => stock[i])));
            Assert.That(run.BoughtPotion, Is.False);
            Visit(run, 10);
            for (int i = 0; i < 3; i++)
            {
                Assert.That(run.BoughtPotionAt(i), Is.False);
                Assert.That(run.CanBuyPotionAt(i), Is.False, "A new shop cannot overflow a full belt.");
                Assert.That(run.BuyPotion(i), Is.False);
                Assert.That(run.PotionSellPriceAt(i), Is.EqualTo(12));
                Assert.That(run.SellPotion(i), Is.True);
                Assert.That(run.CanBuyPotionAt(i), Is.True);
                Assert.That(run.BuyPotion(i), Is.True);
                Assert.That(run.PotionAt(i), Is.EqualTo(run.ShopPotionAt(i)));
            }
        }

        [TestCase(26, 0)]
        [TestCase(33, 1)]
        [TestCase(40, 2)]
        public void DiscountedBottleUsesExactBalanceAndSellingItDoesNotRestock(int seed, int sale)
        {
            var run = SiegeRun.Create(seed, _json);
            Visit(run, 5);
            var mana = typeof(SiegeRun).GetProperty("Mana");
            mana.SetValue(run, 17);
            Assert.That(run.SaleSlot, Is.EqualTo(3 + sale));
            var stock = Enumerable.Range(0, 3).Select(run.ShopPotionAt).ToArray();
            for (int i = 0; i < 3; i++)
            {
                Assert.That(run.CanBuyPotionAt(i), Is.False);
                Assert.That(run.BuyPotion(i), Is.False);
            }
            Assert.That(run.Mana, Is.EqualTo(17));
            Assert.That(run.BoughtPotion, Is.False);
            mana.SetValue(run, 18);
            int fullPrice = (sale + 1) % 3;
            Assert.That(run.BuyPotion(fullPrice), Is.False);
            Assert.That(run.BuyPotion(sale), Is.True);
            Assert.That(run.PotionAt(1), Is.EqualTo(stock[sale]));
            Assert.That(run.Mana, Is.Zero);
            Assert.That(run.PotionSellPriceAt(1), Is.EqualTo(12));
            Assert.That(run.CanSellPotionAt(1), Is.True);
            Assert.That(run.SellPotion(1), Is.True);
            Assert.That(run.Mana, Is.EqualTo(12));
            Assert.That(run.SellPotion(1), Is.False);
            Assert.That(run.PotionSellPriceAt(1), Is.Zero);
            Assert.That(run.SellPotion(0), Is.True);
            Assert.That(run.Mana, Is.EqualTo(24));
            Assert.That(run.BoughtPotionAt(sale), Is.True);
            Assert.That(run.BuyPotion(sale), Is.False, "A sale must not replenish shop stock.");
            Assert.That(run.SaleSlot, Is.EqualTo(3 + sale));
            Assert.That(run.PotionPriceAt(sale), Is.EqualTo(18));
            Assert.That(run.PotionPriceAt(fullPrice), Is.EqualTo(25));
            Assert.That(run.BuyPotion(fullPrice), Is.False);
            Assert.That(run.Mana, Is.EqualTo(24));
            mana.SetValue(run, 25);
            Assert.That(run.BuyPotion(fullPrice), Is.True);
            Assert.That(run.PotionAt(0), Is.EqualTo(stock[fullPrice]));
            Assert.That(run.Mana, Is.Zero);
        }

        [Test]
        public void SellingFromTheMiddleLeavesBothNeighboursInPlaceAndImmediatelyOpensOneSlot()
        {
            var run = SiegeRun.Create(5, _json);
            Visit(run, 5);
            Assert.That(run.BuyPotion(2), Is.True);
            Assert.That(run.BuyPotion(1), Is.True);
            var before = Slots(run);
            int mana = run.Mana;
            Assert.That(run.BoughtPotionAt(0), Is.False);
            Assert.That(run.BuyPotion(), Is.False);
            Assert.That(run.SellPotion(1), Is.True);
            Assert.That(Slots(run), Is.EqualTo(new[] { before[0], SiegePotion.None, before[2] }));
            Assert.That(run.Potions, Is.EqualTo(2));
            Assert.That(run.Mana, Is.EqualTo(mana + 12));
            Assert.That(run.BuyPotion(2), Is.False);
            Assert.That(run.BuyPotion(), Is.True);
            Assert.That(Slots(run), Is.EqualTo(new[] { before[0], run.ShopPotion, before[2] }));
            Assert.That(run.Mana, Is.EqualTo(mana + 12 - run.CurrentPotionPrice));
            Assert.That(run.Potions, Is.EqualTo(3));
        }

        [Test]
        public void BothTradeDirectionsRejectInvalidSlotsAndNonShopPhasesWithoutChangingManaOrInventory()
        {
            var run = SiegeRun.Create(0, _json);
            void Reject(params int[] slots)
            {
                var held = Slots(run);
                int mana = run.Mana;
                foreach (int i in slots)
                {
                    Assert.That(run.ShopPotionAt(i), Is.EqualTo(SiegePotion.None));
                    Assert.That(run.PotionPriceAt(i), Is.EqualTo(25));
                    Assert.That(run.BoughtPotionAt(i) || run.CanBuyPotionAt(i) || run.BuyPotion(i), Is.False);
                    Assert.That(run.PotionSellPriceAt(i), Is.Zero);
                    Assert.That(run.CanSellPotionAt(i) || run.SellPotion(i), Is.False);
                }
                Assert.That(Slots(run), Is.EqualTo(held));
                Assert.That(run.Mana, Is.EqualTo(mana));
            }
            Reject(0, 1, 2);
            Visit(run, 10);
            Reject(int.MinValue, -1, 3, int.MaxValue);
            Assert.That(run.CanSellPotionAt(1) || run.SellPotion(1), Is.False);
            Assert.That(run.BuyPotion(2), Is.True);
            run.Choose(-1);
            Reject(0, 1, 2);
            run.Reveal(-1);
            Reject(0, 1, 2);
            run.Fight();
            Reject(0, 1, 2);
            typeof(SiegeRun).GetMethod("OfferEliteReward", Private).Invoke(run, null);
            Assert.That(run.EliteReward, Is.True);
            Reject(0, 1, 2);
        }

        [Test]
        public void MixedInventoryKeepsItsHolesAndRefillsFromTheLeft()
        {
            // Eight-bottle rotation. The first three guaranteed offers are fire, heal and frost.
            var run = SiegeRun.Create(676, _json);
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
            var replay = SiegeRun.Create(676, _json);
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
        public void AcidPaysEachKillOnceAndTheFinalBossEndsTheRun(int wave)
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
            Assert.That(cues.Count, Is.EqualTo(foes.Length + 1));
            var king = foes.Single(u => u.Key == "king");
            CheckCue(cues.Single(c => c.Kind == "kingDown"), "kingDown", king, 0);
            var hits = cues.Where(c => c.Kind == "potionAcid").ToArray();
            Assert.That(hits.Length, Is.EqualTo(foes.Length));
            for (int i = 0; i < foes.Length; i++) CheckCue(hits[i], "potionAcid", foes[i], 2);
            Assert.That(run.Mana, Is.EqualTo(mana));
            Assert.That(run.CrownActive, Is.True);
            Assert.That(run.BossTelegraph, Is.Null);
            Assert.That(triggers.Single().RelicId, Is.EqualTo(9));
            Assert.That(run.CanUsePotion, Is.False);
            Assert.That(run.UsePotion(2), Is.False);
            run.Tick(120f);
            if (wave == 50)
            {
                Assert.That(run.Phase, Is.EqualTo("won"));
                Assert.That(run.EliteReward, Is.False);
                Assert.That(run.Offer, Is.Empty);
                Assert.That(run.Mana, Is.EqualTo(mana));
                Assert.That(run.Potions, Is.EqualTo(2));
                return;
            }
            Assert.That(run.EliteReward, Is.True);
            Assert.That(run.Mana, Is.EqualTo(mana));
            Assert.That(run.Offer.Count, Is.EqualTo(3));
            Assert.That(run.ShopPotion, Is.EqualTo(SiegePotion.None));
            Assert.That(run.UsePotion(1), Is.False);
            var reward = run.Offer[0];
            run.Choose(reward);
            run.Choose(reward);
            Assert.That(run.Phase, Is.EqualTo("draw"));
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

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void PracticeDefeatsTheKingChoosesOneFreeRelicAndTradesWithoutCarryingOver(int slot)
        {
            var normal = SiegeRun.Create(678, _json, null, 42);
            var book = new SiegeCodex();
            var run = SiegeRun.CreatePractice(_json);
            Assert.That(run.IsPractice, Is.True);
            Assert.That(run.Wave, Is.EqualTo(1));
            Assert.That(run.IsMarket || run.EliteReward, Is.False);
            Assert.That(run.Offer, Is.EqualTo(new[] { 25, 22, 16 }));
            Assert.That(run.Units.Where(u => !u.Ally).Select(u => u.Key), Is.EquivalentTo(new[] { "knight", "king" }));
            int startingRelic = run.Offer[slot];
            run.Choose(-1);
            Assert.That(run.Phase, Is.EqualTo("offer"));
            run.Choose(startingRelic);
            Assert.That(run.Relics, Is.EqualTo(new[] { startingRelic }));
            Assert.That(run.Phase, Is.EqualTo("draw"));
            if (slot == 1) run.Reveal(-1);
            else for (int i = 0; i < 5; i++) run.Reveal(i);
            Assert.That(run.Cards, Is.EqualTo(new[] { "Ts", "Js", "Qs", "Ks", "As" }));
            Assert.That(run.Rank, Is.EqualTo(9));
            Assert.That(SiegeHand.Grade(run.Rank), Is.EqualTo(6));
            Assert.That(run.SummonCards, Is.EqualTo(new[] { "Ts" }));
            Assert.That(run.Summons, Is.EqualTo(new[] { "s9" }));
            const int demon = 3;
            var ally = run.Units.Single(u => u.Ally);
            Assert.That(ally.Key, Is.EqualTo("s9"));
            Assert.That(book.Observe(run), Is.False);
            int hp = ally.MaxHp, balance = run.Mana - run.UpgradeCost(demon);
            run.Upgrade(demon);
            Assert.That(run.Levels[demon], Is.EqualTo(1));
            Assert.That(ally.MaxHp, Is.GreaterThan(hp));
            Assert.That(run.Mana, Is.EqualTo(balance));
            Assert.That(run.UsePotion(0), Is.False);
            run.Fight();
            Assert.That(run.UsePotion(0), Is.True);
            Assert.That(run.PotionSecondsLeft, Is.Positive);
            Assert.That(run.UsePotion(0), Is.False);
            run.Tick(120f);
            Assert.That(run.Wave, Is.EqualTo(1));
            Assert.That(run.EliteReward, Is.True);
            Assert.That(run.IsMarket, Is.False);
            Assert.That(book.Observe(run), Is.False);
            var rewards = run.Offer.ToArray();
            Assert.That(rewards.Distinct().Count(), Is.EqualTo(3));
            Assert.That(rewards, Has.No.Member(startingRelic));
            Assert.That(rewards.Select(run.RelicPrice), Is.All.EqualTo(0));
            Assert.That(run.BuyPotion(slot), Is.False);
            balance = run.Mana;
            run.Choose(-1);
            Assert.That(run.Offer, Is.EqualTo(rewards));
            run.Choose(rewards[slot]);
            Assert.That(run.Relics, Is.EqualTo(new[] { startingRelic, rewards[slot] }));
            Assert.That(run.Wave, Is.EqualTo(5));
            Assert.That(run.IsPractice && run.IsMarket, Is.True);
            Assert.That(run.EliteReward, Is.False);
            var goods = run.Offer.ToArray();
            Assert.That(goods.Distinct().Count(), Is.EqualTo(3));
            Assert.That(goods.Select(run.RelicPrice), Is.All.GreaterThan(0));
            int budget = goods.Max(run.RelicPrice) + Enumerable.Range(0, 3).Max(run.PotionPriceAt);
            Assert.That(run.Mana, Is.EqualTo(Math.Max(budget, balance)));
            Assert.That(run.Potions, Is.Zero);
            balance = run.Mana;
            for (int i = 0; i < 3; ++i)
            {
                Assert.That(run.BuyPotion(i), Is.False);
                Assert.That(run.SellPotion(i), Is.False);
            }
            Assert.That(run.Mana, Is.EqualTo(balance));
            int cost = run.RelicPrice(goods[slot]);
            Assert.That(run.BuyRelic(goods[slot]), Is.True);
            Assert.That(run.BoughtRelic && run.IsMarket, Is.True);
            Assert.That(run.Relics, Is.EqualTo(new[] { startingRelic, rewards[slot], goods[slot] }));
            Assert.That(run.Offer, Is.EqualTo(goods));
            foreach (var id in goods) Assert.That(run.BuyRelic(id), Is.False);
            Assert.That(run.Mana, Is.EqualTo(balance - cost));
            Assert.That(Enumerable.Range(0, 3).All(run.CanBuyPotionAt), Is.True);
            var kind = run.ShopPotionAt(slot);
            int price = run.PotionPriceAt(slot);
            balance = run.Mana;
            Assert.That(run.BuyPotion(slot), Is.True);
            Assert.That(run.PotionAt(0), Is.EqualTo(kind));
            Assert.That(run.BuyPotion((slot + 1) % 3), Is.False);
            Assert.That(run.Mana, Is.EqualTo(balance - price));
            Assert.That(run.SellPotion(0), Is.True);
            Assert.That(run.SellPotion(0), Is.False);
            for (int i = 0; i < 3; ++i) Assert.That(run.BuyPotion(i), Is.False);
            Assert.That(run.Mana, Is.EqualTo(balance - price + 12));
            Assert.That(run.Potions, Is.Zero);
            run.Choose(-1);
            Assert.That(run.IsMarket, Is.True, "Practice must not advance to a second battle.");
            Assert.That(book.Observe(run), Is.False);
            Assert.That(book.KnowsUnit("s9") || book.KnowsUnit("king"), Is.False);
            Assert.That(run.Relics.Any(book.KnowsRelic), Is.False);

            var fresh = SiegeRun.Create(678, _json, null, 42);
            Assert.That(normal.IsPractice || fresh.IsPractice, Is.False);
            Assert.That(fresh.Offer, Is.EqualTo(normal.Offer));
            Assert.That(fresh.Mana, Is.EqualTo(80));
            Assert.That(fresh.Levels, Is.All.EqualTo(0));
            Assert.That(fresh.Relics, Is.Empty);
            Assert.That(Slots(fresh), Is.EqualTo(new[] { SiegePotion.Guard, SiegePotion.None, SiegePotion.None }));
            Assert.That(fresh.Units.Any(u => u.Key == "king"), Is.False);
            foreach (var real in new[] { normal, fresh })
            {
                real.Choose(real.Offer[0]);
                real.Reveal(-1);
                Assert.That(real.Rank, Is.EqualTo(2), "Regular opening hands still use two pair.");
                real.Fight();
                real.Tick(120f);
                Assert.That(real.Wave, Is.EqualTo(2));
                Assert.That(real.EliteReward || real.IsMarket, Is.False);
            }
            Assert.That(fresh.Units.Select(u => (u.Id, u.Key, u.Hp)), Is.EqualTo(normal.Units.Select(u => (u.Id, u.Key, u.Hp))));
            Assert.That(fresh.Mana, Is.EqualTo(normal.Mana));
        }

        [TestCase("PotionCapacity", "4")]
        [TestCase("PotionSellPrice", "0")]
        [TestCase("PotionSellPrice", "26")]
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
