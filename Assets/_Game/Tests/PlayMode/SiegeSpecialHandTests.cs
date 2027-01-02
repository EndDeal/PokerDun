using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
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
            Assert.That(Find("다시 시도"), Is.Null);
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
            var candidate = Find("SpecialChoice" + choice);
            candidate.OnPointerEnter(new PointerEventData(EventSystem.current));
            var comparison = _host.GetComponentsInChildren<RectTransform>().Single(t => t.name == "SpecialComparison");
            Assert.That(comparison.GetComponentsInChildren<TMP_Text>().Count(t => t.name == "ForecastRank"), Is.EqualTo(2));
            Assert.That(candidate.transform.Find("ForecastCursor"), Is.Not.Null);
            Assert.That(run.TryPreviewSummons(1, target, choice, out _, out var predicted), Is.True);
            var portraits = comparison.Find("After").GetComponentsInChildren<Image>()
                .Where(img => img.name == "ForecastIcon").ToArray();
            Assert.That(portraits.Length, Is.EqualTo(predicted.Distinct().Count()));
            Assert.That(portraits.All(img => img.sprite && !img.raycastTarget), Is.True);
            Invoke("ConfirmSpecialSummon");
            Assert.That(run.AwaitingSummon, Is.True);
            Assert.That(run.Cards[target], Is.EqualTo(original));
            Assert.That(run.PotionAt(1), Is.EqualTo(item));
            string face = "♥♣♦♠"["hcds".IndexOf(preview[1])] + (preview[0] == 'T' ? "10" : preview[0].ToString());
            Assert.That(_host.GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains(face)), Is.True, face);
            var snapshot=run.CaptureProgress();
            Tap("SpecialChoice" + choice);
            Assert.That(run.CaptureProgress(), Is.EqualTo(snapshot));
            Assert.That(run.SpecialUsed, Is.EqualTo(SiegePotion.None));
            Assert.That(run.PotionAt(1), Is.EqualTo(item));
            Assert.That(run.Cards[target], Is.EqualTo(original));
            Assert.That(run.AwaitingSummon, Is.True);
            Assert.That(run.Survivors, Is.Zero);
            Assert.That(_host.GetComponentsInChildren<TMP_Text>().Any(label=>label.name=="ForecastLevel" && label.text.Contains("Lv.")), Is.True);
            Assert.That(_host.GetComponentsInChildren<TMP_Text>().Any(label=>label.name=="PendingFace" && label.text.Contains(face)), Is.True);
            if (item==SiegePotion.Joker) CaptureForecast("V32Selected");
            Tap("소환 확정");
            Assert.That(run.Summons, Is.EqualTo(predicted));
            Assert.That(run.Cards[target], Is.EqualTo(preview));
            Assert.That(run.SpecialUsed, Is.EqualTo(item));
            Assert.That(run.PotionAt(1), Is.EqualTo(SiegePotion.None));
            Assert.That(Find("SpecialSlot2"), Is.Null);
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

        [Test]
        public void SignedChoiceIsCancelableAndOnlyThePinnedCandidateCanBeCommitted()
        {
            var run=Hand(SiegePotion.Stone);
            var snapshot=run.CaptureProgress();
            Tap("SpecialSlot1");
            Tap("SpecialTarget2");
            Tap("SpecialChoice-1");
            Invoke("HandleBack");
            Assert.That(run.CaptureProgress(), Is.EqualTo(snapshot));
            Assert.That(Find("SpecialSlot1"), Is.Not.Null);
            Tap("SpecialSlot1");
            Tap("SpecialTarget2");
            Tap("SpecialChoice1");
            Tap("SpecialChoice-1");
            Find("SpecialChoice1").OnPointerEnter(new PointerEventData(EventSystem.current));
            Assert.That(Find("SpecialChoice-1").transform.Find("ForecastCursor"), Is.Not.Null);
            Invoke("Redraw");
            Assert.That(run.CaptureProgress(), Is.EqualTo(snapshot));
            Tap("소환 확정");
            Assert.That(run.Cards[2], Is.EqualTo("4c"));
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            Assert.That(run.PotionAt(1), Is.EqualTo(SiegePotion.None));
        }

        [Test]
        public void FirstDealWaitsForAnArmyAndResultOwnsDesktopHelp()
        {
            var run=Hand(SiegePotion.Joker);
            Assert.That(_host.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="ArmyPercent"), Is.False);
            Tap("SpecialSlot1");
            Tap("SpecialTarget2");
            Tap("JokerSuit3");
            Tap("SpecialChoice51");
            Tap("소환 확정");
            Assert.That(_host.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="ArmyPercent").text, Is.EqualTo("100%"));
            int Count(string name)=>_host.GetComponentsInChildren<RectTransform>().Count(t=>t.name==name);
            Assert.That(Count("PlayedCard"), Is.Zero);
            Assert.That(Count("SummonPreview"), Is.Zero);
            var shade=_host.GetComponentsInChildren<UnityEngine.UI.Image>().Single(t=>t.name=="ResultShade");
            Assert.That(shade.raycastTarget,Is.False);
            Assert.That(Count("GroupPlacementHelp"), Is.Zero);
            if (!_touch)
            {
                Assert.That(Count("DismissHand"), Is.EqualTo(1));
                Tap("결과 닫기");
            }
            else Tap("넘기기");
            Assert.That(run.Phase,Is.EqualTo("prepare"));
            Assert.That(Count("PlayedCard"), Is.EqualTo(5));
            Assert.That(Count("SummonPreview"), Is.EqualTo(1));
            Assert.That(Count("ResultShade"), Is.Zero);
            Assert.That(Count("DismissHand"), Is.Zero);
            if (!_touch && run.Survivors>1) Assert.That(Count("GroupPlacementHelp"), Is.EqualTo(1));
        }

        [Test]
        public void ChangingForecastIsReadOnlyAndCancelClosesTheComparison()
        {
            var run = Hand(SiegePotion.Joker);
            Tap("SpecialSlot1");
            Tap("SpecialTarget2");
            Tap("JokerSuit3");
            var state = run.CaptureProgress();
            var high = Find("SpecialChoice51");
            var low = Find("SpecialChoice39");
            var pointer = new PointerEventData(EventSystem.current);
            high.OnPointerEnter(pointer);
            string Header() => _host.GetComponentsInChildren<TMP_Text>()
                .Single(t => t.name == "ForecastRank" && t.transform.parent.name == "After").text;
            Assert.That(Header(), Does.Contain("♠A").And.Contain("원페어"));
            low.OnPointerEnter(pointer);
            Assert.That(Header(), Does.Contain("♠2"));
            high.OnPointerEnter(pointer);
            Assert.That(run.CaptureProgress(), Is.EqualTo(state));
            if (_touch)
            {
                pointer.eligibleForClick = true;
                typeof(SiegeButton).GetField("EarliestPress", Private).SetValue(high, 0f);
                high.OnPointerDown(pointer);
                typeof(SiegeButton).GetField("_start", Private).SetValue(high, Time.unscaledTime - .5f);
                high.OnPointerUp(pointer);
                Assert.That(pointer.eligibleForClick, Is.False);
                high.OnPointerClick(pointer);
                Assert.That(run.SpecialUsed, Is.EqualTo(SiegePotion.None));
            }
            CaptureForecast("Joker");
            Tap("선택 취소");
            Assert.That(_host.GetComponentsInChildren<TMP_Text>().Any(t => t.name == "ForecastRank"), Is.False);
            Assert.That(run.CaptureProgress(), Is.EqualTo(state));
        }

        [Test]
        public void EncounterIconsExplainUpcomingPriceAndTimeLeft()
        {
            var run = Hand(SiegePotion.Oracle);
            void Change(string field, int value) => typeof(SiegeRun).GetField(field, Private).SetValue(run, value);
            Change("_shopWave", 5);
            Change("_shopPercent", 20);
            Change("_hatchWave", 4);
            Invoke("Redraw");
            RectTransform Effects() => _host.GetComponentsInChildren<RectTransform>().Single(t => t.name == "EventEffects");
            string[] Labels() => Effects().GetComponentsInChildren<TMP_Text>().Select(t => t.text).ToArray();
            Assert.That(Labels(), Has.Member("5R 상점 20% 할증"));
            Assert.That(Labels(), Has.Member("용의 알 · 3R 후 부화"));
            Assert.That(Effects().GetComponentsInChildren<SiegeEventToken>().Length, Is.EqualTo(2));
            Tap("SpecialSlot1");
            CaptureForecast("OracleAndEffects");
            Change("_shopPercent", 0);
            Change("_hatchWave", 0);
            Change("_healTaxUntil", 2);
            Invoke("Redraw");
            Assert.That(Labels().Single(), Does.Contain("회복비").And.Contain("2R 남음"));
            Change("_healTaxUntil", 0);
            Invoke("Redraw");
            Assert.That(_host.GetComponentsInChildren<RectTransform>().Any(t => t.name == "EventEffects"), Is.False);
        }

        private void CaptureForecast(string step)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var canvas = _host.GetComponentInChildren<Canvas>();
            int w = _touch ? 844 : 1920, h = _touch ? 390 : 1080;
            var camera = new GameObject("Forecast QA").AddComponent<Camera>();
            camera.enabled = false;
            var target = RenderTexture.GetTemporary(w, h, 24);
            var previous = RenderTexture.active;
            var mode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float distance = canvas.planeDistance;
            Texture2D frame = null;
            try
            {
                camera.orthographic = true;
                camera.orthographicSize = h / 2f;
                camera.aspect = (float)w / h;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1;
                Invoke("FitViewport", new Rect(0, 0, w, h), new Vector2(w, h));
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                frame = new Texture2D(w, h, TextureFormat.RGB24, false);
                frame.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                frame.Apply();
                string file = "V28-04-" + (_touch ? "Touch-" : "PC-") + step + ".png";
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(UnityEngine.Application.dataPath, "../Logs", file),
                    frame.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode = mode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = distance;
                RenderTexture.active = previous;
                camera.targetTexture = null;
                if (frame) Object.Destroy(frame);
                Object.Destroy(camera.gameObject);
                RenderTexture.ReleaseTemporary(target);
                Invoke("Fit");
            }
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

        [Test]
        public void MerchantRecognizesLossesShortfallAndPurchasedRarity()
        {
            var run = Market();
            var history = new SiegeHistory();
            for (int i = 0; i < 2; ++i)
            {
                var lost = SiegeRun.Create(i + 1, _json);
                typeof(SiegeRun).GetProperty("Phase").SetValue(lost, "lost");
                Assert.That(history.Add(lost, System.DateTime.Now), Is.True);
            }
            Set("_history", history);
            Invoke("Redraw");
            string Speech() => _host.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "MerchantSpeech").text;
            Assert.That(Speech(), Does.Contain("응원"));
            int money = run.Mana;
            typeof(SiegeRun).GetProperty("Mana").SetValue(run, 0);
            Invoke("Redraw");
            Assert.That(Speech(), Does.Contain($"마력 {run.Offer.Min(run.RelicPrice)} 더"));
            typeof(SiegeRun).GetProperty("Mana").SetValue(run, money);
            Invoke("Redraw");
            Tap("Relic1");
            Assert.That(Speech(), Does.Contain("에픽"));
            CaptureForecast("Merchant");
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
            var stockButton = Find("물약 구매 3");
            Assert.That(stockButton.transform.Find("SaleBadge") != null, Is.EqualTo(sale));
            if (sale)
            {
                var pointer = new PointerEventData(EventSystem.current) { position = stockButton.transform.position };
                stockButton.GetComponent<SiegePointer>().OnPointerClick(pointer);
                var hint = (TMP_Text)typeof(SiegeScreen).GetField("_hint", Private).GetValue(_screen);
                Assert.That(hint.text, Does.Contain("할인 전 " + visit));
                Invoke("HideTip");
                Assert.That(labels.Count(t => t.text == price.ToString()), Is.EqualTo(1));
            }
            var potion = Find("물약 구매").GetComponentsInChildren<TMP_Text>();
            Assert.That(potion.Any(t => t.text == "-25%"), Is.False);
            Assert.That(potion.Single(t => t.name == "ManaCost").text, Is.EqualTo((25 * (100 + modifier) / 100).ToString()));
            Assert.That(run.PotionSellPriceAt(0), Is.EqualTo(12));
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
