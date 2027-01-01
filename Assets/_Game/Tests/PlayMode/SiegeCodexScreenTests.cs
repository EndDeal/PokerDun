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
    public sealed class SiegeCodexScreenTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly string[] Invaders = { "knight", "guard", "mage", "king", "midboss", "finalboss", "raider", "bastion", "bomber" };
        private static readonly System.Type Labels = typeof(SiegeScreen).Assembly.GetType(
            "PokerDungeon.Presentation.Siege.SiegeLabels", true);
        private static readonly string[] Relics = (string[])Labels.GetField("Names",
            BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        private static string UnitName(string key) => (string)Labels.GetMethod("UnitName",
            BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { key });
        private static string Monster(int index) => "hcds"[index / 10].ToString() + index % 10;

        private static string Icon(int id)
        {
            var path = (string)typeof(SiegeScreen).GetMethod("Icon", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { id });
            return Path.GetFileName(path);
        }

        private GameObject _host;
        private SiegeScreen _screen;
        private Canvas _canvas;
        private RectTransform _area;
        private bool _touch;
        private SiegeCodex Codex => (SiegeCodex)typeof(SiegeScreen).GetField("_codex", Private).GetValue(_screen);
        private SiegeRun Run => (SiegeRun)typeof(SiegeScreen).GetField("_run", Private).GetValue(_screen);
        private RectTransform Find(string name) => _area.GetComponentsInChildren<RectTransform>()
            .SingleOrDefault(t => t.name == name);
        private RectTransform Book => Find("Codex");
        private RectTransform Detail => Find("CodexDetail");
        private Button ButtonNamed(string name) => _area.GetComponentsInChildren<Button>().SingleOrDefault(b => b.name == name);
        private static string Text(Transform root) => string.Join("\n", root.GetComponentsInChildren<TMP_Text>()
            .Where(t => t.isActiveAndEnabled).Select(t => t.text));
        private static bool Ready(Button b) => b && b.isActiveAndEnabled && b.IsInteractable();
        private void Invoke(string method, params object[] args) =>
            typeof(SiegeScreen).GetMethod(method, Private).Invoke(_screen, args);

        [UnityTest]
        public IEnumerator DesktopDiscoveryAndStart() => Exercise(false);

        [UnityTest]
        public IEnumerator TouchDiscoveryAndStart() => Exercise(true);

        [UnityTearDown]
        public IEnumerator CleanUp()
        {
            if (_host) Object.Destroy(_host);
            yield return null;
        }

        private IEnumerator CreateScreen(bool touch)
        {
            // This fixture discovers the entire catalog. Never write it to a player's profile.
            if (!UnityEngine.Application.isBatchMode)
                Assert.Ignore("Run with -batchmode for an isolated, non-persistent codex.");
            _touch = touch;
            _host = new GameObject(touch ? "Touch codex test" : "Desktop codex test");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen = _host.AddComponent<SiegeScreen>();
            typeof(SiegeScreen).GetField("_practiceDone", Private).SetValue(_screen,true);
            typeof(SiegeScreen).GetField("_desktop", Private).SetValue(_screen, !touch);
            Invoke("Fit");
            Invoke("Redraw");
            _canvas = _host.GetComponentInChildren<Canvas>();
            _area = (RectTransform)_canvas.transform.Find("SafeArea");
            yield return null;
            Assert.That(Run, Is.Null);
            Assert.That(Book, Is.Null);
            Assert.That(Relics, Has.Length.EqualTo(60));
        }

        [UnityTest]
        public IEnumerator FirstRunOnlyRecordsAcquiredRelicSummonsAndEncounteredEnemies()
        {
            yield return CreateScreen(false);
            yield return Press("도감");
            yield return Press("도감 닫기");
            yield return Press("게임 시작");
            yield return Press("쉬움");
            Assert.That(Codex.CopyRelicIds(), Is.Empty, "Offers are not discoveries");
            Assert.That(Codex.CopyUnitKeys(), Is.Empty, "Preview is not combat");
            yield return Press("Relic0");
            yield return Press("한 번에 공개");
            Assert.That(Codex.CopyRelicIds(), Is.EquivalentTo(Run.Relics));
            var allies = Run.Units.Where(u => u.Ally).Select(u => u.Key).Distinct().ToArray();
            Assert.That(allies, Is.Not.Empty);
            Assert.That(Codex.CopyUnitKeys(), Is.EquivalentTo(allies));
            var enemies = Run.Units.Where(u => !u.Ally).Select(u => u.Key).Distinct().ToArray();
            Assert.That(enemies, Is.Not.Empty);
            yield return Press("전투 시작");
            foreach (var key in enemies) Assert.That(Codex.KnowsUnit(key), Is.True, key);
            Assert.That(Codex.KnowsUnit("midboss") || Codex.KnowsUnit("finalboss"), Is.False);
        }

        private IEnumerator Exercise(bool touch)
        {
            yield return CreateScreen(touch);
            yield return Capture("Title");
            yield return Press("도감");
            Assert.That(Book, Is.Not.Null);
            Assert.That(Run, Is.Null);
            foreach (var name in new[] { "몬스터", "침입자", "유물", "도감 닫기" })
                Assert.That(ButtonNamed(name), Is.Not.Null, name);

            // Check each type before seeding discoveries, including the real art underneath the tint.
            yield return FirstPage("몬스터");
            yield return Select(0);
            CheckHidden("h0");
            CheckLockedCell(0, "h0", UnitName("h0"));
            yield return Capture("Unknown");
            yield return FirstPage("침입자");
            yield return Select(0);
            CheckHidden(null);
            yield return FirstPage("유물");
            yield return Select(0);
            CheckHidden("0");
            yield return Select(26);
            Assert.That(Text(Detail), Does.Contain("0 / 6"));
            yield return Select(28);
            Assert.That(Text(Detail), Does.Contain("0 / 10"));
            foreach (int id in new[] { 56, 57 })
            {
                yield return Select(id);
                Assert.That(Text(Detail), Does.Contain("미발견").And.Not.Contain("서로 다른 유물"));
            }
            yield return FirstPage("유물");

            var codex = Codex;
            Assert.That(codex, Is.Not.Null);
            Assert.That(codex.CopyUnitKeys(), Is.Empty);
            Assert.That(codex.CopyRelicIds(), Is.Empty);
            Assert.That(codex.DiscoverUnit("h0"), Is.True);
            Assert.That(codex.DiscoverUnit("king"), Is.True);
            Assert.That(codex.DiscoverRelic(0), Is.True);
            Invoke("Redraw");
            yield return null;
            yield return FirstPage("몬스터");
            yield return Select(0);
            CheckKnown(UnitName("h0"), "h0");
            yield return Capture("Partial");
            yield return Select(1);
            CheckHidden("h1");
            CheckLockedCell(1, "h1", UnitName("h1"));
            yield return FirstPage("유물");
            yield return Select(0);
            CheckKnown(Relics[0], "0");
            yield return Select(1);
            CheckHidden("1");
            CheckLockedCell(1, "1", Relics[1]);
            var kingPage = new HashSet<int>();
            yield return InspectBosses(kingPage, true);
            Assert.That(kingPage, Has.Count.EqualTo(1));
            Assert.That(codex.DiscoverUnit("midboss"), Is.True);
            Invoke("Redraw");
            yield return null;
            var middlePage = new HashSet<int>();
            yield return InspectBosses(middlePage);
            Assert.That(middlePage, Has.Count.EqualTo(2));
            Assert.That(middlePage.IsSupersetOf(kingPage), Is.True);
            yield return FirstPage("침입자");
            yield return Select(middlePage.Except(kingPage).Single());
            yield return Capture("Midboss");

            for (int i = 1; i < 40; i++) Assert.That(codex.DiscoverUnit(Monster(i)), Is.True, Monster(i));
            foreach (var key in Invaders.Where(k => !codex.KnowsUnit(k))) Assert.That(codex.DiscoverUnit(key), Is.True, key);
            // Being available in the next run must not reveal a relic before acquisition.
            for (int i = 1; i < 6; i++) Assert.That(codex.DiscoverRelic(i), Is.True);
            yield return FirstPage("유물");
            yield return Select(26);
            CheckHidden("26");
            Assert.That(Text(Detail), Does.Contain("6 / 6").And.Contain("시작 유물 · 엘리트 보상 · 보부상"));
            yield return Capture("SpringUnlocked");
            yield return Select(28);
            CheckHidden("28");
            Assert.That(Text(Detail), Does.Contain("6 / 10").And.Contain("다음 판부터"));
            yield return Capture("GemProgress");
            for (int i = 6; i < Relics.Length; i++) Assert.That(codex.DiscoverRelic(i), Is.True, "relic " + i);
            Assert.That(codex.CopyUnitKeys(), Has.Length.EqualTo(49));
            Assert.That(codex.CopyRelicIds(), Is.EquivalentTo(Enumerable.Range(0, 60)));
            Invoke("Redraw");
            yield return null;
            yield return Browse("몬스터", 40, "Monsters");
            yield return Browse("침입자", Invaders.Length, "Invaders");
            yield return Browse("유물", Relics.Length, "Relics");
            Assert.That(Run, Is.Null);
            yield return Press("도감 닫기");
            Assert.That(Book, Is.Null);
            Assert.That(Detail, Is.Null);
            Assert.That(Run, Is.Null);
            Assert.That(Ready(ButtonNamed("도감")), Is.True);
            yield return StartAndCompare();
        }

        // The three boss keys must unlock independently, regardless of shared artwork or tab order.
        private IEnumerator InspectBosses(HashSet<int> visible, bool onlyKing = false)
        {
            yield return FirstPage("침입자");
            for (int i = 0; i < Invaders.Length; i++)
            {
                yield return Select(i);
                if (Text(Detail).Contains("미발견")) CheckHidden(null);
                else
                {
                    if (onlyKing) CheckKnown(UnitName("king"), "king");
                    Assert.That(Text(Detail), Is.Not.Empty);
                    visible.Add(i);
                }
            }
        }

        private IEnumerator FirstPage(string tab)
        {
            var button = ButtonNamed(tab);
            Assert.That(button, Is.Not.Null, tab);
            if (Ready(button)) yield return Press(tab);
            for (int i = 0; ButtonNamed("Entry0") == null && Ready(ButtonNamed("이전 쪽")); i++)
            {
                Assert.That(i, Is.LessThan(48), tab);
                yield return Press("이전 쪽");
            }
            Assert.That(ButtonNamed("Entry0"), Is.Not.Null, tab);
        }

        private IEnumerator Select(int index)
        {
            string name = "Entry" + index;
            for (int n = 0; ButtonNamed(name) == null && Ready(ButtonNamed("다음 쪽")); n++)
            {
                Assert.That(n, Is.LessThan(48), name);
                yield return Press("다음 쪽");
            }
            yield return Press(name);
            Assert.That(Detail, Is.Not.Null);
        }

        private IEnumerator Browse(string tab, int count, string stage)
        {
            yield return FirstPage(tab);
            var seen = new HashSet<int>();
            int pages = 0;
            var invaderDetails = new HashSet<string>();
            while (true)
            {
                var indices = Book.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Entry"))
                    .Select(b => int.Parse(b.name.Substring(5))).OrderBy(i => i).ToArray();
                Assert.That(indices, Is.Not.Empty, tab);
                foreach (int i in indices)
                {
                    Assert.That(i, Is.InRange(0, count - 1), tab);
                    Assert.That(seen.Add(i), Is.True, tab + " duplicate " + i);
                }
                foreach (int index in indices)
                {
                    yield return Select(index);
                    if (tab == "유물") CheckKnown(Relics[index], Icon(index));
                    else if (tab == "침입자")
                    {
                        // These are distinct discoveries even when the art reuses the king.
                        var text = Text(Detail);
                        Assert.That(text, Is.Not.Empty);
                        Assert.That(text, Does.Not.Contain("미발견"));
                        Assert.That(invaderDetails.Add(text), Is.True, "Duplicate invader " + index);
                    }
                    else
                    {
                        string key = Monster(index);
                        CheckKnown(UnitName(key), key);
                    }
                    CheckText(Detail);
                }
                pages++;
                if (!Ready(ButtonNamed("다음 쪽"))) break;
                CheckLayout(Book, null);
                yield return Press("다음 쪽");
            }
            if (tab == "침입자")
                foreach (string key in Invaders.Take(4))
                    Assert.That(invaderDetails.Any(text => text.Contains(UnitName(key))), Is.True, key);
            Assert.That(seen, Is.EquivalentTo(Enumerable.Range(0, count)), tab);
            Assert.That(ButtonNamed("Entry" + (count - 1)), Is.Not.Null, tab);
            yield return Capture(stage);
            if (pages > 1)
            {
                yield return Press("이전 쪽");
                Assert.That(ButtonNamed("Entry" + (count - 1)), Is.Null, tab);
                yield return Press("다음 쪽");
                Assert.That(ButtonNamed("Entry" + (count - 1)), Is.Not.Null, tab);
            }
        }

        private static Image Portrait(Transform root, string texture)
        {
            var image = root.GetComponentsInChildren<Image>().FirstOrDefault(i => i.isActiveAndEnabled &&
                i.sprite && i.sprite.texture.name == texture && i.color.a > 0 && i.rectTransform.rect.size.sqrMagnitude > 0);
            Assert.That(image, Is.Not.Null, root.name + " missing visible art " + texture);
            return image;
        }

        private void CheckLockedCell(int index, string texture, string name)
        {
            var cell = ButtonNamed("Entry" + index).transform;
            Assert.That(Text(cell), Does.Not.Contain(name));
            Assert.That(Portrait(cell, texture).color.maxColorComponent, Is.LessThan(.5f), name);
        }

        private void CheckHidden(string texture)
        {
            string text = Text(Detail);
            Assert.That(text, Does.Contain("미발견"));
            foreach (string name in Relics.Concat(Invaders.Take(4).Select(UnitName))
                         .Concat(Enumerable.Range(0, 40).Select(i => UnitName(Monster(i)))))
                Assert.That(text, Does.Not.Contain(name), "Undiscovered detail");
            Assert.That(text, Does.Not.Match(@"(?i)HP\s*\d|(?:체력|공격력|피해량)\s*\d|\d+%"));
            if (texture == null) return;
            var tint = Portrait(Detail, texture).color;
            Assert.That(tint.maxColorComponent, Is.LessThan(.5f), "Expected silhouette " + texture);
        }

        private void CheckKnown(string name, string texture)
        {
            string text = Text(Detail);
            Assert.That(text, Does.Contain(name));
            Assert.That(text, Does.Not.Contain("미발견"));
            Assert.That(Portrait(Detail, texture).color.maxColorComponent, Is.GreaterThan(.5f), name);
        }

        private IEnumerator StartAndCompare()
        {
            yield return Press("게임 시작");
            yield return Press("쉬움");
            var actual = Run;
            Assert.That(actual, Is.Not.Null);
            int seed = (int)typeof(SiegeRun).GetField("_seed", Private).GetValue(actual);
            Assert.That(actual.Difficulty, Is.EqualTo(0));
            var reference = SiegeRun.CreateForProfile(seed, Resources.Load<TextAsset>("SiegeBalance").text,
                null, Codex, difficulty: 0);
            Debug.Log($"[SiegeCodex] touch={_touch}, seed={seed}");
            Assert.That(actual.Phase, Is.EqualTo("offer"));
            Assert.That(actual.Offer, Is.EqualTo(reference.Offer));
            Assert.That(actual.Relics, Is.Empty);
            Assert.That(actual.Mana, Is.EqualTo(reference.Mana));
            for (int i = 0; i < 3; i++)
                Assert.That(Text(ButtonNamed("Relic" + i).transform), Does.Contain(Relics[reference.Offer[i]]));
            reference.Choose(reference.Offer[0]);
            yield return Press("Relic0");
            Assert.That(actual.Relics, Is.EqualTo(reference.Relics));
            reference.Reveal(-1);
            yield return Press("한 번에 공개");
            Assert.That(actual.Cards, Is.EqualTo(reference.Cards));
            Assert.That(actual.Summons, Is.EqualTo(reference.Summons));
            Assert.That(actual.Mana, Is.EqualTo(reference.Mana));
            if (_touch) yield return Press("넘기기");
            // Run both battles on the same clock. Leave the real button callback wired.
            _screen.enabled = false;
            yield return Press("전투 시작");
            Assert.That(actual.Phase, Is.EqualTo("battle"));
            reference.Fight();
            reference.Tick(120f);
            actual.Tick(120f);
            Assert.That(actual.Phase, Is.Not.EqualTo("battle"));
            Assert.That(actual.Phase, Is.EqualTo(reference.Phase));
            Assert.That(actual.Wave, Is.EqualTo(reference.Wave));
            Assert.That(actual.Survivors, Is.EqualTo(reference.Survivors));
            Assert.That(actual.Mana, Is.EqualTo(reference.Mana));
            Assert.That(actual.Units.Select(u => (u.Key, u.Hp)), Is.EqualTo(reference.Units.Select(u => (u.Key, u.Hp))));
        }

        private IEnumerator Press(string name)
        {
            var button = ButtonNamed(name);
            Assert.That(Ready(button), Is.True, name);
            if (button is SiegeButton)
            {
                float earliest = (float)typeof(SiegeButton).GetField("EarliestPress", Private).GetValue(button);
                Assert.That(earliest - Time.unscaledTime, Is.LessThan(5f), name);
                while (Time.unscaledTime < earliest) yield return null;
            }
            Canvas.ForceUpdateCanvases();
            var pointer = Center(button, null);
            pointer.button = PointerEventData.InputButton.Left;
            pointer.pointerId = _touch ? 0 : -1;
            pointer.eligibleForClick = true;
            pointer.pressPosition = pointer.position;
            Assert.That(ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler), Is.True, name);
            Assert.That(ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler), Is.True, name);
            Assert.That(pointer.eligibleForClick, Is.True, name);
            Assert.That(ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler), Is.True, name);
            yield return null;
        }

        private PointerEventData Center(Button button, Camera camera)
        {
            var rect = (RectTransform)button.transform.Find("CardAction") ?? (RectTransform)button.transform;
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center))
            };
            var hits = new List<RaycastResult>();
            _canvas.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
            if (hits.Count == 0 && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null &&
                button.targetGraphic.depth < 0)
            {
                Debug.Log("[SiegeCodex] headless raycast unverified " + button.name);
                return pointer;
            }
            Assert.That(hits, Is.Not.Empty, button.name + " at " + pointer.position);
            pointer.pointerCurrentRaycast = hits[0];
            var hit = hits[0].gameObject;
            Assert.That(hit.GetComponentInParent<Button>(), Is.EqualTo(button), button.name + " hit " + hit.name);
            return pointer;
        }

        private void CheckLayout(RectTransform root, Camera camera)
        {
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4];
            foreach (var button in root.GetComponentsInChildren<Button>())
            {
                var rect = (RectTransform)button.transform;
                rect.GetWorldCorners(corners);
                Assert.That(rect.rect.width, Is.Positive, button.name);
                Assert.That(rect.rect.height, Is.Positive, button.name);
                foreach (var p in corners) Inside(_area, p, button.name);
                if (Ready(button)) Center(button, camera);
            }
            CheckText(root);
        }

        private static void Inside(RectTransform frame, Vector3 point, string label)
        {
            var p = frame.InverseTransformPoint(point);
            var r = frame.rect;
            if (p.x < r.xMin - .5f || p.x > r.xMax + .5f || p.y < r.yMin - .5f || p.y > r.yMax + .5f)
                Assert.Fail($"{label} at {p} outside {frame.name} {r}");
        }

        private void CheckText(RectTransform root)
        {
            var detail = Detail;
            foreach (var label in root.GetComponentsInChildren<TMP_Text>())
            {
                if (!label.isActiveAndEnabled || string.IsNullOrWhiteSpace(label.text)) continue;
                label.ForceMeshUpdate();
                Assert.That(label.isTextOverflowing || label.isTextTruncated, Is.False, label.text);
                var info = label.textInfo;
                var frame = detail && label.transform.IsChildOf(detail) ? detail : root;
                for (int i = 0; i < info.characterCount; i++)
                {
                    var ch = info.characterInfo[i];
                    if (!ch.isVisible) continue;
                    var a = label.transform.TransformPoint(ch.bottomLeft);
                    var b = label.transform.TransformPoint(ch.topRight);
                    Inside(_area, a, label.text);
                    Inside(_area, b, label.text);
                    Inside(frame, a, label.text);
                    Inside(frame, b, label.text);
                }
            }
        }

        private IEnumerator Capture(string stage)
        {
            string name = (_touch ? "TouchCodex-" : "Codex-") + stage;
            int width = _touch ? 800 : 1920, height = _touch ? 360 : 1080;
            int inset = _touch ? 32 : 0;
            var size = new Vector2(width, height);
            var safe = new Rect(inset, 0, width - inset * 2, height);
            var active = RenderTexture.active;
            var mode = _canvas.renderMode;
            var original = _canvas.worldCamera;
            var distance = _canvas.planeDistance;
            Camera camera = null;
            RenderTexture target = null;
            Texture2D image = null;
            try
            {
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                {
                    camera = new GameObject(name).AddComponent<Camera>();
                    camera.enabled = false;
                    camera.orthographic = true;
                    camera.orthographicSize = height / 2f;
                    camera.aspect = (float)width / height;
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = Color.black;
                    target = RenderTexture.GetTemporary(width, height, 24);
                    camera.targetTexture = target;
                    _canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    _canvas.worldCamera = camera;
                    _canvas.planeDistance = 1;
                }
                Invoke("FitViewport", safe, size);
                Canvas.ForceUpdateCanvases();
                Assert.That(_area.anchoredPosition, Is.EqualTo(safe.center - size / 2));
                float fit = Mathf.Min(safe.width / 1600, safe.height / 900);
                Assert.That(_area.rect.size, Is.EqualTo(new Vector2(1600, 900)));
                Assert.That(_area.localScale.x, Is.EqualTo(fit).Within(.001f));
                Assert.That(_area.localScale.y, Is.EqualTo(fit).Within(.001f));
                if (camera)
                {
                    camera.Render();
                    RenderTexture.active = target;
                    image = new Texture2D(width, height, TextureFormat.RGB24, false);
                    image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    image.Apply();
                    string folder = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "../Logs"));
                    Directory.CreateDirectory(folder);
                    File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
                    var colors = Enumerable.Range(0, 32 * 18).Select(i => (Color32)image.GetPixel(
                        (2 * (i % 32) + 1) * width / 64, (2 * (i / 32) + 1) * height / 36));
                    Assert.That(colors.Distinct().Count(), Is.GreaterThan(8), name);
                }
                CheckLayout(stage == "Title" ? _area : Book, camera);
            }
            finally
            {
                if (camera) camera.targetTexture = null;
                _canvas.renderMode = mode;
                _canvas.worldCamera = original;
                _canvas.planeDistance = distance;
                RenderTexture.active = active;
                if (image) Object.Destroy(image);
                if (camera) Object.Destroy(camera.gameObject);
                if (target) RenderTexture.ReleaseTemporary(target);
                Invoke("Fit");
                Canvas.ForceUpdateCanvases();
            }
            // Let the overlay rebuild its raycast depths after detaching the capture camera.
            yield return null;
        }
    }
}
