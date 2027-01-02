using System.IO;
using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegePracticePathTests
    {
        // Three starts × three rewards × three purchases × three bottles.
        // No choice in a lesson can remove the next choice or leave it unaffordable.
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void EveryChoiceCanFinishTheSameLesson(int start)
        {
            string json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");
            var stock = new[] { SiegePotion.Heal, SiegePotion.Fire, SiegePotion.Frost };
            for (int reward = 0; reward < 3; reward++)
            for (int purchase = 0; purchase < 3; purchase++)
            for (int bottle = 0; bottle < 3; bottle++)
            {
                string path = $"opening {start}, reward {reward}, relic {purchase}, potion {bottle}";
                var run = SiegeRun.CreatePractice(json).EnableAdventures();
                Assert.That(run.Offer, Is.EqualTo(new[] { 25, 22, 16 }), path);
                run.Choose(run.Offer[start]);
                Assert.That(run.EventChoices, Is.EqualTo(1), path);
                Assert.That(run.EventCard(0), Is.EqualTo(SiegePotion.Stone), path);
                Assert.That(run.ResolveEvent(0), Is.True, path);
                Assert.That(run.ResolveEvent(0), Is.False, path);
                for (int i = 0; i < 5; i++) run.Reveal(i);
                Assert.That(run.Cards, Is.EqualTo(new[] { "9s", "Js", "Qs", "Ks", "As" }), path);
                Assert.That(run.UseSpecial(1, 0, 1), Is.True, path);
                run.ConfirmSummon();
                Assert.That(run.Summons, Is.EqualTo(new[] { "s9" }), path);
                run.Upgrade(3);
                Assert.That(run.Levels[3], Is.EqualTo(1), path);
                bool reserve = bottle != 0;
                if (reserve) Assert.That(run.TogglePotionReservation(0), Is.True, path);
                run.Fight();
                if (!reserve)
                {
                    run.Tick(1.15f);
                    Assert.That(run.UsePotion(0), Is.True, path);
                }
                run.Tick(120f);
                Assert.That(run.EliteReward, Is.True, path);
                Assert.That(run.Offer, Is.EqualTo(new[] { 0, 5, 14 }), path);
                run.Choose(run.Offer[reward]);
                Assert.That(run.IsMarket, Is.True, path);
                Assert.That(run.Offer, Is.EqualTo(new[] { 32, 34, 37 }), path);
                Assert.That(run.SaleSlot, Is.EqualTo(-1), path);
                Assert.That(Enumerable.Range(0, 3).Select(run.ShopPotionAt), Is.EqualTo(stock), path);
                Assert.That(run.BuyPotion(bottle), Is.False, path);
                Assert.That(run.BuyRelic(run.Offer[purchase]), Is.True, path);
                Assert.That(run.BuyPotion(bottle), Is.True, path);
                Assert.That(run.PotionAt(0), Is.EqualTo(stock[bottle]), path);
                int proceeds = run.PotionSellPriceAt(0), balance = run.Mana;
                Assert.That(run.SellPotion(0), Is.True, path);
                Assert.That(run.Potions, Is.Zero, path);
                Assert.That(run.Mana, Is.EqualTo(balance + proceeds), path);
                Assert.That(run.CaptureProgress(), Is.Null, path);
            }
        }
    }
}
