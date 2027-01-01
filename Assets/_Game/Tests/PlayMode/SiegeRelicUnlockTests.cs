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
    public sealed class SiegeRelicUnlockTests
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
        private static string Amount(Component root, string id) =>
            root.GetComponentsInChildren<TMP_Text>().Single(t => t.name == id && t.isActiveAndEnabled).text;

        [UnitySetUp]
        public IEnumerator Create()
        {
            if (!UnityEngine.Application.isBatchMode)
                Assert.Ignore("Use batch mode so unlock tests do not touch the player's codex.");
            _host = new GameObject("Relic unlock test");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen = _host.AddComponent<SiegeScreen>();
            _canvas = _host.GetComponentInChildren<Canvas>();
            _json = Resources.Load<TextAsset>("SiegeBalance").text;
            Set("_desktop", !Touch);
            Set("_practiceDone", true);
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
            var rect = (RectTransform)button.transform.Find("CardAction") ?? (RectTransform)button.transform;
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
            yield return null;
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

        private SiegeCodex Book => Read<SiegeCodex>("_codex");
        private SiegeHistory History => Read<SiegeHistory>("_history");
        private Transform Panel => _canvas.GetComponentsInChildren<Transform>().SingleOrDefault(t => t.name == "RelicUnlock");

        private SiegeRun Begin()
        {
            var run = SiegeRun.CreateForProfile(16408, _json, null, Book, difficulty: 0);
            Set("_run", run);
            Invoke("CaptureUnlockBaseline");
            run.Choose(run.Offer[0]);
            Invoke("RecordDiscoveries");
            return run;
        }

        private void Finish(SiegeRun run, bool won)
        {
            Assert.That(Read<SiegeRun>("_run"), Is.SameAs(run));
            if (won) run.Reveal(-1);
            typeof(SiegeRun).GetProperty("Wave").SetValue(run, won ? 50 : 24);
            typeof(SiegeRun).GetProperty("Phase").SetValue(run, won ? "won" : "lost");
            Invoke("Redraw");
            Canvas.ForceUpdateCanvases();
        }

        private void DiscoverThrough(int count)
        {
            for (int id = 0; id < 21 && Book.DiscoveredRelics < count; id++) Book.DiscoverRelic(id);
            Assert.That(Book.DiscoveredRelics, Is.EqualTo(count));
        }

        private void CheckPage(string name, int page, int pages)
        {
            var panel = Panel;
            Assert.That(panel, Is.Not.Null);
            var icon = panel.GetComponentsInChildren<Image>().Single(image => image.name == "UnlockIcon");
            Assert.That(icon.sprite, Is.Not.Null);
            Assert.That(Amount(panel, "UnlockName"), Is.EqualTo(name));
            Assert.That(Amount(panel, "UnlockPage"), Is.EqualTo($"{page} / {pages}"));
            var next = CheckButton(page == pages ? "결과 보기" : "다음 유물");
            Assert.That(next.transform.Find("ActionFace") != null, Is.EqualTo(page == pages));
            var victory = panel.GetComponentsInChildren<TMP_Text>().SingleOrDefault(t => t.name == "UnlockVictory");
            if (Read<SiegeRun>("_run").Phase == "won")
            {
                Assert.That(victory, Is.Not.Null);
                Assert.That(victory.text, Is.EqualTo("50라운드 승리"));
                Assert.That(victory.isTextOverflowing, Is.False);
            }
            else Assert.That(victory, Is.Null);
            Assert.That(History.Records.Count, Is.EqualTo(1));
            Assert.That(Find(page == pages ? "다음 유물" : "결과 보기"), Is.Null);
            Assert.That(Find("다시 도전"), Is.Null);
            Assert.That(Find("타이틀"), Is.Null);
        }

        private void CheckResults(SiegeRun run, int count = 1)
        {
            Assert.That(Panel, Is.Null);
            Assert.That(Find("결과 보기"), Is.Null);
            Assert.That(Find("다음 유물"), Is.Null);
            CheckButton("다시 도전");
            CheckButton("타이틀");
            Assert.That(History.Records.Count, Is.EqualTo(count));
            Assert.That(History.Records[0].Relics, Is.EqualTo(run.Relics));
            Assert.That(History.Records[0].Won, Is.EqualTo(run.Phase == "won"));
            Assert.That(History.Records[0].Survivors, Is.EqualTo(run.Survivors));
            var labels=_canvas.GetComponentsInChildren<TMP_Text>().Select(t=>t.text).ToArray();
            Assert.That(labels, Has.Member(run.Phase=="won" ? "최종 보스 처치" : "아군 전멸"));
            Assert.That(labels, Has.Member($"생존 아군  {run.Survivors}마리"));
            Assert.That(History.IsValid(), Is.True);
        }

        private IEnumerator ReadPages(SiegeRun run, string capture, params string[] names)
        {
            var owned = run.Relics.ToArray();
            var discovered = Book.CopyRelicIds();
            for (int i = 0; i < names.Length; i++)
            {
                yield return null;
                CheckPage(names[i], i + 1, names.Length);
                Invoke("Redraw");
                yield return null;
                CheckPage(names[i], i + 1, names.Length);
                if (capture != null && (i == 0 || i == names.Length - 1))
                    yield return Capture(capture + (i + 1));
                yield return Press(i == names.Length - 1 ? "결과 보기" : "다음 유물");
                Assert.That(Book.CopyRelicIds(), Is.EqualTo(discovered));
                Assert.That(run.Relics, Is.EqualTo(owned));
            }
            CheckResults(run);
            Assert.That(_canvas.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="UnlockedTotal").text,
                Is.EqualTo($"새 유물 {names.Length}종 해금"));
            Invoke("Redraw");
            yield return null;
            CheckResults(run);
            Assert.That(_canvas.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="UnlockedTotal").text,
                Is.EqualTo($"새 유물 {names.Length}종 해금"));
        }

        [UnityTest]
        public IEnumerator FirstAcquisitionAloneDoesNotShowAnUnlock()
        {
            Invoke("StartSession", false);
            Set("_coach", false);
            var run = Read<SiegeRun>("_run");
            int acquired = run.Offer[0];
            run.Choose(acquired);
            Invoke("RecordDiscoveries");
            Assert.That(Book.CopyRelicIds(), Is.EqualTo(new[] { acquired }));
            Finish(run, false);
            yield return null;
            CheckResults(run);
            Assert.That(_canvas.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="UnlockedTotal"),Is.False);
        }

        [UnityTest]
        public IEnumerator LossOrdersDiscoveryMilestonesBeforeTribesAndNeverReplaysDismissedPages()
        {
            DiscoverThrough(5);
            var run = Begin();
            DiscoverThrough(7);
            Book.AddTraits(2, 30);
            Book.AddTraits(0, 30);
            Set("_newUnlocks", (1 << 2) | 1);
            Finish(run, false);
            yield return ReadPages(run, "Loss", "샘물병", "가면의 가위", "무리의 맹세", "대지의 각인");
            Assert.That(Book.KnowsRelic(26), Is.False);
            Assert.That(Book.KnowsRelic(50), Is.False);
            yield return Press("다시 도전");
            Assert.That(Read<SiegeRun>("_run"), Is.Null);
            Assert.That(Panel, Is.Null);
            yield return Press("쉬움");
            var next = Read<SiegeRun>("_run");
            Assert.That(next, Is.Not.SameAs(run));
            Assert.That(next.Opening.Intersect(run.Opening), Is.Empty);
            next.Choose(next.Offer[0]);
            Invoke("RecordDiscoveries");
            Finish(next, false);
            yield return null;
            CheckResults(next, 2);
        }

        [UnityTest]
        public IEnumerator VictorySkipsLegacyBottleAndGemAndAlreadyOpenTribes()
        {
            Book.DiscoverRelic(26);
            Book.DiscoverRelic(28);
            Book.AddTraits(1, 5);
            DiscoverThrough(5);
            var run = Begin();
            DiscoverThrough(10);
            Finish(run, true);
            yield return ReadPages(run, "Win", "가면의 가위", "납빛 추");
            Assert.That(Book.HighestDifficulty, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator SingleGemUnlockIgnoresTheInputThatEndedTheRun()
        {
            DiscoverThrough(9);
            var run = Begin();
            DiscoverThrough(10);
            Finish(run, false);
            Invoke("AdvanceUnlock");
            CheckPage("탐욕의 보석", 1, 1);
            yield return ReadPages(run, "Gem", "탐욕의 보석");
            Assert.That(Book.KnowsRelic(28), Is.False);
        }

        [UnityTest]
        public IEnumerator EqualDiscoveryGoalsUseConfiguredOrder()
        {
            DiscoverThrough(17);
            var run = Begin();
            DiscoverThrough(18);
            Finish(run, false);
            yield return ReadPages(run, null, "최후의 횃불", "검흔 방패");
        }

        private IEnumerator Capture(string stage)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            int w = Touch ? 844 : 1920, h = Touch ? 390 : 1080;
            var camera = new GameObject("Unlock capture").AddComponent<Camera>();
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
                    (Touch ? "TouchUnlock-" : "Unlock-") + stage + ".png");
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
