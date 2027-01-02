using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    // Simulate lifecycle messages separately. An interrupted press may have no release
    // or a delayed release, and touch IDs are not required to survive a pause.
    public sealed class SiegeInterruptionTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private GameObject _host;
        private SiegeScreen _screen;
        private Canvas _canvas;

        private T Read<T>(string name) => (T)typeof(SiegeScreen).GetField(name, Private).GetValue(_screen);
        private void Set(string name, object value) => typeof(SiegeScreen).GetField(name, Private).SetValue(_screen, value);
        private void Invoke(string name, params object[] args) => typeof(SiegeScreen).GetMethod(name, Private).Invoke(_screen, args);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Isolate the player's local progress.");
            _host = new GameObject("Interrupted touch");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen = _host.AddComponent<SiegeScreen>();
            _canvas = _host.GetComponentInChildren<Canvas>();
            Set("_desktop", false);
            Set("_coach", false);
            Invoke("Fit");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_screen)
            {
                // Prevent a failing test's synthetic task from leaking into teardown.
                Set("_profileWrite", null);
                Set("_historyWrite", null);
            }
            if (_host) Object.Destroy(_host);
            yield return null;
        }

        private static SiegeRun Route(int wave)
        {
            var run = SiegeRun.Create(678, Resources.Load<TextAsset>("SiegeBalance").text, null, 3);
            Assert.That(run.Offer, Does.Contain(43));
            run.Choose(43);
            for (int n = 1; n < wave; n++)
            {
                if (run.IsMarket)
                {
                    Assert.That(run.BuyRelic(run.Offer[0]), Is.True);
                    run.Choose(-1);
                }
                run.Reveal(-1);
                if (run.Mana >= run.UpgradeCost(3) + (n % 5 == 4 ? 70 : 0)) run.Upgrade(3);
                run.Fight();
                run.Tick(120);
                Assert.That(run.Wave, Is.EqualTo(n + 1));
            }
            return run;
        }

        private void Bind(SiegeRun run)
        {
            Set("_run", run);
            Invoke("Redraw");
            Canvas.ForceUpdateCanvases();
        }

        private SiegeButton Find(string name) =>
            _canvas.GetComponentsInChildren<SiegeButton>().Single(b => b.name == name);

        private PointerEventData Down(SiegeButton button, int id)
        {
            Canvas.ForceUpdateCanvases();
            Assert.That(button.IsInteractable(), Is.True, button.name);
            var rect = (RectTransform)button.transform;
            var e = new PointerEventData(EventSystem.current)
            {
                pointerId = id, button = PointerEventData.InputButton.Left, eligibleForClick = true,
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            e.pressPosition = e.position;
            var hits = new List<RaycastResult>();
            _canvas.GetComponent<GraphicRaycaster>().Raycast(e, hits);
            Assert.That(hits, Is.Not.Empty, button.name);
            e.pointerCurrentRaycast = hits[0];
            Assert.That(hits[0].gameObject.GetComponentInParent<SiegeButton>(), Is.SameAs(button), button.name);
            ExecuteEvents.Execute(button.gameObject, e, ExecuteEvents.pointerDownHandler);
            return e;
        }

        private static void Release(SiegeButton button, PointerEventData e)
        {
            if (!button || !button.isActiveAndEnabled) return;
            // The Input System computes its click decision before invoking OnPointerUp.
            bool dispatchClick = e.eligibleForClick;
            ExecuteEvents.Execute(button.gameObject, e, ExecuteEvents.pointerUpHandler);
            if (dispatchClick) ExecuteEvents.Execute(button.gameObject, e, ExecuteEvents.pointerClickHandler);
        }

        [UnityTest]
        public IEnumerator FocusLossDiscardsLateSaleConfirmationWithoutSellingTwice()
        {
            var run = Route(10);
            Bind(run);
            yield return new WaitForSecondsRealtime(.25f);
            int before = run.Mana, price = run.PotionSellPriceAt(0);
            var inventory = Find("물약 판매 1");
            Release(inventory, Down(inventory, 301));
            yield return new WaitForSecondsRealtime(.25f);
            var confirm = Find("판매 확정");
            var stale = Down(confirm, 302);
            Invoke("OnApplicationFocus", false);
            Invoke("OnApplicationFocus", true);
            Release(confirm, stale);
            Assert.That(run.Mana, Is.EqualTo(before), "A release after losing focus must not sell.");
            Assert.That(run.Potions, Is.EqualTo(1));
            yield return new WaitForSecondsRealtime(.25f);
            var fresh = Find("판매 확정");
            Release(fresh, Down(fresh, 303));
            Assert.That(run.Mana, Is.EqualTo(before + price));
            Assert.That(run.Potions, Is.Zero);
            Assert.That(run.IsMarket, Is.True);
        }

        [UnityTest]
        public IEnumerator TouchResultRequiresASeparateBattleTapInTheSameSlot()
        {
            var run = Route(1);
            Bind(run);
            Find("한 번에 공개").onClick.Invoke();
            yield return new WaitForSecondsRealtime(.55f);
            var skip = Find("넘기기");
            Assert.That(_canvas.GetComponentsInChildren<SiegeButton>().Any(b => b.name == "전투 시작"), Is.False);
            var army = run.Units.Where(u => u.Ally).Select(u => u.Id).ToArray();
            var cards = run.Cards.ToArray();
            int mana = run.Mana;
            var bounds = new Vector3[4];
            ((RectTransform)skip.transform).GetWorldCorners(bounds);
            Release(skip, Down(skip, 710));
            Assert.That(skip.gameObject.activeSelf, Is.False);
            Assert.That(Read<RectTransform>("_announcement").gameObject.activeSelf, Is.False);
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            Assert.That(run.Units.Where(u => u.Ally).Select(u => u.Id), Is.EqualTo(army));
            Assert.That(run.Cards, Is.EqualTo(cards));
            Assert.That(run.Mana, Is.EqualTo(mana));
            var fight = Find("전투 시작");
            // Let the canvas register the newly enabled target before raycasting the next tap.
            yield return null;
            var second = Down(fight, 711);
            var now = new Vector3[4];
            ((RectTransform)fight.transform).GetWorldCorners(now);
            Assert.That(now, Is.EqualTo(bounds));
            // A second finger landing during the guard must not start a fight on release.
            yield return new WaitForSecondsRealtime(.30f);
            Release(fight, second);
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            Release(fight, Down(fight, 712));
            Assert.That(run.Phase, Is.EqualTo("battle"));
        }

        [UnityTest]
        public IEnumerator TouchHeldAcrossResultTimeoutCannotStartBattle()
        {
            var run = Route(1);
            Bind(run);
            Find("한 번에 공개").onClick.Invoke();
            yield return new WaitForSecondsRealtime(.3f);
            var skip = Find("넘기기");
            var held = Down(skip, 741);
            Set("_summonAt", Time.unscaledTime);
            Invoke("AdvanceSummon");
            Assert.That(skip.gameObject.activeSelf, Is.False);
            var fight = Find("전투 시작");
            Release(fight, held);
            yield return null;
            Release(fight, Down(fight, 742));
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            yield return new WaitForSecondsRealtime(.30f);
            Release(fight, Down(fight, 743));
            Assert.That(run.Phase, Is.EqualTo("battle"));
        }

        [UnityTest]
        public IEnumerator RecoveryCanSkipShopWithNewTouchWhenOldTouchNeverEnded()
        {
            var run = Route(10);
            int before = run.Mana;
            var offer = run.Offer.ToArray();
            var strips = Read<Dictionary<string, Sprite[]>>("_strips");
            const string key = "Fx/MerchantWave";
            strips.Add(key, System.Array.Empty<Sprite>());
            try
            {
                for (int attempt = 1; attempt <= 2; attempt++)
                    LogAssert.Expect(LogType.Error, new Regex($@"\[Siege\] Redraw attempt={attempt} wave=10 phase=offer\b"));
                Bind(run);
                Assert.That(Read<bool>("_screenRecovery"), Is.True);
                yield return new WaitForSecondsRealtime(.25f);
                Down(Find("지나가기"), 401); // The OS never delivers Up.
                Invoke("OnApplicationPause", true);
                Invoke("OnApplicationPause", false);
                Assert.That(run.Offer, Is.EqualTo(offer));
            }
            finally { strips.Remove(key); }
            yield return new WaitForSecondsRealtime(.25f);
            var skip = Find("지나가기");
            Release(skip, Down(skip, 402));
            Assert.That(run.Phase, Is.EqualTo("draw"));
            Assert.That(run.Mana, Is.EqualTo(before));
            Assert.That(run.Wave, Is.EqualTo(10));
            Assert.That(Find("한 번에 공개").IsInteractable(), Is.True);
        }

        [UnityTest]
        public IEnumerator StaleNinthBattleRepairsTheScreenWithoutRerollingTheOffer()
        {
            var run = Route(9);
            run.Reveal(-1);
            if (run.Mana >= run.UpgradeCost(3) + 70) run.Upgrade(3);
            run.Fight();
            Bind(run);
            run.Tick(120); // Battle has committed, but screen refresh never ran.
            Assert.That(run.IsMarket, Is.True);
            Assert.That(run.Wave, Is.EqualTo(10));
            int mana = run.Mana;
            int[] offer = run.Offer.ToArray();
            yield return null;
            Assert.That(Find("지나가기").IsInteractable(), Is.True);
            Assert.That(run.Offer, Is.EqualTo(offer));
            Assert.That(run.Mana, Is.EqualTo(mana));
        }

        [UnityTest]
        public IEnumerator DiagnosticsUsesTheSettingsModalAndNeverCopiesWithoutStorage()
        {
            Invoke("OpenSettings");
            yield return new WaitForSecondsRealtime(.25f);
            var button = Find("진단 기록");
            Release(button, Down(button, 601));
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(Find("기록 복사").IsInteractable(), Is.False);
            var close = Find("돌아가기");
            Release(close, Down(close, 602));
            Assert.That(Find("닫기").IsInteractable(), Is.True);
            Assert.That(Read<bool>("_diagnosticPage"), Is.False);
        }

        [UnityTest]
        public IEnumerator FailedSaveTasksAreConsumedOnceAndNinthBattleStillOpensShop()
        {
            var run = Route(9);
            run.Reveal(-1);
            if (run.Mana >= run.UpgradeCost(3) + 70) run.Upgrade(3);
            run.Fight();
            Bind(run);
            Set("_speed", 2);
            var pending = new TaskCompletionSource<bool>();
            var other = new TaskCompletionSource<bool>();
            Set("_profileWrite", pending.Task);
            Set("_historyWrite", other.Task);
            yield return null;
            Assert.That(Read<Task<bool>>("_profileWrite"), Is.SameAs(pending.Task));
            Assert.That(Read<Task<bool>>("_historyWrite"), Is.SameAs(other.Task));
            pending.SetException(new IOException("Injected codex failure"));
            other.SetCanceled();
            // Run the actual screen update. Both errors must be consumed even if the first fails.
            yield return null;
            Assert.That(Read<Task<bool>>("_profileWrite"), Is.Null);
            Assert.That(Read<Task<bool>>("_historyWrite"), Is.Null);
            Assert.That(Read<bool>("_saveFailed"), Is.True);
            Assert.That(Read<bool>("_historyFailed"), Is.True);
            Assert.That(Read<bool>("_profileDirty"), Is.True);
            float deadline = Time.realtimeSinceStartup + 45;
            while (run.Phase == "battle" && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(run.Wave, Is.EqualTo(10));
            Assert.That(run.IsMarket, Is.True);
            Assert.That(run.Offer, Is.EqualTo(Route(10).Offer));
            yield return new WaitForSecondsRealtime(.25f);
            var skip = Find("지나가기");
            Release(skip, Down(skip, 501));
            Assert.That(run.Phase, Is.EqualTo("draw"));
        }
    }
}
