using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeSpecialHandTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject _host;
        private SiegeScreen _screen;
        private string _json;
        private bool _touch;

        private void Set(string key, object value) => typeof(SiegeScreen).GetField(key, Private).SetValue(_screen, value);
        private void Invoke(string method, params object[] args) => typeof(SiegeScreen).GetMethod(method, Private).Invoke(_screen, args);
        private Button Find(string name) => _host.GetComponentsInChildren<Button>().SingleOrDefault(b => b.name == name);
        private void Tap(string name)
        {
            var button = Find(name);
            Assert.That(button, Is.Not.Null, name);
            Assert.That(button.IsInteractable(), Is.True, name);
            button.onClick.Invoke();
            Assert.That(Find("화면 다시 표시"), Is.Null);
        }

        [SetUp]
        public void Create()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Only run with isolated saves.");
            _host = new GameObject("Special hand test");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen = _host.AddComponent<SiegeScreen>();
            _screen.enabled = false;
            _touch = UnityEngine.Application.isMobilePlatform ||
                System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
            _json = Resources.Load<TextAsset>("SiegeBalance").text;
            Set("_desktop", !_touch);
            Set("_coach", false);
            Invoke("Fit");
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            if (_host) Object.Destroy(_host);
            yield return null;
        }

        private SiegeRun Hand(SiegePotion item)
        {
            var run = SiegeRun.Create(678, _json, null, 3).EnableAdventures();
            run.Choose(run.Offer[0]);
            var bag = (SiegePotion[])typeof(SiegeRun).GetField("_potions", Private).GetValue(run);
            bag[1] = item;
            bag[2] = SiegePotion.Joker;
            typeof(SiegeRun).GetField("_hand", Private).SetValue(run, new[] { "2h", "3d", "5c", "8s", "Ah" });
            Set("_run", run);
            Invoke("Redraw");
            Tap("한 번에 공개");
            Assert.That(run.AwaitingSummon, Is.True);
            var icons = _host.GetComponentsInChildren<SiegeSpecialIcon>();
            Assert.That(icons.Length, Is.GreaterThanOrEqualTo(2));
            Canvas.ForceUpdateCanvases();
            foreach (var icon in icons)
            {
                var renderer = icon.GetComponent<CanvasRenderer>();
                Assert.That(renderer, Is.Not.Null, icon.name);
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    Assert.That(renderer.GetMesh()?.vertexCount ?? 0, Is.GreaterThan(4), icon.name);
            }
            return run;
        }

        [TestCase(SiegePotion.Glove, 0, 3)]
        [TestCase(SiegePotion.Copy, 1, 0)]
        [TestCase(SiegePotion.Redraw, 2, 0)]
        [TestCase(SiegePotion.RedInk, 2, 0)]
        [TestCase(SiegePotion.BlackInk, 3, 0)]
        [TestCase(SiegePotion.Stone, 0, 1)]
        [TestCase(SiegePotion.Oracle, 4, 1)]
        [TestCase(SiegePotion.Joker, 2, 51)]
        public void EditOneCardAndConfirmOnlyOnce(SiegePotion item, int target, int choice)
        {
            var run = Hand(item);
            string preview = run.SpecialPreview(1, target, choice);
            Assert.That(preview, Is.Not.Null);
            string original = run.Cards[target];
            Tap("SpecialSlot1");
            if (item != SiegePotion.Oracle) Tap("SpecialTarget" + target);
            if (item == SiegePotion.Joker) Tap("JokerSuit3");
            Invoke("ConfirmSpecialSummon");
            Assert.That(run.AwaitingSummon, Is.True);
            Assert.That(run.Cards[target], Is.EqualTo(original));
            Assert.That(run.PotionAt(1), Is.EqualTo(item));
            string face = "♥♣♦♠"["hcds".IndexOf(preview[1])] + (preview[0] == 'T' ? "10" : preview[0].ToString());
            Assert.That(_host.GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains(face)), Is.True, face);
            Tap("SpecialChoice" + choice);
            Assert.That(run.Cards[target], Is.EqualTo(preview));
            Assert.That(run.SpecialUsed, Is.EqualTo(item));
            Assert.That(run.PotionAt(1), Is.EqualTo(SiegePotion.None));
            Assert.That(Find("SpecialSlot2"), Is.Null);
            Assert.That(run.AwaitingSummon, Is.True);
            Assert.That(run.Survivors, Is.Zero);
            Tap("소환 확정");
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            int survivors = run.Survivors;
            Assert.That(survivors, Is.Positive);
            Invoke("ConfirmSpecialSummon");
            Assert.That(run.Survivors, Is.EqualTo(survivors));
            Assert.That(Find("PotionSlot2").IsInteractable(), Is.False);
            Invoke("PressBottle", 2);
            Assert.That(run.PotionAt(2), Is.EqualTo(SiegePotion.Joker));
            Assert.That(run.IsPotionReserved(2), Is.False);
        }

        [Test]
        public void CancelOrBackLeavesOriginalHandAndBagIntact()
        {
            var run = Hand(SiegePotion.Stone);
            var before = run.Cards.ToArray();
            Tap("SpecialSlot1");
            Tap("SpecialTarget0");
            Assert.That(Find("SpecialChoice-1").IsInteractable(), Is.False);
            Tap("선택 취소");
            Tap("SpecialSlot2");
            Tap("SpecialTarget1");
            Tap("JokerSuit0");
            Assert.That(Find("SpecialChoice0").IsInteractable(), Is.False);
            Invoke("HandleBack");
            Assert.That(Find("SpecialSlot1"), Is.Not.Null);
            Assert.That(run.Cards, Is.EqualTo(before));
            Assert.That(run.SpecialUsed, Is.EqualTo(SiegePotion.None));
            Tap("소환 확정");
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            Assert.That(run.PotionAt(1), Is.EqualTo(SiegePotion.Stone));
            Assert.That(run.PotionAt(2), Is.EqualTo(SiegePotion.Joker));
        }

        private SiegeRun Market()
        {
            var run = SiegeRun.Create(26, _json).EnableAdventures();
            run.Choose(run.Offer[0]);
            for (int i = 1; i < 5; i++) { run.Reveal(-1); run.Fight(); run.Tick(120); }
            Assert.That(run.IsMarket, Is.True);
            if (_touch) run.EnableMobileRewards();
            Set("_run", run);
            return run;
        }

        [TestCase(SiegePotion.Glove, 25, 0, false)]
        [TestCase(SiegePotion.Copy, 60, -20, true)]
        [TestCase(SiegePotion.Redraw, 40, 20, false)]
        [TestCase(SiegePotion.RedInk, 30, -20, false)]
        [TestCase(SiegePotion.BlackInk, 30, 20, true)]
        [TestCase(SiegePotion.Stone, 55, -20, true)]
        [TestCase(SiegePotion.Oracle, 45, 0, true)]
        [TestCase(SiegePotion.Joker, 90, 20, false)]
        [TestCase(SiegePotion.Joker, 90, 20, true)]
        public void StockShowsVisitThenSlotDiscountAndOriginalHalfRefund(
            SiegePotion item, int listPrice, int modifier, bool sale)
        {
            var run = Market();
            var stock = (SiegePotion[])typeof(SiegeRun).GetField("_shopPotions", Private).GetValue(run);
            stock[2] = item;
            typeof(SiegeRun).GetField("_shopWave", Private).SetValue(run, run.Wave);
            typeof(SiegeRun).GetField("_shopPercent", Private).SetValue(run, modifier);
            typeof(SiegeRun).GetProperty("SaleSlot").SetValue(run, sale ? run.Offer.Count + 2 : -1);
            Invoke("Redraw");
            int visit = listPrice * (100 + modifier) / 100;
            int price = sale ? visit * 75 / 100 : visit;
            var labels = Find("물약 구매 3").GetComponentsInChildren<TMP_Text>();
            Assert.That(labels.Single(t => t.name == "ManaCost").text, Is.EqualTo(price.ToString()));
            Assert.That(labels.Any(t => t.text == "-25%"), Is.EqualTo(sale));
            Assert.That(labels.Any(t => t.text == "→"), Is.EqualTo(sale));
            if (sale)
            {
                Assert.That(labels.Single(t => t.name == "BeforeSale").text, Is.EqualTo(visit.ToString()));
                Assert.That(labels.Single(t => t.name == "AfterSale").text, Is.EqualTo(price.ToString()));
            }
            var potion = Find("물약 구매").GetComponentsInChildren<TMP_Text>();
            Assert.That(potion.Any(t => t.text == "-25%"), Is.False);
            Assert.That(potion.Single(t => t.name == "ManaCost").text, Is.EqualTo((30 * (100 + modifier) / 100).ToString()));
            if (modifier != 0)
                Assert.That(_host.GetComponentsInChildren<TMP_Text>().Any(t =>
                    t.text == (modifier < 0 ? "모든 물건 20% 할인" : "모든 물건 20% 할증")), Is.True);
            int money = run.Mana;
            Tap("물약 구매 3");
            Assert.That(run.Mana, Is.EqualTo(money - price));
            Tap("물약 판매 2");
            Assert.That(_host.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "SaleAmount").text,
                Is.EqualTo("+" + (listPrice / 2)));
            Tap("판매 확정");
            Assert.That(run.Mana, Is.EqualTo(money - price + listPrice / 2));
        }

        [Test]
        public void SharedSlotCanBeBoughtAndSoldButNeverClaimedAsFreePotion()
        {
            var run = Market();
            var special = run.ShopPotionAt(2);
            Assert.That(SiegeRun.IsSpecial(special), Is.True);
            Invoke("Redraw");
            if (_touch)
            {
                Tap("물약 1병 받기");
                Assert.That(Find("무료 물약 선택 1"), Is.Not.Null);
                Assert.That(Find("무료 물약 선택 2"), Is.Not.Null);
                Assert.That(Find("무료 물약 선택 3"), Is.Null);
                Tap("무료 물약 취소");
            }
            else Assert.That(Find("물약 1병 받기"), Is.Null);
            int money = run.Mana, price = run.PotionPriceAt(2);
            Tap("물약 구매 3");
            Assert.That(run.PotionAt(1), Is.EqualTo(special));
            Assert.That(run.Mana, Is.EqualTo(money - price));
            int refund = run.PotionSellPriceAt(1);
            Tap("물약 판매 2");
            Assert.That(_host.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "특수 카드 판매"), Is.True);
            Tap("판매 확정");
            Assert.That(run.PotionAt(1), Is.EqualTo(SiegePotion.None));
            Assert.That(run.Mana, Is.EqualTo(money - price + refund));
            Assert.That(run.BoughtPotionAt(2), Is.True);
        }
    }
}
