using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeMerchantTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static bool Touch => UnityEngine.Application.isMobilePlatform ||
            System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private GameObject _host;
        private SiegeScreen _screen;
        private Canvas _canvas;
        private string _json;

        private T Read<T>(string field) => (T)typeof(SiegeScreen).GetField(field, Private).GetValue(_screen);
        private void Set(string field, object value) => typeof(SiegeScreen).GetField(field, Private).SetValue(_screen, value);
        private void Invoke(string name, params object[] args) => typeof(SiegeScreen).GetMethod(name, Private).Invoke(_screen, args);
        private Button Find(string name) => _canvas.GetComponentsInChildren<Button>().SingleOrDefault(b => b.name == name);
        private static string[] Texts(Component root) => root.GetComponentsInChildren<TMP_Text>()
            .Where(t => t.isActiveAndEnabled).Select(t => t.text).ToArray();
        private static string Amount(Component root, string id) =>
            root.GetComponentsInChildren<TMP_Text>().Single(t => t.name == id && t.isActiveAndEnabled).text;

        [UnitySetUp]
        public IEnumerator Create()
        {
            if (!UnityEngine.Application.isBatchMode)
                Assert.Ignore("Use batch mode so merchant tests do not touch the player's codex.");
            _host = new GameObject("Merchant test");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen = _host.AddComponent<SiegeScreen>();
            _canvas = _host.GetComponentInChildren<Canvas>();
            _json = Resources.Load<TextAsset>("SiegeBalance").text;
            Set("_desktop", !Touch);
            Set("_coach", false);
            Invoke("Fit");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_host) Object.Destroy(_host);
            yield return null;
        }

        private void Bind(SiegeRun run)
        {
            Set("_run", run);
            Invoke("Redraw");
            Canvas.ForceUpdateCanvases();
        }

        private SiegeRun Shop(int seed)
        {
            var run = SiegeRun.Create(seed, _json);
            run.Choose(run.Offer[0]);
            for (int wave = 1; wave < 5; wave++)
            {
                run.Reveal(-1);
                run.Fight();
                run.Tick(120);
            }
            Assert.That(run.Wave, Is.EqualTo(5));
            Assert.That(run.IsMarket, Is.True);
            Assert.That(run.Mana, Is.GreaterThanOrEqualTo(run.CurrentPotionPrice + run.RelicPrice(run.Offer[0])));
            return run;
        }

        private Button CheckButton(string name, bool enabled = true)
        {
            var b = Find(name);
            Assert.That(b, Is.Not.Null, name);
            Assert.That(b.IsInteractable(), Is.EqualTo(enabled), name);
            return b;
        }

        private PointerEventData Aim(Button button)
        {
            string name = button.name;
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var pointer = new PointerEventData(EventSystem.current)
            {
                pointerId = Touch ? 0 : -1,
                button = PointerEventData.InputButton.Left,
                eligibleForClick = true,
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            pointer.pressPosition = pointer.position;
            var hits = new List<RaycastResult>();
            _canvas.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null || hits.Count > 0)
            {
                Assert.That(hits, Is.Not.Empty, name);
                pointer.pointerCurrentRaycast = hits[0];
                Assert.That(hits[0].gameObject.GetComponentInParent<Button>(), Is.EqualTo(button),
                    name + " covered by " + hits[0].gameObject.name);
            }
            return pointer;
        }

        private IEnumerator Press(string name, bool enabled = true)
        {
            var button = CheckButton(name, enabled);
            float first = (float)typeof(SiegeButton).GetField("EarliestPress", Private).GetValue(button);
            Assert.That(first - Time.unscaledTime, Is.LessThan(3), name);
            while (Time.unscaledTime < first) yield return null;
            var pointer = Aim(button);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            yield return null;
        }

        [UnityTest]
        public IEnumerator RelicThenDiscountedPotion() => BuyBoth(26, false);

        [UnityTest]
        public IEnumerator PotionThenDiscountedRelic() => BuyBoth(12, true);

        private IEnumerator BuyBoth(int seed, bool potionFirst)
        {
            var run = Shop(seed);
            int id = run.Offer[0], relicPrice = run.RelicPrice(id), potionPrice = run.CurrentPotionPrice;
            int before = run.Mana;
            var kind = potionFirst ? SiegePotion.Fire : SiegePotion.Lightning;
            Assert.That(run.ShopPotion, Is.EqualTo(kind));
            Bind(run);
            yield return null;
            Assert.That(run.SaleSlot, Is.EqualTo(potionFirst ? 0 : 3));
            Assert.That(potionPrice, Is.EqualTo(potionFirst ? 30 : 22));
            Assert.That(Amount(_canvas, "ManaBalance"), Is.EqualTo(before.ToString()));
            Assert.That(Amount(CheckButton("Relic0"), "ManaCost"), Is.EqualTo(relicPrice.ToString()));
            var purchase = CheckButton("물약 구매");
            Assert.That(Amount(purchase, "ManaCost"), Is.EqualTo(potionPrice.ToString()));
            Assert.That(Texts(purchase), Has.Member(potionFirst ? "화염 물약" : "번개 물약"));
            Assert.That(BottleIcons(purchase), Is.EqualTo(new[] { "Potion" + kind }));
            CheckInventory(SiegePotion.Guard);
            Assert.That(Texts(_canvas).Count(s => s == "-25%"), Is.EqualTo(1));
            CheckButton("지나가기");
            yield return Press(potionFirst ? "물약 구매" : "Relic0");
            Assert.That(run.IsMarket, Is.True);
            Assert.That(Find("지나가기"), Is.Null);
            CheckButton("계속");
            CheckButton("물약 구매", !potionFirst);
            CheckButton("Relic0", potionFirst);
            CheckButton("Relic1", potionFirst);
            Assert.That(run.Mana, Is.EqualTo(before - (potionFirst ? potionPrice : relicPrice)));
            Assert.That(Amount(_canvas, "ManaBalance"), Is.EqualTo(run.Mana.ToString()));
            string remaining = potionFirst ? "Relic0" : "물약 구매";
            Assert.That(Texts(Find(remaining)), Has.Member("-25%"));
            Assert.That(Amount(Find(remaining), "ManaCost"), Is.EqualTo((potionFirst ? relicPrice : potionPrice).ToString()));
            yield return Capture(potionFirst ? "RelicSale" : "PotionSale");
            yield return Press(remaining);
            Assert.That(run.BoughtPotion && run.BoughtRelic, Is.True);
            Assert.That(run.Potions, Is.EqualTo(2));
            CheckInventory(SiegePotion.Guard, kind);
            Assert.That(run.PotionAt(1), Is.EqualTo(kind));
            Assert.That(run.PotionAt(2), Is.EqualTo(SiegePotion.None));
            Assert.That(run.Relics.Last(), Is.EqualTo(id));
            Assert.That(Read<SiegeCodex>("_codex").KnowsRelic(id), Is.True);
            Assert.That(run.Mana, Is.EqualTo(before - relicPrice - potionPrice));
            Assert.That(Amount(_canvas, "ManaBalance"), Is.EqualTo(run.Mana.ToString()));
            Assert.That(Texts(CheckButton("물약 구매", false)), Has.Member("구매 완료"));
            Assert.That(Texts(CheckButton("Relic0", false)), Has.Member("구매 완료"));
            Assert.That(Texts(CheckButton("Relic1", false)), Has.Member("판매 종료"));
            yield return Press("계속");
            Assert.That(run.Phase, Is.EqualTo("draw"));
            Assert.That(Amount(_canvas, "ManaBalance"), Is.EqualTo(run.Mana.ToString()));
            Assert.That(Find("물약 구매"), Is.Null);
        }

        [UnityTest]
        public IEnumerator SoldOutCardsShowActualZeroCounts()
        {
            var run = Shop(26);
            Assert.That(run.Relics, Has.Member(30));
            Assert.That(run.BuyRelic(31), Is.True);
            Assert.That(run.SynergyCount(0), Is.Zero);
            Assert.That(run.SynergyCount(3), Is.Zero);
            Bind(run);
            yield return null;
            foreach (int id in new[] { 38, 33 })
            {
                int index = run.Offer.ToList().IndexOf(id);
                Assert.That(index, Is.GreaterThanOrEqualTo(0));
                var card = CheckButton("Relic" + index, false);
                var text = Texts(card);
                Assert.That(text, Has.Member("판매 종료"));
                Assert.That(text, Has.Member("0/2"));
                Assert.That(text, Has.No.Member("4세트"));
            }
        }

        [UnityTest]
        public IEnumerator PassingAFullPriceMarketKeepsBothBalances()
        {
            var run = Shop(0);
            int mana = run.Mana;
            Bind(run);
            yield return null;
            Assert.That(run.SaleSlot, Is.EqualTo(-1));
            Assert.That(Texts(_canvas), Has.No.Member("-25%"));
            yield return Press("지나가기");
            Assert.That(run.Phase, Is.EqualTo("draw"));
            Assert.That(run.Potions, Is.EqualTo(1));
            Assert.That(run.Relics.Count, Is.EqualTo(1));
            Assert.That(run.Mana, Is.EqualTo(mana));
        }

        private static string[] BottleIcons(Component root) => root.GetComponentsInChildren<Image>()
            .Where(i => i.isActiveAndEnabled && i.sprite && i.name.StartsWith("Potion") && !i.name.StartsWith("PotionSlot"))
            .Select(i => i.name).ToArray();

        private void CheckInventory(params SiegePotion[] expected)
        {
            var row = _canvas.GetComponentsInChildren<Transform>().Single(t => t.name == "InventoryBottles");
            Assert.That(row.childCount, Is.EqualTo(3));
            Assert.That(BottleIcons(row), Is.EqualTo(expected.Select(k => "Potion" + k).ToArray()));
        }

        private void CheckSlot(SiegeRun run, int slot, SiegePotion expected, bool enabled, double remaining = 0)
        {
            var button = CheckButton("PotionSlot" + slot, enabled);
            var status = Read<RectTransform>("_topBar");
            Assert.That(button.transform.IsChildOf(status), Is.True);
            var local = status.InverseTransformPoint(button.transform.position);
            float x = local.x + status.rect.width * .5f;
            Assert.That(x, Is.EqualTo(293+82*slot).Within(.1f));
            Assert.That(Mathf.Abs(local.y), Is.LessThan(20));
            Assert.That(x+39,Is.LessThan(status.rect.width*.5f-286));
            Assert.That(run.PotionAt(slot), Is.EqualTo(expected), button.name);
            Assert.That(BottleIcons(button), Is.EqualTo(expected == SiegePotion.None
                ? System.Array.Empty<string>() : new[] { "Potion" + expected }), button.name);
            var timer = Read<TextMeshProUGUI[]>("_timerText")[slot];
            Assert.That(timer.transform.IsChildOf(button.transform), Is.True);
            string label = remaining > 0 ? (Mathf.CeilToInt((float)remaining * 10) / 10f).ToString("0.0")
                : expected == SiegePotion.None ? "-" : "";
            Assert.That(timer.text, Is.EqualTo(label), button.name);
            Assert.That(Texts(button).Contains("QWE"[slot].ToString()), Is.EqualTo(!Touch));
        }

        private IEnumerator InspectBottle(Button button, string stage, params string[] details)
        {
            var run = Read<SiegeRun>("_run");
            int mana = run.Mana, count = run.Potions;
            float first = (float)typeof(SiegeButton).GetField("EarliestPress", Private).GetValue(button);
            while (Time.unscaledTime < first) yield return null;
            var pointer = Aim(button);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            if (Touch)
            {
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
                yield return new WaitForSecondsRealtime(.4f);
            }
            // Inject the synthetic cursor location because batch mode may have no physical pointer.
            Assert.That(Read<RectTransform>("_inspecting"), Is.EqualTo(button.transform));
            Invoke("ShowTip", pointer.position);
            var tip = Read<TMP_Text>("_hint");
            Assert.That(tip.isActiveAndEnabled, Is.True);
            foreach (var detail in details) Assert.That(tip.text, Does.Contain(detail));
            tip.ForceMeshUpdate();
            Assert.That(tip.isTextTruncated, Is.False, tip.text);
            if (stage != null) yield return Capture(stage);
            if (Touch)
            {
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
                Assert.That(pointer.eligibleForClick, Is.False);
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            }
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Assert.That(tip.isActiveAndEnabled, Is.False);
            Assert.That(run.Mana, Is.EqualTo(mana));
            Assert.That(run.Potions, Is.EqualTo(count));
        }

        [UnityTest]
        public IEnumerator ThreeDifferentBottlesCanBeInspectedAndUsedOutOfOrder()
        {
            var run = Shop(5);
            Assert.That(run.ShopPotion, Is.EqualTo(SiegePotion.Lightning));
            Assert.That(run.BuyPotion(), Is.True);
            run.Choose(-1);
            for (int wave = 5; wave < 10; wave++)
            {
                run.Reveal(-1);
                if (wave < 9 && run.Mana >= run.UpgradeCost(3) + 30) run.Upgrade(3);
                run.Fight();
                run.Tick(120);
            }
            Assert.That(run.Wave, Is.EqualTo(10));
            Assert.That(run.ShopPotion, Is.EqualTo(SiegePotion.Acid));
            Bind(run);
            yield return null;
            CheckInventory(SiegePotion.Guard, SiegePotion.Lightning);
            yield return InspectBottle(CheckButton("물약 구매"), "AcidOffer", "산성 물약", "적 전체", "14%", "50%");
            int price = run.CurrentPotionPrice, before = run.Mana;
            yield return Press("물약 구매");
            Assert.That(run.Mana, Is.EqualTo(before - price));
            CheckInventory(SiegePotion.Guard, SiegePotion.Lightning, SiegePotion.Acid);
            yield return InspectBottle(CheckButton("물약 구매", false), "AcidBought", "산성 물약", "14%");
            yield return Press("계속");
            Assert.That(run.Phase, Is.EqualTo("draw"));
            run.Reveal(-1);
            run.Fight();
            // Freeze only automatic simulation so no ordinary attacks change HP between clicks.
            _screen.enabled = false;
            Bind(run);
            CheckSlot(run, 0, SiegePotion.Guard, true);
            CheckSlot(run, 1, SiegePotion.Lightning, true);
            CheckSlot(run, 2, SiegePotion.Acid, true);
            yield return Capture("ThreeBottles");
            yield return InspectBottle(Find("PotionSlot0"), null, "수호 물약", "3초", "30%");
            yield return InspectBottle(Find("PotionSlot1"), "LightningHint", "번개 물약", "3명", "25%", "50%");
            yield return InspectBottle(Find("PotionSlot2"), null, "산성 물약", "14%");
            var enemies = run.Units.Where(u => !u.Ally && u.Hp > 0).ToArray();
            var hp = enemies.Select(u => u.Hp).ToArray();
            Assert.That(enemies.Length, Is.GreaterThan(3));
            yield return Press("PotionSlot1");
            Assert.That(enemies.Where((u, i) => u.Hp < hp[i]).Count(), Is.EqualTo(3));
            Assert.That(run.Potions, Is.EqualTo(2));
            CheckSlot(run, 0, SiegePotion.Guard, true);
            CheckSlot(run, 1, SiegePotion.None, false);
            CheckSlot(run, 2, SiegePotion.Acid, true);
            yield return Capture("MiddleEmpty");
            hp = enemies.Select(u => u.Hp).ToArray();
            yield return Press("PotionSlot1", false);
            Assert.That(enemies.Select(u => u.Hp), Is.EqualTo(hp));
            Assert.That(run.Potions, Is.EqualTo(2));
            Assert.That(run.PotionSecondsLeft, Is.Zero);
            yield return Press("PotionSlot0");
            Assert.That(run.PotionSecondsLeft, Is.EqualTo(3).Within(.001));
            CheckSlot(run, 0, SiegePotion.None, false, run.PotionSecondsLeft);
            CheckSlot(run, 2, SiegePotion.Acid, true);
            yield return Press("PotionSlot2");
            Assert.That(enemies.Where((u, i) => u.Hp < hp[i]).Count(), Is.EqualTo(enemies.Length));
            Assert.That(run.Potions, Is.Zero);
            CheckSlot(run, 2, SiegePotion.None, false);
        }

        [UnityTest]
        public IEnumerator PotionStaysFrozenDuringPauseAndRunsAtDoubleSpeed()
        {
            var run = Shop(0);
            Assert.That(run.ShopPotion, Is.EqualTo(SiegePotion.Guard));
            Assert.That(run.BuyPotion(), Is.True);
            run.Choose(-1);
            run.Reveal(-1);
            run.Fight();
            // Keep combat alive while measuring the clock, regardless of GPU or editor speed.
            foreach (var unit in run.Units)
                typeof(SiegeUnit).GetProperty("Cooldown", Private).SetValue(unit, 120d);
            Bind(run);
            yield return null;
            yield return Press("설정");
            yield return Press("정지");
            Assert.That(Read<bool>("_paused"), Is.True);
            yield return Press("PotionSlot0", false);
            yield return Press("PotionSlot1", false);
            yield return Press("PotionSlot2", false);
            Assert.That(run.Potions, Is.EqualTo(2));
            Assert.That(run.PotionSecondsLeft, Is.Zero);
            yield return Press("설정");
            yield return Press("계속");
            CheckSlot(run, 0, SiegePotion.Guard, true);
            CheckSlot(run, 1, SiegePotion.Guard, true);
            CheckSlot(run, 2, SiegePotion.None, false);
            yield return Press("PotionSlot0");
            Assert.That(run.Potions, Is.EqualTo(1));
            Assert.That(run.PotionSecondsLeft, Is.Positive);
            CheckSlot(run, 0, SiegePotion.None, false, run.PotionSecondsLeft);
            CheckSlot(run, 1, SiegePotion.Guard, false);
            yield return InspectBottle(Find("PotionSlot0"), null, "수호 물약 적용 중", "30%");
            yield return InspectBottle(Find("PotionSlot1"), null, "끝난 뒤 사용 가능");
            yield return Press("PotionSlot1", false);
            Assert.That(run.Potions, Is.EqualTo(1));
            yield return Press("설정");
            double left = run.PotionSecondsLeft;
            yield return Press("정지");
            yield return Press("PotionSlot1", false);
            yield return Press("1배속");
            CheckButton("2배속");
            yield return new WaitForSecondsRealtime(.12f);
            Assert.That(run.Potions, Is.EqualTo(1));
            Assert.That(run.PotionSecondsLeft, Is.EqualTo(left));
            CheckSlot(run, 0, SiegePotion.None, false, left);
            CheckSlot(run, 1, SiegePotion.Guard, false);
            yield return Press("설정");
            yield return Press("계속");
            double atResume = run.PotionSecondsLeft;
            float clock = Read<float>("_clock"), real = Time.unscaledTime;
            Assert.That(atResume, Is.Positive);
            do { yield return null; } while (Time.unscaledTime - real < .12f);
            float scaled = Read<float>("_clock") - clock;
            Assert.That(scaled, Is.EqualTo(2f * (Time.unscaledTime - real)).Within(.01f));
            Assert.That(run.PotionSecondsLeft, Is.EqualTo(System.Math.Max(0, atResume - scaled * 1.2)).Within(.017));
            Assert.That(run.PotionSecondsLeft, Is.LessThan(atResume));
            float limit = Time.unscaledTime + 3;
            while (run.PotionSecondsLeft > 0 && Time.unscaledTime < limit) yield return null;
            Assert.That(run.PotionSecondsLeft, Is.Zero);
            CheckSlot(run, 0, SiegePotion.None, false);
            CheckSlot(run, 1, SiegePotion.Guard, true);
            yield return Press("PotionSlot1");
            Assert.That(run.Potions, Is.Zero);
            Assert.That(run.PotionSecondsLeft, Is.Positive);
            CheckSlot(run, 1, SiegePotion.None, false, run.PotionSecondsLeft);
        }

        [UnityTest]
        public IEnumerator FinalRewardReturnsToTitleAndTheRecordedCrown()
        {
            var run = SiegeRun.Create(678, _json, null, 42);
            run.Choose(43);
            for (int wave = 1; wave <= 50; wave++)
            {
                Assert.That(run.Wave, Is.EqualTo(wave));
                if (run.IsMarket) run.Choose(run.Offer[0]);
                run.Reveal(-1);
                int reserve = wave % 5 == 4 ? 70 : 0;
                if (run.Mana >= run.UpgradeCost(3) + reserve) run.Upgrade(3);
                run.Fight();
                run.Tick(120);
                if (run.EliteReward && wave < 50) run.Choose(run.Offer[0]);
            }
            Assert.That(run.EliteReward, Is.True);
            Assert.That(run.Relics, Has.Member(9));
            Bind(run);
            yield return null;
            Assert.That(Find("물약 구매"), Is.Null);
            yield return Press("Relic0");
            Assert.That(run.Phase, Is.EqualTo("won"));
            CheckButton("다시 도전");
            Assert.That(Find("계속"), Is.Null);
            yield return Press("타이틀");
            Assert.That(Read<SiegeRun>("_run"), Is.Null);
            Assert.That(Find("다시 도전"), Is.Null);
            CheckButton("게임 시작");
            yield return Press("도감");
            yield return Press("유물");
            yield return Press("Entry9");
            var detail = _canvas.GetComponentsInChildren<Transform>().Single(t => t.name == "CodexDetail");
            Assert.That(Texts(detail), Has.Member("성왕의 왕관"));
            yield return Press("도감 닫기");
            CheckButton("게임 시작");
            Assert.That(Read<SiegeRun>("_run"), Is.Null);
        }

        private IEnumerator Capture(string stage)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            int w = Touch ? 844 : 1920, h = Touch ? 390 : 1080;
            var camera = new GameObject("Market capture").AddComponent<Camera>();
            camera.enabled = false;
            var target = RenderTexture.GetTemporary(w, h, 24);
            var previous = RenderTexture.active;
            var mode = _canvas.renderMode;
            var oldCamera = _canvas.worldCamera;
            float distance = _canvas.planeDistance;
            Texture2D frame = null;
            try
            {
                camera.orthographic = true;
                camera.orthographicSize = h / 2f;
                camera.aspect = (float)w / h;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.targetTexture = target;
                _canvas.renderMode = RenderMode.ScreenSpaceCamera;
                _canvas.worldCamera = camera;
                _canvas.planeDistance = 1;
                Invoke("FitViewport", new Rect(0, 0, w, h), new Vector2(w, h));
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                frame = new Texture2D(w, h, TextureFormat.RGB24, false);
                frame.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                frame.Apply();
                var path = Path.Combine(UnityEngine.Application.dataPath, "../Logs",
                    (Touch ? "TouchMerchant-" : "Merchant-") + stage + ".png");
                File.WriteAllBytes(path, frame.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                _canvas.renderMode = mode;
                _canvas.worldCamera = oldCamera;
                _canvas.planeDistance = distance;
                RenderTexture.active = previous;
                if (frame) Object.Destroy(frame);
                Object.Destroy(camera.gameObject);
                RenderTexture.ReleaseTemporary(target);
                Invoke("Fit");
                Canvas.ForceUpdateCanvases();
            }
            yield return null;
        }
    }
}
