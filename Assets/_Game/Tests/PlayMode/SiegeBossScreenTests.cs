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
    public sealed class SiegeBossScreenTests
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
        [UnitySetUp]
        public IEnumerator Create()
        {
            if (!UnityEngine.Application.isBatchMode)
                Assert.Ignore("Use batch mode so boss tests do not touch the player's codex.");
            _host = new GameObject("Boss telegraph test");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen = _host.AddComponent<SiegeScreen>();
            _canvas = _host.GetComponentInChildren<Canvas>();
            _json = Resources.Load<TextAsset>("SiegeBalance").text;
            _screen.enabled = false;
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

        private Button CheckButton(string name)
        {
            var b = Find(name);
            Assert.That(b, Is.Not.Null, name);
            Assert.That(b.IsInteractable(), Is.True, name);
            return b;
        }

        private IEnumerator Press(string name)
        {
            var button = CheckButton(name);
            float first = (float)typeof(SiegeButton).GetField("EarliestPress", Private).GetValue(button);
            Assert.That(first - Time.unscaledTime, Is.LessThan(3), name);
            while (Time.unscaledTime < first) yield return null;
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
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            yield return null;
        }

        [UnityTest]
        public IEnumerator LanceAtThirty() => CheckBoss(678, 30, "lance", "심판의 창");

        // At 91% Normal HP and attack, seed 9 loses on wave 41. Seed 14 preserves its previous
        // wave 50 target (204, 81), radii (38, 38, 52) and six impacts before victory.
        [UnityTest]
        public IEnumerator ThreeSunHitsAtFifty() => CheckBoss(14, 50, "sun", "태양 삼연참");

        [UnityTest]
        public IEnumerator FrostSlotDelaysThirdSunHitWithoutDuplicatingDamage()
        {
            // This route buys Frost at wave 30 and carries it into the final battle.
            var run = Prepare(87, 49, carryFrost: true);
            run.Fight();
            run.Tick(120f);
            Assert.That(run.Wave, Is.EqualTo(50));
            Assert.That(run.PotionAt(1), Is.EqualTo(SiegePotion.Frost));
            run.Choose(-1);
            run.Reveal(-1);
            var boss = run.Units.Single(u => u.Key == "king");
            var hits = new List<SiegeCue>();
            // Record incoming damage at risk. A lethal hit can leave a revived ally
            // with more HP than it had before the strike.
            int Received(SiegeUnit unit) =>
                (int)typeof(SiegeUnit).GetField("Taken", Private).GetValue(unit) +
                (int)typeof(SiegeUnit).GetField("Blocked", Private).GetValue(unit);
            var victims = new List<(SiegeUnit unit, int hp, float distanceSquared, int received)>();
            run.Cue += cue =>
            {
                if (cue.Kind != "sun") return;
                hits.Add(cue);
                if (cue.Amount != 3) return;
                // The cue precedes damage. Allies still move during Frost, so sample here.
                foreach (var u in run.Units)
                {
                    if (!u.Ally || u.Hp <= 0) continue;
                    float dx = u.X - cue.TargetX, dy = u.Y - cue.TargetY;
                    victims.Add((u, u.Hp, dx * dx + dy * dy, Received(u)));
                }
            };
            Bind(run);
            yield return null;
            yield return Press("전투 시작");
            for (int i = 0; i < 240 && (run.BossHit != 2 || run.BossProgress < .8f); i++) Step(run);
            Assert.That(hits.Select(h => h.Amount), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(run.BossTelegraph, Is.EqualTo("sun"));
            Assert.That(run.BossHit, Is.EqualTo(2));
            Assert.That(run.BossProgress, Is.InRange(.8f, .999f));
            float progress = run.BossProgress, x = run.BossTargetX, y = run.BossTargetY, radius = run.BossRadius;
            const string skill = "태양 삼연참";
            float width = CheckWarning(run, skill);
            var normal = Read<Image>("_castBar").color;
            Assert.That(run.Potions, Is.EqualTo(2));
            Assert.That(run.PotionAt(1), Is.EqualTo(SiegePotion.Frost));
            yield return Press("PotionSlot1");
            Assert.That(run.Potions, Is.EqualTo(1));
            Assert.That(run.PotionAt(0), Is.EqualTo(SiegePotion.Guard));
            Assert.That(run.PotionAt(1), Is.EqualTo(SiegePotion.None));
            Assert.That(Find("PotionSlot1").IsInteractable(), Is.False);
            double duration = run.FrostSecondsLeft;
            var data = Read<object>("_data");
            Assert.That(duration, Is.EqualTo((double)data.GetType().GetProperty("FrostSeconds").GetValue(data)).Within(1d / 60));
            Refresh();
            Assert.That(CheckWarning(run, skill), Is.EqualTo(width).Within(.1f));
            Assert.That(Read<Image>("_castBar").color, Is.Not.EqualTo(normal));
            yield return Capture("Sun50-Frozen");
            for (int i = 0; i < 240 && run.FrostSecondsLeft > 0; i++)
            {
                Step(run);
                Invoke("RefreshPotion");
                Assert.That(hits, Has.Count.EqualTo(2));
                Assert.That(run.BossHit, Is.EqualTo(2));
                Assert.That(run.BossProgress, Is.EqualTo(progress));
                Assert.That(run.BossRadius, Is.EqualTo(radius));
                if (i == 8)
                {
                    double remaining = run.FrostSecondsLeft;
                    Assert.That(remaining, Is.Positive.And.LessThan(duration));
                    yield return Press("설정");
                    yield return Press("정지");
                    Assert.That(Read<bool>("_paused"), Is.True);
                    _screen.enabled = true;
                    yield return null;
                    yield return null;
                    _screen.enabled = false;
                    Assert.That(run.FrostSecondsLeft, Is.EqualTo(remaining));
                    Assert.That(CheckWarning(run, skill), Is.EqualTo(width).Within(.1f));
                    yield return Press("설정");
                    yield return Press("계속");
                    Assert.That(Read<bool>("_paused"), Is.False);
                }
            }
            Assert.That(run.FrostSecondsLeft, Is.Zero);
            Assert.That(Read<Image>("_castBar").color, Is.EqualTo(normal));
            Step(run);
            Assert.That(run.BossProgress, Is.GreaterThan(progress));
            Assert.That(CheckWarning(run, skill), Is.GreaterThan(width));
            for (int i = 0; i < 30 && hits.Count == 2; i++) Step(run);
            Assert.That(hits.Select(h => h.Amount), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(hits[2].ActorId, Is.EqualTo(boss.Id));
            Assert.That(hits[2].TargetX, Is.EqualTo(x));
            Assert.That(hits[2].TargetY, Is.EqualTo(y));
            CheckCleared(run);

            // No front-line reduction, shield or concurrent hit on these allies in this seed.
            var damage = (double[])data.GetType().GetProperty("SunDamage").GetValue(data);
            int expected = (int)System.Math.Floor(boss.Attack * damage[2] + .5);
            Assert.That(radius, Is.EqualTo((float)(double)data.GetType().GetProperty("SunFinishRadius").GetValue(data)));
            int inside = victims.Count(v => v.distanceSquared <= radius * radius);
            Assert.That(inside, Is.InRange(1, victims.Count - 1));
            foreach (var v in victims)
                Assert.That(Received(v.unit) - v.received,
                    Is.EqualTo(v.distanceSquared <= radius * radius ? System.Math.Min(expected, v.hp) : 0),
                    $"Sun hit 3, unit {v.unit.Id}");
            Debug.Log($"[BossFrost] inside={inside} outside={victims.Count - inside} damage={expected}");
            for (int i = 0; i < 30; i++) Step(run);
            Assert.That(hits, Has.Count.EqualTo(3));
            Assert.That(run.Potions, Is.EqualTo(1));
        }

        private SiegeRun Prepare(int seed, int target, bool carryFrost = false)
        {
            bool focus = seed == 678;
            var run = SiegeRun.Create(seed, _json, null, 3);
            Assert.That(run.Offer[0], Is.EqualTo(43));
            run.Choose(43);
            for (int wave = 1; wave <= target; wave++)
            {
                Assert.That(run.Wave, Is.EqualTo(wave), $"seed {seed}, phase {run.Phase}");
                if (carryFrost && wave == 30)
                {
                    Assert.That(run.ShopPotionAt(2), Is.EqualTo(SiegePotion.Frost));
                    Assert.That(run.BuyPotion(2), Is.True);
                }
                if (run.IsMarket) run.Choose(run.Offer[0]);
                run.Reveal(-1);
                int reserve = wave % 5 == 4 ? 70 : 0;
                int clan = 3;
                if (!focus)
                {
                    var allies = run.Units.Where(u => u.Ally).ToArray();
                    if (allies.Sum(u => u.MaxHp - u.Hp) > 40 && run.Mana >= run.HealCost + reserve)
                        run.Heal();
                    clan = allies.GroupBy(u => u.Clan).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
                }
                if (run.Mana >= run.UpgradeCost(clan) + reserve) run.Upgrade(clan);
                if (wave == target) break;
                run.Fight();
                run.Tick(120f);
                Assert.That(run.Phase, Is.Not.EqualTo("lost"), $"seed {seed}, wave {wave}");
                if (run.EliteReward) run.Choose(run.Offer[focus ? 0 : 1]);
            }
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            return run;
        }

        private void Refresh()
        {
            Invoke("Animate");
            Invoke("UpdateBossSign");
        }

        private void Step(SiegeRun run)
        {
            const float dt = 1f / 60f;
            Set("_clock", Read<float>("_clock") + dt);
            run.Tick(dt);
            if (run.Phase == "battle") Invoke("Stats");
            else Invoke("Redraw");
            Refresh();
            Invoke("AdvanceEffects");
        }

        private IEnumerator CheckBoss(int seed, int wave, string kind, string skill)
        {
            var run = Prepare(seed, wave);
            var boss = run.Units.Single(u => u.Key == "king");
            var impacts = new List<SiegeCue>();
            run.Cue += cue =>
            {
                if (cue.Kind == "lance" || cue.Kind == "sun") impacts.Add(cue);
            };
            Bind(run);
            yield return null;
            yield return Press("전투 시작");
            Assert.That(run.Phase, Is.EqualTo("battle"));
            Refresh();
            Assert.That(run.BossTelegraph, Is.EqualTo(kind));
            float initialRadius = run.BossRadius;
            int count = kind == "lance" ? 1 : 3;
            for (int hit = 0; hit < count; hit++)
            {
                Assert.That(run.BossHit, Is.EqualTo(hit));
                Assert.That(run.BossTelegraph, Is.EqualTo(kind));
                if (hit == 2) Assert.That(run.BossRadius, Is.GreaterThan(initialRadius));
                else Assert.That(run.BossRadius, Is.EqualTo(initialRadius));
                float start = CheckWarning(run, skill);
                int ticks = 0;
                while (run.BossProgress < .45f && impacts.Count == hit && ticks++ < 240)
                {
                    Step(run);
                    if (ticks % 4 == 0) yield return null;
                }
                Assert.That(impacts, Has.Count.EqualTo(hit));
                Assert.That(run.BossProgress, Is.InRange(.45f, .99f));
                float width = CheckWarning(run, skill);
                Assert.That(width, Is.GreaterThan(start), "BossFill did not advance");
                if (hit == 0)
                {
                    yield return Capture(kind == "lance" ? "Lance30" : "Sun50");
                    yield return PauseAndResume(run, skill, width);
                }
                if (hit == 1) yield return Capture("Sun50-Second");
                if (hit == 2) yield return Capture("Sun50-Finish");
                for (int i = 0; i < 240 && impacts.Count == hit; i++) Step(run);
                Assert.That(impacts, Has.Count.EqualTo(hit + 1), skill);
                Assert.That(impacts[hit].ActorId, Is.EqualTo(boss.Id));
                Assert.That(impacts[hit].Kind, Is.EqualTo(kind));
                Assert.That(impacts[hit].Amount, Is.EqualTo(hit + 1));
                if (hit + 1 < count) Assert.That(run.BossProgress, Is.LessThan(.2f));
            }
            CheckCleared(run);
            for (int i = 0; boss.Hp > 0 && run.Phase == "battle" && i < 7200; i++)
            {
                Step(run);
                if (i % 8 == 7) yield return null;
            }
            Assert.That(boss.Hp, Is.LessThanOrEqualTo(0));
            CheckCleared(run);
            int atDeath = impacts.Count;
            run.Tick(120f);
            Assert.That(run.EliteReward, Is.EqualTo(wave < 50));
            Assert.That(run.Phase, Is.EqualTo(wave == 50 ? "won" : "offer"));
            Invoke("Redraw");
            Refresh();
            CheckCleared(run);
            Assert.That(impacts, Has.Count.EqualTo(atDeath), "Impact after boss death");
        }

        private IEnumerator PauseAndResume(SiegeRun run, string skill, float width)
        {
            float progress = run.BossProgress;
            float time = Read<float>("_clock");
            yield return Press("1배속");
            yield return Press("일시정지");
            Assert.That(Read<bool>("_paused"), Is.True);
            Assert.That(Read<int>("_speed"), Is.EqualTo(2));
            // Enable normal Update for two paused frames so the pause assertion tests the real clock gate.
            _screen.enabled = true;
            yield return null;
            yield return null;
            _screen.enabled = false;
            Assert.That(Read<float>("_clock"), Is.EqualTo(time));
            Assert.That(run.BossProgress, Is.EqualTo(progress));
            Assert.That(CheckWarning(run, skill), Is.EqualTo(width).Within(.1f));
            yield return Capture("QuickPause"+run.Wave);
            yield return Press("전투 재개");
            Assert.That(Read<bool>("_paused"), Is.False);
            Assert.That(Read<int>("_speed"), Is.EqualTo(2));
            yield return Press("2배속");
            Refresh();
            Assert.That(run.BossProgress, Is.EqualTo(progress));
            Step(run);
            Assert.That(run.BossProgress, Is.GreaterThan(progress));
            Assert.That(CheckWarning(run, skill), Is.GreaterThan(width));
        }

        private SiegeDanger Floor => _canvas.transform.Find("SafeArea/BossFloor").GetComponent<SiegeDanger>();
        private RectTransform Sign => _canvas.GetComponentsInChildren<RectTransform>().SingleOrDefault(t => t.name == "BossSign");

        private float CheckWarning(SiegeRun run, string skill)
        {
            Canvas.ForceUpdateCanvases();
            var floor = Floor;
            Assert.That(floor, Is.Not.Null);
            Assert.That(floor.isActiveAndEnabled, Is.True);
            Assert.That(floor.raycastTarget, Is.False);
            Assert.That(floor.GetComponent<CanvasRenderer>(), Is.Not.Null);
            Assert.That(floor.transform.GetSiblingIndex(), Is.LessThan(_canvas.transform.Find("SafeArea/Field").GetSiblingIndex()));
            Assert.That(run.BossHit, Is.InRange(0, 2));
            Assert.That(run.BossRadius, Is.Positive);
            Assert.That(run.BossProgress, Is.InRange(0f, 1f));
            Assert.That((float)typeof(SiegeDanger).GetField("_radius", Private).GetValue(floor), Is.EqualTo(run.BossRadius));
            Assert.That((float)typeof(SiegeDanger).GetField("_progress", Private).GetValue(floor), Is.EqualTo(run.BossProgress));
            Assert.That((float)typeof(SiegeDanger).GetField("_x", Private).GetValue(floor), Is.EqualTo(run.BossTargetX));
            Assert.That((float)typeof(SiegeDanger).GetField("_y", Private).GetValue(floor), Is.EqualTo(run.BossTargetY));
            Assert.That((int)typeof(SiegeDanger).GetField("_hit", Private).GetValue(floor), Is.EqualTo(run.BossHit));
            Assert.That((bool)typeof(SiegeDanger).GetField("_lance", Private).GetValue(floor),
                Is.EqualTo(run.BossTelegraph == "lance"));
            var sign = Sign;
            Assert.That(sign, Is.Not.Null);
            var title = sign.GetComponentsInChildren<TMP_Text>().Single(t => t.text.Contains(skill));
            Assert.That(sign.Find("EnemyTag").GetComponentInChildren<TMP_Text>().text, Is.EqualTo("적군"));
            var state = sign.Find("CastState").GetComponent<TMP_Text>();
            state.ForceMeshUpdate();
            Assert.That(state.isTextOverflowing || state.isTextTruncated, Is.False, state.text);
            string expected = run.FrostSecondsLeft > 0 ? "시전 정지" : run.BossTelegraph == "lance" ? "직선 관통" :
                run.BossHit == 2 ? "범위 확대" : $"{run.BossHit + 1}타";
            Assert.That(state.text, Is.EqualTo(expected));
            title.ForceMeshUpdate();
            Assert.That(title.isActiveAndEnabled, Is.True);
            Assert.That(title.isTextOverflowing || title.isTextTruncated, Is.False, skill);
            var fill = sign.Find("BossFill").GetComponent<Image>();
            Assert.That(fill.isActiveAndEnabled && fill.color.a > 0, Is.True);
            Assert.That(fill.raycastTarget, Is.False);
            Assert.That(fill.rectTransform.localScale.x, Is.EqualTo(run.BossProgress).Within(.001f));
            if (run.BossTelegraph == "sun")
            {
                var beats = Read<Image[]>("_beats");
                Assert.That(beats.Count(p => p.isActiveAndEnabled && p.color == fill.color), Is.EqualTo(1));
                Assert.That(beats[run.BossHit].color, Is.EqualTo(fill.color));
                for (int i = 0; i < beats.Length; i++)
                    if (i != run.BossHit)
                        Assert.That(beats[i].rectTransform.rect.width, Is.LessThan(beats[run.BossHit].rectTransform.rect.width));
            }
            return fill.rectTransform.rect.width * fill.rectTransform.localScale.x;
        }

        private void CheckCleared(SiegeRun run)
        {
            Assert.That(run.BossTelegraph, Is.Null.Or.Empty);
            Assert.That(run.BossProgress, Is.Zero);
            Assert.That(run.BossRadius, Is.Zero);
            Assert.That(run.BossHit, Is.Zero);
            Assert.That(Floor.gameObject.activeInHierarchy, Is.False);
            Assert.That(Sign, Is.Null);
        }

        private IEnumerator Capture(string stage)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            int w = Touch ? 844 : 1920, h = Touch ? 390 : 1080;
            var camera = new GameObject("Boss capture").AddComponent<Camera>();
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
                int inset = Touch ? 32 : 0;
                Invoke("FitViewport", new Rect(inset, 0, w - inset * 2, h), new Vector2(w, h));
                Refresh();
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                frame = new Texture2D(w, h, TextureFormat.RGB24, false);
                frame.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                frame.Apply();
                var folder = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "../Logs/DawnQA"));
                Directory.CreateDirectory(folder);
                var file = Path.Combine(folder, (Touch ? "Touch-" : "PC-") + stage + ".png");
                File.WriteAllBytes(file, frame.EncodeToPNG());
                var colors = Enumerable.Range(0, 576).Select(i => (Color32)frame.GetPixel(
                    (2 * (i % 32) + 1) * w / 64, (2 * (i / 32) + 1) * h / 36));
                Assert.That(colors.Distinct().Count(), Is.GreaterThan(8), file);
                // Verify the rendered hazard itself, not only its parameters or the bar.
                var imageWith=frame.GetPixels32();
                var hazard=Floor;
                Debug.Log($"[Hazard] {stage} at {hazard.rectTransform.position}, rect={hazard.rectTransform.rect}, scale={hazard.rectTransform.lossyScale}, alpha={hazard.canvasRenderer.GetAlpha()}, depth={hazard.depth}, clipped={hazard.canvasRenderer.cull}, material={hazard.material.name}, texture={hazard.mainTexture?.name}");
                hazard.enabled=false;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0,0,w,h),0,0);
                var imageWithout=frame.GetPixels32();
                hazard.enabled=true;
                Canvas.ForceUpdateCanvases();
                int changed=0;
                for (int y=h/6;y<h*3/4;y++)
                    for (int x=0;x<w;x++)
                    {
                        var a=imageWith[y*w+x];
                        var b=imageWithout[y*w+x];
                        if (Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b)>45) changed++;
                    }
                Debug.Log($"[Hazard] {stage} visible pixels {changed}");
                Assert.That(changed,Is.GreaterThan(w*h/1200),"Missing boss ground warning: "+stage);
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
