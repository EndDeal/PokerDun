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
    public sealed class SiegePotionTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private string _json;
        private SiegeRun _run;

        [OneTimeSetUp]
        public void ReadBalance() => _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        [SetUp]
        public void SetUp() => _run = SiegeRun.Create(0, _json);

        private void Begin()
        {
            _run.Choose(_run.Offer[0]);
            _run.Reveal(-1);
            _run.Fight();
        }

        private object Invoke(string name, params object[] arguments) =>
            typeof(SiegeRun).GetMethod(name, Private).Invoke(_run, arguments);

        private SiegeUnit Spawn(string key) => (SiegeUnit)Invoke("Spawn", key, -1);

        private int Hit(SiegeUnit unit, double damage)
        {
            int before = unit.Hp;
            Invoke("Receive", unit, damage);
            return before - unit.Hp;
        }

        private void ShopAt(int wave, int mana)
        {
            if (_run.Wave == 1) _run.Choose(_run.Offer[0]);
            typeof(SiegeRun).GetProperty("Wave").SetValue(_run, wave);
            typeof(SiegeRun).GetProperty("Mana").SetValue(_run, mana);
            Invoke("BeginWave");
        }

        [Test]
        public void ReservationRequiresAnOccupiedPreparationSlotAndCanBeCancelled()
        {
            Assert.That(_run.TogglePotionReservation(0), Is.False);
            _run.Choose(_run.Offer[0]);
            Assert.That(_run.TogglePotionReservation(0), Is.False);
            _run.Reveal(-1);
            foreach (int slot in new[] { -1, 1, 2, 3, int.MaxValue })
            {
                Assert.That(_run.TogglePotionReservation(slot), Is.False);
                Assert.That(_run.IsPotionReserved(slot), Is.False);
                Assert.That(_run.OpeningPotionAt(slot), Is.EqualTo(SiegePotion.None));
            }

            int mana = _run.Mana;
            Assert.That(_run.TogglePotionReservation(0), Is.True);
            Assert.That(_run.IsPotionReserved(0), Is.True);
            Assert.That(_run.UsePotion(0), Is.False);
            Assert.That(_run.PotionAt(0), Is.EqualTo(SiegePotion.Guard));
            Assert.That(_run.PotionSecondsLeft, Is.Zero);
            Assert.That(_run.TogglePotionReservation(0), Is.True);
            Assert.That(_run.IsPotionReserved(0), Is.False);
            _run.Fight();
            Assert.That(_run.TogglePotionReservation(0), Is.False);
            Assert.That(_run.OpeningPotionAt(0), Is.EqualTo(SiegePotion.None));
            Assert.That(_run.UsePotion(0), Is.True);
            Assert.That(_run.PotionSecondsLeft, Is.Positive);
            Assert.That(_run.OpeningPotionAt(0), Is.EqualTo(SiegePotion.None));
            Assert.That(_run.Mana, Is.EqualTo(mana));
        }

        [TestCase(12, 0)]
        [TestCase(6, 1)]
        [TestCase(1, 2)]
        [TestCase(26, 3)]
        [TestCase(33, 4)]
        [TestCase(40, 5)]
        [TestCase(0, -1)]
        public void MerchantSaleIsSeededExclusiveAndStableInBothPurchaseOrders(int seed, int slot)
        {
            var balance = SiegeBalance.Parse(_json);
            Assert.That(balance.SaleChance, Is.EqualTo(30));
            Assert.That(balance.SalePercent, Is.EqualTo(25));
            Assert.That(balance.PotionPrice, Is.EqualTo(30));
            Assert.That(balance.PotionSellPrice, Is.EqualTo(15));
            Assert.That(SiegeRun.ShopPotionCount, Is.EqualTo(3));
            int[] firstOffer = null;
            foreach (bool potionFirst in new[] { false, true })
            {
                _run = SiegeRun.Create(seed, _json);
                ShopAt(5, 200);
                Assert.That(_run.SaleSlot, Is.EqualTo(slot));
                var offer = _run.Offer.ToArray();
                Assert.That(offer.Length, Is.EqualTo(3));
                if (firstOffer == null) firstOffer = offer;
                Assert.That(offer, Is.EqualTo(firstOffer));
                var prices = offer.Select((id, i) =>
                    i == slot ? balance.Prices[id] * 75 / 100 : balance.Prices[id]).ToArray();
                var potions = Enumerable.Range(0, 3).Select(_run.ShopPotionAt).ToArray();
                var costs = Enumerable.Range(0, 3).Select(i => slot == 3 + i ? 22 : 30).ToArray();
                int potion = slot >= 3 ? slot - 3 : 0;

                void CheckPrices()
                {
                    Assert.That(_run.Offer, Is.EqualTo(offer));
                    Assert.That(_run.SaleSlot, Is.EqualTo(slot));
                    Assert.That(Enumerable.Range(0, 3).Select(_run.ShopPotionAt), Is.EqualTo(potions));
                    Assert.That(Enumerable.Range(0, 3).Select(_run.PotionPriceAt), Is.EqualTo(costs));
                    Assert.That(_run.CurrentPotionPrice, Is.EqualTo(costs[0]));
                    Assert.That(offer.Select(_run.RelicPrice), Is.EqualTo(prices));
                }

                CheckPrices();
                int index = slot >= 0 && slot < 3 ? slot : 0;
                if (potionFirst) Assert.That(_run.BuyPotion(potion), Is.True);
                CheckPrices();
                Assert.That(_run.BuyRelic(offer[index]), Is.True);
                CheckPrices();
                if (!potionFirst) Assert.That(_run.BuyPotion(potion), Is.True);
                Assert.That(_run.BoughtRelic && _run.BoughtPotion, Is.True);
                Assert.That(_run.BuyRelic(offer[(index + 1) % 3]), Is.False);
                Assert.That(_run.BuyPotion(potion), Is.False);
                Assert.That(_run.BoughtPotionAt(potion), Is.True);
                Assert.That(_run.PotionAt(1), Is.EqualTo(potions[potion]));
                CheckPrices();
                Assert.That(_run.Mana, Is.EqualTo(200 - prices[index] - costs[potion]));
                Assert.That(_run.Relics.Count, Is.EqualTo(2));
                Assert.That(_run.Potions, Is.EqualTo(2));
                _run.Choose(-1);
                Assert.That(_run.Phase, Is.EqualTo("draw"));
                Assert.That(_run.SaleSlot, Is.EqualTo(-1));
                Assert.That(_run.BoughtRelic || _run.BoughtPotion || _run.CanBuyPotion, Is.False);
            }
        }

        [Test]
        public void PotionStockResetsAtTheNextMerchantAndStopsAtCapacity()
        {
            Assert.That(_run.BuyPotion(), Is.False);
            ShopAt(5, 0);
            int price = _run.CurrentPotionPrice;
            Assert.That(price == 30 || price == 22, Is.True);
            typeof(SiegeRun).GetProperty("Mana").SetValue(_run, price - 1);
            Assert.That(_run.CanBuyPotion, Is.False);
            Assert.That(_run.BuyPotion(), Is.False);
            Assert.That(_run.Mana, Is.EqualTo(price - 1));
            Assert.That(_run.BoughtPotion, Is.False);
            typeof(SiegeRun).GetProperty("Mana").SetValue(_run, price);
            var offer = _run.Offer.ToArray();
            Assert.That(_run.CanBuyPotion, Is.True);
            Assert.That(_run.BuyPotion(), Is.True);
            Assert.That(_run.BoughtPotion, Is.True);
            Assert.That(_run.Potions, Is.EqualTo(2));
            Assert.That(_run.Mana, Is.Zero);
            Assert.That(_run.Offer, Is.EqualTo(offer));
            Assert.That(_run.Phase, Is.EqualTo("offer"));
            typeof(SiegeRun).GetProperty("Mana").SetValue(_run, 80);
            Assert.That(_run.BuyPotion(), Is.False);
            Assert.That(_run.Mana, Is.EqualTo(80));
            _run.Choose(-1);
            Assert.That(_run.BuyPotion(), Is.False);
            ShopAt(10, 80);
            Assert.That(_run.BoughtPotion, Is.False);
            Assert.That(_run.BuyPotion(), Is.True);
            Assert.That(_run.Potions, Is.EqualTo(3));
            _run.Choose(-1);
            ShopAt(15, 80);
            Assert.That(_run.BuyPotion(), Is.False);
            Assert.That(_run.Mana, Is.EqualTo(80));
            Assert.That(_run.BoughtPotion, Is.False);
        }

        [Test]
        public void EliteRewardIsNotAMerchantEvenOnAFifthWave()
        {
            ShopAt(10, 80);
            _run.Choose(-1);
            Invoke("OfferEliteReward");
            Assert.That(_run.EliteReward, Is.True);
            Assert.That(_run.CanBuyPotion, Is.False);
            Assert.That(_run.BuyPotion(), Is.False);
            Assert.That(_run.Mana, Is.EqualTo(80));
            Assert.That(_run.Potions, Is.EqualTo(1));
        }

        [Test]
        public void FurtherChargesCannotRefreshActiveProtection()
        {
            ShopAt(5, 80);
            Assert.That(_run.ShopPotion, Is.EqualTo(SiegePotion.Guard));
            Assert.That(_run.BuyPotion(), Is.True);
            Assert.That(_run.PotionAt(1), Is.EqualTo(SiegePotion.Guard));
            _run.Choose(-1);
            _run.Reveal(-1);
            _run.Fight();
            foreach (var u in _run.Units)
                typeof(SiegeUnit).GetProperty("Cooldown", Private).SetValue(u, 30d);
            Assert.That(_run.BuyPotion(), Is.False);
            Assert.That(_run.UsePotion(), Is.True);
            _run.Tick(1);
            double remaining = _run.PotionSecondsLeft;
            Assert.That(_run.CanUsePotion, Is.False);
            Assert.That(_run.UsePotion(), Is.False);
            Assert.That(_run.Potions, Is.EqualTo(1));
            Assert.That(_run.PotionSecondsLeft, Is.EqualTo(remaining));
            _run.Tick(2);
            Assert.That(_run.UsePotion(), Is.True);
            Assert.That(_run.Potions, Is.Zero);
        }

        [Test]
        public void SingleChargeCostsNoManaAndOnlyWorksDuringCombat()
        {
            Assert.That(_run.UsePotion(), Is.False);
            _run.Choose(_run.Offer[0]);
            Assert.That(_run.UsePotion(), Is.False);
            _run.Reveal(-1);
            Assert.That(_run.UsePotion(), Is.False);
            Assert.That(_run.Potions, Is.EqualTo(1));
            int mana = _run.Mana;
            _run.Fight();
            Assert.That(_run.CanUsePotion, Is.True);
            Assert.That(_run.UsePotion(), Is.True);
            Assert.That(_run.Potions, Is.Zero);
            Assert.That(_run.CanUsePotion, Is.False);
            Assert.That(_run.UsePotion(), Is.False);
            Assert.That(_run.Mana, Is.EqualTo(mana));
            _run.Tick(120);
            Assert.That(_run.Wave, Is.EqualTo(2));
            Assert.That(_run.Potions, Is.Zero);
            Assert.That(_run.PotionSecondsLeft, Is.Zero);
            Assert.That(SiegeRun.Create(0, _json).Potions, Is.EqualTo(1));
        }

        [Test]
        public void CoversExactlyOneHundredEightyCombatStepsAndOnlyAlliedDamage()
        {
            Begin();
            var beast = Spawn("h9");
            var foe = _run.Units.First(u => !u.Ally);
            foreach (var u in _run.Units)
                typeof(SiegeUnit).GetProperty("Cooldown", Private).SetValue(u, 30d);
            Assert.That(Hit(beast, 20), Is.EqualTo(20));
            Assert.That(_run.UsePotion(), Is.True);
            _run.Tick(0);
            _run.Tick(-1);
            Assert.That(_run.PotionSecondsLeft, Is.EqualTo(3).Within(1e-8));
            Assert.That(Hit(foe, 10), Is.EqualTo(10));
            Assert.That(Hit(beast, 20), Is.EqualTo(14));
            // Tick receives scaled wall time. The simulator runs 72 fixed steps per second.
            _run.Tick(179.1f / 72);
            Assert.That(_run.PotionSecondsLeft, Is.EqualTo(1d / 60).Within(1e-8));
            Assert.That(Hit(beast, 20), Is.EqualTo(14));
            _run.Tick(1f / 72);
            Assert.That(_run.PotionSecondsLeft, Is.Zero);
            Assert.That(Hit(beast, 20), Is.EqualTo(20));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void NoProtectionOrSpendingDuringVictoryDelay(bool spend)
        {
            Begin();
            if (spend) Assert.That(_run.UsePotion(), Is.True);
            foreach (var foe in _run.Units.Where(u => !u.Ally))
                typeof(SiegeUnit).GetProperty("Hp").SetValue(foe, 0);
            _run.Tick(.1f);
            Assert.That(_run.Phase, Is.EqualTo("battle"));
            Assert.That(_run.PotionSecondsLeft, Is.Zero);
            Assert.That(_run.UsePotion(), Is.False);
            _run.Tick(5);
            Assert.That(_run.Wave, Is.EqualTo(2));
            _run.Reveal(-1);
            _run.Fight();
            Assert.That(_run.PotionSecondsLeft, Is.Zero);
            Assert.That(_run.UsePotion(), Is.EqualTo(!spend));
        }

        [TestCase(3.99, false, false)]
        [TestCase(4.0, false, true)]
        [TestCase(6.0, true, false)]
        public void OnlyFirstApproachCancelsBackwardCrowdPressureWithoutGrantingAHit(
            double seconds, bool struck, bool forward)
        {
            Begin();
            ((List<SiegeUnit>)typeof(SiegeRun).GetField("_units", Private).GetValue(_run)).Clear();
            SiegeUnit Place(string key, double x)
            {
                var unit = Spawn(key);
                typeof(SiegeUnit).GetProperty("PosX", Private).SetValue(unit, x);
                typeof(SiegeUnit).GetProperty("PosY", Private).SetValue(unit, 50d);
                return unit;
            }
            var melee = Place("d0", 150);
            Place("d7", 158);
            var target = Place("knight", 250);
            if (struck) Invoke("Strike", melee, target);
            typeof(SiegeUnit).GetProperty("Cooldown", Private).SetValue(melee, 0d);
            typeof(SiegeRun).GetField("_elapsed", Private).SetValue(_run, seconds);
            int before = target.Hp;
            Invoke("Act", melee, false);
            Assert.That(melee.X > 150, Is.EqualTo(forward));
            Assert.That(target.Hp, Is.EqualTo(before));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DenseLateWavesKeepSeparationButLetAnEngagedAllyYield(bool reverse)
        {
            Begin();
            var units = (List<SiegeUnit>)typeof(SiegeRun).GetField("_units", Private).GetValue(_run);
            units.Clear();
            var rear = Spawn("d7");
            var ahead = Spawn("d3");
            if (reverse) units.Reverse();

            float Separate(int wave, double seconds, bool aheadStruck, bool rearStruck, bool yields)
            {
                typeof(SiegeRun).GetProperty("Wave").SetValue(_run, wave);
                typeof(SiegeRun).GetField("_elapsed", Private).SetValue(_run, seconds);
                void Place(SiegeUnit unit, double x, bool struck)
                {
                    typeof(SiegeUnit).GetProperty("PosX", Private).SetValue(unit, x);
                    typeof(SiegeUnit).GetProperty("PosY", Private).SetValue(unit, 60d);
                    typeof(SiegeUnit).GetProperty("LastAttack", Private).SetValue(unit, struck ? 1d : -10d);
                }
                Place(rear, 200, rearStruck);
                Place(ahead, 208, aheadStruck);
                Invoke("SeparateUnits");
                Assert.That(rear.X == 200, Is.EqualTo(yields));
                Assert.That(ahead.X, Is.GreaterThan(208));
                return ahead.X - rear.X;
            }

            float gap = Separate(30, 8, true, false, false);
            Assert.That(Separate(31, 3.99, true, false, false), Is.EqualTo(gap).Within(.001));
            Assert.That(Separate(31, 4, true, false, true), Is.EqualTo(gap).Within(.001));
            Assert.That(Separate(50, 8, false, false, false), Is.EqualTo(gap).Within(.001));
            Assert.That(Separate(50, 8, true, true, false), Is.EqualTo(gap).Within(.001));
        }

        [Test]
        public void PotionAndGolemArmorMultiplyButOnlyRealBlocksAdvanceTheTrait()
        {
            Begin();
            var golem = Spawn("d9");
            _run.UsePotion();
            Assert.That(Hit(golem, 1), Is.EqualTo(1));
            Assert.That(_run.TraitCount(2), Is.Zero);
            Assert.That(Hit(golem, 100), Is.EqualTo(56));
            Assert.That(_run.TraitCount(2), Is.EqualTo(1));
            int blocked = 0;
            _run.Cue += e => { if (e.Kind == "guard") blocked += e.Amount; };
            Hit(golem, 100);
            Assert.That(blocked, Is.EqualTo(14));
            Assert.That(_run.TraitCount(2), Is.EqualTo(2));
        }

        [Test]
        public void BeastChainsAndDemonSplashCountOncePerStrikeWithoutListeners()
        {
            Begin();
            var data = (SiegeBalance)typeof(SiegeRun).GetField("_balance", Private).GetValue(_run);
            typeof(SiegeBalance).GetProperty("CritChance").SetValue(data, 1d);
            var beast = Spawn("h0");
            var target = _run.Units.First(u => !u.Ally);
            Invoke("Strike", beast, target);
            Assert.That(_run.TraitCount(0), Is.Zero);
            Invoke("Strike", beast, target);
            Assert.That(_run.TraitCount(0), Is.EqualTo(1));
            var area = Spawn("s7");
            var enemies = _run.Units.Where(u => !u.Ally).ToArray();
            foreach (var enemy in enemies)
            {
                typeof(SiegeUnit).GetProperty("PosX", Private).SetValue(enemy, 340d);
                typeof(SiegeUnit).GetProperty("PosY", Private).SetValue(enemy, 65d);
            }
            Invoke("Strike", area, target);
            Assert.That(enemies.Count(e => e.Hp < e.MaxHp), Is.GreaterThan(1));
            Assert.That(_run.TraitCount(3), Is.EqualTo(1));
            _run.Tick(120);
            Assert.That(_run.TraitCount(3), Is.GreaterThanOrEqualTo(1));
            var restart = SiegeRun.Create(0, _json);
            Assert.That(Enumerable.Range(0, 4).Select(restart.TraitCount), Is.All.EqualTo(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => restart.TraitCount(4));
        }

        [Test]
        public void UndeadRevivalCountsOnceAndTimeSynergyDoesNotAddAnother()
        {
            Begin();
            var data = (SiegeBalance)typeof(SiegeRun).GetField("_balance", Private).GetValue(_run);
            typeof(SiegeBalance).GetProperty("ReviveChance").SetValue(data, 1d);
            var relics = (List<int>)typeof(SiegeRun).GetField("_relics", Private).GetValue(_run);
            relics.AddRange(new[] { 21, 22 });
            var skeleton = Spawn("c0");
            Hit(skeleton, 999);
            Assert.That(skeleton.Hp, Is.Positive);
            Assert.That(_run.TraitCount(1), Is.EqualTo(1));
            Hit(skeleton, 999);
            Assert.That(skeleton.Hp, Is.LessThanOrEqualTo(0));
            Invoke("Fallen", _run.Units.First(u => !u.Ally), skeleton);
            Assert.That(skeleton.Hp, Is.Positive);
            Assert.That(_run.TraitCount(1), Is.EqualTo(1));
        }
    }
}
