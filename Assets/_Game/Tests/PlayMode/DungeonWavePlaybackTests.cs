using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Growth;
using PokerDungeon.Presentation.Dungeon;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class DungeonWavePlaybackTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        [UnityTest]
        public IEnumerator WaveRevealsThenAttacksTogetherAndWaitsBeforeMoving()
        {
            if (!UnityEngine.Application.isBatchMode)
                Assert.Ignore("Run with -batchmode to isolate the dungeon from the player's save.");

            yield return SceneManager.LoadSceneAsync("Assets/_Game/Scenes/Dungeon.unity");
            yield return Until(() => GameObject.Find("Draw Room") != null);
            for (var i = 0; i < 2; i++)
            {
                Click("Draw Room");
                Click("Place Room");
            }
            Click("Start Battle");
            var board = GameObject.Find("Dungeon HUD").transform;
            var heroes = Enumerable.Range(1, 3).Select(id => (RectTransform)board.Find($"Room Closeup/Hero {id}")).ToArray();
            Assert.That(heroes.All(hero => hero != null), Is.True);
            var bars = heroes.Select(hero => (RectTransform)hero.Find("Hero health track/Hero health")).ToArray();
            var labels = board.GetComponentsInChildren<TMP_Text>();

            yield return Until(() => labels.Any(label => label.text == "방 1 · 카드 공개"));
            Assert.That(bars.All(bar => bar.anchorMax.x == 1), Is.True);
            var atFirstRoom = heroes.Select(hero => hero.anchoredPosition).ToArray();
            Assert.That(atFirstRoom[1].x, Is.EqualTo(-120f).Within(0.1f));

            yield return Until(() => bars[0].anchorMax.x < 1);
            Assert.That(bars.All(bar => bar.anchorMax.x == bars[0].anchorMax.x), Is.True);
            Assert.That(heroes.Select(hero => hero.anchoredPosition), Is.EqualTo(atFirstRoom));
            Assert.That(labels.Count(label => label.text == "광역 타격"), Is.EqualTo(1));
            Assert.That(labels.Any(label => label.text == "방 1 · 광역 타격"), Is.True);
            var health = Mathf.RoundToInt(bars.Sum(bar => bar.anchorMax.x) * 24);
            Assert.That(labels.Any(label => label.text.Contains($"체력 {health} / 72")), Is.True);

            yield return new WaitForSecondsRealtime(0.12f);
            Assert.That(heroes.Select(hero => hero.anchoredPosition), Is.EqualTo(atFirstRoom));
            Capture(board.GetComponentInParent<Canvas>(), "Dungeon-v04-impact.png");
            yield return Until(() => labels.Any(label => label.text == "방 2 · 카드 공개"));
            Assert.That(heroes[1].anchoredPosition.x, Is.EqualTo(-120f).Within(0.1f));
            Assert.That(board.Find("Progress Map").GetComponent<TMP_Text>().text, Does.Contain("● 방2"));
            Assert.That(bars.All(bar => bar.anchorMax.x < 1), Is.True);

            yield return Until(() => heroes.All(hero => !hero.gameObject.activeSelf));
            Assert.That(labels.Any(label => label.text.Contains("· 구역 피해")), Is.False);
        }

        [UnityTest]
        public IEnumerator NewRunDrawsSellsAndPlacesFromTheSameScreen()
        {
            if (!UnityEngine.Application.isBatchMode)
                Assert.Ignore("Run with -batchmode to isolate the dungeon from the player's save.");

            yield return SceneManager.LoadSceneAsync("Assets/_Game/Scenes/Dungeon.unity");
            yield return Until(() => GameObject.Find("Draw Room") != null);
            var board = GameObject.Find("Dungeon HUD").transform;
            Assert.That(Enumerable.Range(1, 5).All(slot => GameObject.Find($"Room {slot}").transform.Find("Room panel/빈 슬롯") != null), Is.True);
            Assert.That(GameObject.Find("Build Panel"), Is.Not.Null);
            Assert.That(GameObject.Find("Actions Panel"), Is.Not.Null);
            Assert.That(GameObject.Find("Room Closeup"), Is.Not.Null);
            Assert.That(GameObject.Find("Upgrade Hand HighCard"), Is.Not.Null);
            Assert.That(GameObject.Find("Start Battle").GetComponent<Button>().interactable, Is.False);
            Assert.That(GameObject.Find("Merchant"), Is.Null);
            Assert.That(board.GetComponentsInChildren<TMP_Text>().Any(label => label.text == "골드 36"), Is.True);
            Assert.That(TextOf("Draw Room"), Does.Contain("10 G"));

            Click("Draw Room");
            Assert.That(GameObject.Find("Inventory Room 1"), Is.Not.Null);
            Click("Sell Room");
            Click("Sell Room");
            Assert.That(GameObject.Find("Inventory Room 1"), Is.Null);
            board = GameObject.Find("Dungeon HUD").transform;
            Assert.That(board.GetComponentsInChildren<TMP_Text>().Any(label => label.text == "골드 31"), Is.True);
            Assert.That(TextOf("Draw Room"), Does.Contain("12 G"));
            Click("Draw Room");
            Assert.That(TextOf("Draw Room"), Does.Contain("14 G"));
            var card = GameObject.Find("Inventory Room 2");
            Assert.That(card, Is.Not.Null);
            var drop = new PointerEventData(EventSystem.current)
            {
                pointerCurrentRaycast = new RaycastResult { gameObject = GameObject.Find("Room 1") }
            };
            ExecuteEvents.Execute(card, drop, ExecuteEvents.endDragHandler);
            board = GameObject.Find("Dungeon HUD").transform;
            var face = GameObject.Find("Room 1").transform.Find("Room panel");
            Assert.That(face.Find("Top Rank"), Is.Not.Null);
            Assert.That(face.Find("Bottom Rank"), Is.Not.Null);
            Assert.That(GameObject.Find("Start Battle").GetComponent<Button>().interactable, Is.True);
            Click("Draw Room");
            Assert.That(GameObject.Find("Inventory Room 3"), Is.Not.Null);
            Assert.That(TextOf("Draw Room"), Does.Contain("16 G"));
            board = GameObject.Find("Dungeon HUD").transform;
            Capture(board.GetComponentInParent<Canvas>(), "Dungeon-v04-preparation.png");
            Click("Settings");
            Assert.That(GameObject.Find("Battle Speed"), Is.Not.Null);
            Click("Help");
            Assert.That(GameObject.Find("Help Screen"), Is.Not.Null);
            Click("Close Guide");
            yield return null;
            Click("Codex");
            Assert.That(GameObject.Find("Codex Screen"), Is.Not.Null);
            Click("Close Guide");
        }

        [UnityTest]
        public IEnumerator EscapePausesCombatAndRestartRequiresConfirmation()
        {
            if (!UnityEngine.Application.isBatchMode)
                Assert.Ignore("Run with -batchmode to isolate the dungeon from the player's save.");

            yield return SceneManager.LoadSceneAsync("Assets/_Game/Scenes/Dungeon.unity");
            yield return Until(() => GameObject.Find("Draw Room") != null);
            var view = UnityEngine.Object.FindFirstObjectByType<DungeonCombatView>();
            var original = GetRun(view);
            Click("Draw Room");
            Click("Place Room");
            Click("Start Battle");
            var inputSettings = InputSystem.settings;
            var editorInputBehavior = inputSettings.editorInputBehaviorInPlayMode;
            var backgroundBehavior = inputSettings.backgroundBehavior;
            inputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            inputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                PressEscape(keyboard);
                Assert.That(GameObject.Find("Settings Panel"), Is.Not.Null);
                yield return null;
                var step = original.ActiveCombat.Step;
                var hero = (RectTransform)GameObject.Find("Hero 1").transform;
                var position = hero.anchoredPosition;
                yield return new WaitForSecondsRealtime(0.85f);
                Assert.That(original.ActiveCombat.Step, Is.EqualTo(step));
                Assert.That(hero.anchoredPosition, Is.EqualTo(position));

                ClickFromRaycast(AssertRaycastReaches("Restart Run"));
                Assert.That(GameObject.Find("Restart Confirmation"), Is.Not.Null);
                Assert.That(GetRun(view), Is.SameAs(original));
                Click("Cancel Restart");
                Assert.That(GameObject.Find("Restart Confirmation"), Is.Null);
                Assert.That(GetRun(view), Is.SameAs(original));
                PressEscape(keyboard);
                Assert.That(GameObject.Find("Settings Overlay"), Is.Null);
                yield return Until(() => original.ActiveCombat == null || original.ActiveCombat.Step > step);

                Click("Settings");
                Click("Restart Run");
                Click("Confirm Restart");
                var fresh = GetRun(view);
                Assert.That(fresh, Is.Not.SameAs(original));
                Assert.That(fresh.ActiveWaves, Is.Empty);
                Assert.That(fresh.Rooms, Is.Empty);
                Assert.That(fresh.Round, Is.EqualTo(1));
                Assert.That(fresh.Gold, Is.EqualTo(36));
                Assert.That(GameObject.Find("Settings Overlay"), Is.Null);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                inputSettings.backgroundBehavior = backgroundBehavior;
                inputSettings.editorInputBehaviorInPlayMode = editorInputBehavior;
            }
        }

        private static void PressEscape(Keyboard keyboard)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            InputSystem.Update();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
        }

        [UnityTest]
        public IEnumerator MixedWavePaysForTheFallenBeforeTheEliteReachesTheNextRoom()
        {
            if (!UnityEngine.Application.isBatchMode)
                Assert.Ignore("Run with -batchmode to isolate the dungeon from the player's save.");

            yield return SceneManager.LoadSceneAsync("Assets/_Game/Scenes/Dungeon.unity");
            yield return Until(() => GameObject.Find("Draw Room") != null);
            var view = UnityEngine.Object.FindFirstObjectByType<DungeonCombatView>();
            var run = GetRun(view);
            var state = run.Capture();
            state.Round = 3;
            state.LastRoomId = 2;
            state.Slots = new[] { 1, 2, 0, 0, 0, 0 };
            state.Rooms = new[]
            {
                new RoomSnapshot { Id = 1, Name = "가시의 방", FixedCard = "2D", BaseAttack = 44, EffectAmount = "0" },
                new RoomSnapshot { Id = 2, Name = "돌계단", FixedCard = "3D", BaseAttack = 12, EffectAmount = "0" }
            };
            RestoreScene(view, run, state);
            Click("Next Zone");
            Assert.That(GameObject.Find("Room 6"), Is.Not.Null);
            Click("Previous Zone");
            Click("Upgrade Hand HighCard");
            var before = run.Gold;
            Click("Start Battle");

            var board = GameObject.Find("Dungeon HUD").transform;
            var arena = board.Find("Room Closeup");
            var regular = arena.Find("Hero 1").gameObject;
            var second = arena.Find("Hero 2").gameObject;
            var elite = arena.Find("Hero 3").gameObject;
            var eliteBar = (RectTransform)elite.transform.Find("Hero health track/Hero health");
            yield return Until(() => !regular.activeSelf && !second.activeSelf && elite.activeSelf);
            Assert.That(eliteBar.anchorMax.x, Is.EqualTo(1f / 3).Within(0.01f));
            Assert.That(run.Gold, Is.EqualTo(before + 40));
            Assert.That(board.GetComponentsInChildren<TMP_Text>().Any(label => label.text == $"골드 {run.Gold:N0}"), Is.True);
            Assert.That(board.Find("Progress Map").GetComponent<TMP_Text>().text, Does.Contain("● 방1"));

            yield return Until(() => board.Find("Progress Map").GetComponent<TMP_Text>().text.Contains("● 방2"));
            Assert.That(!regular.activeSelf && !second.activeSelf && elite.activeSelf, Is.True);
            Assert.That(GameObject.Find("Hand Panel").GetComponent<CanvasGroup>().alpha, Is.LessThan(1));
            Assert.That(GameObject.Find("Draw Room").GetComponent<Button>().interactable, Is.False);
            Capture(board.GetComponentInParent<Canvas>(), "Dungeon-three-panels-elite.png");
            yield return Until(() => run.Round == 4);
            Assert.That(run.CoreHealth, Is.EqualTo(20));
            Assert.That(run.Gold, Is.EqualTo(before + 40));
        }

        [UnityTest]
        public IEnumerator StartsASecondWaveWhileTheFirstRunsAndOnlyLocksOccupiedZones()
        {
            if (!UnityEngine.Application.isBatchMode)
                Assert.Ignore("Run with -batchmode to isolate the dungeon from the player's save.");

            yield return SceneManager.LoadSceneAsync("Assets/_Game/Scenes/Dungeon.unity");
            yield return Until(() => GameObject.Find("Draw Room") != null);
            var view = UnityEngine.Object.FindFirstObjectByType<DungeonCombatView>();
            var run = GetRun(view);
            var state = run.Capture();
            state.Gold = 100;
            state.LastRoomId = 4;
            state.Slots = new[] { 1, 2, 0, 0, 0, 3, 4 };
            state.Rooms = new[]
            {
                new RoomSnapshot { Id = 1, Name = "가시의 방", FixedCard = "2D", BaseAttack = 1, EffectAmount = "0" },
                new RoomSnapshot { Id = 2, Name = "가시의 방", FixedCard = "3D", BaseAttack = 1, EffectAmount = "0" },
                new RoomSnapshot { Id = 3, Name = "가시의 방", FixedCard = "4D", BaseAttack = 1, EffectAmount = "0" },
                new RoomSnapshot { Id = 4, Name = "가시의 방", FixedCard = "5D", BaseAttack = 1, EffectAmount = "0" }
            };
            RestoreScene(view, run, state);
            Assert.That(GameObject.Find("Auto Round").GetComponent<Button>().interactable, Is.False);
            Click("Start Battle");
            yield return Until(() => run.IsZoneOccupied(0));
            Click("Room 1");
            Assert.That(GameObject.Find("Promote Room").GetComponent<Button>().interactable, Is.False);
            Click("Next Zone");
            Click("Room 6");
            Click("Promote Room");
            Assert.That(run.GetRoomAt(5).Rarity, Is.EqualTo(RoomRarity.Uncommon));
            Click("Start Battle");
            Assert.That(run.ActiveWaves.Select(wave => wave.Round), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(TextOf("Start Battle"), Does.Contain("진행 중 2"));
            yield return Until(() => run.IsZoneOccupied(0) && run.IsZoneOccupied(1));
            Assert.That(GameObject.Find("Promote Room").GetComponent<Button>().interactable, Is.False);
            Capture(GameObject.Find("Dungeon HUD").GetComponentInParent<Canvas>(), "Dungeon-v04-parallel-waves.png");
        }

        [UnityTest]
        public IEnumerator BossRewardAndMerchantPauseTheNextWaveUntilTheOverlayIsClosed()
        {
            if (!UnityEngine.Application.isBatchMode)
                Assert.Ignore("Run with -batchmode to isolate the dungeon from the player's save.");

            yield return SceneManager.LoadSceneAsync("Assets/_Game/Scenes/Dungeon.unity");
            yield return Until(() => GameObject.Find("Draw Room") != null);
            var view = UnityEngine.Object.FindAnyObjectByType<DungeonCombatView>();
            var run = GetRun(view);
            var state = run.Capture();
            state.Round = 5;
            state.LastRoomId = 1;
            state.Slots[0] = 1;
            state.Rooms = new[]
            {
                new RoomSnapshot
                {
                    Id = 1, Name = "가시의 방", BaseAttack = 350, EffectAmount = "0", PoolId = "test-preview",
                    Pool = new[] { "2D", "3C", "4H", "5S" }
                        .Select(card => new PoolCardSnapshot { Id = card, Weight = 1 }).ToArray()
                }
            };
            RestoreScene(view, run, state);
            var cardFace = GameObject.Find("Room 1").transform.Find("Room panel");
            Assert.That(cardFace.Find("Top Rank").GetComponent<TMP_Text>().text, Is.EqualTo("2♦ 3♣"));
            Assert.That(cardFace.Find("Bottom Rank").GetComponent<TMP_Text>().text, Is.EqualTo("4♥ 5♠"));

            Click("Start Battle");
            Click("Start Battle");
            yield return Until(() => GameObject.Find("Select Relic 1") != null && run.ActiveWaves.Count == 1);
            var nextWave = run.ActiveWaves.Single();
            Assert.That(nextWave.Round, Is.EqualTo(6));
            var entryStep = nextWave.Combat.Step;
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.That(nextWave.Combat.Step, Is.EqualTo(entryStep));

            Click("Select Relic 1");
            yield return null;
            var stock = run.MerchantRoom.Room;
            var preview = TextOf("Merchant Card Preview");
            Assert.That(preview, Does.StartWith(stock.FixedCardId != null ? "카드 " : "확률 "));
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.That(nextWave.Combat.Step, Is.EqualTo(entryStep));
            var hero = (RectTransform)GameObject.Find("Hero 1").transform;
            var entrance = hero.anchoredPosition;
            ClickFromRaycast(AssertRaycastReaches("Collapse Merchant"));
            yield return Until(() => hero.anchoredPosition != entrance);
            Assert.That(GameObject.Find("Expand Merchant"), Is.Not.Null);

            Click("Codex");
            Click("Owned Relics");
            var inventoryStep = nextWave.Combat.Step;
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.That(GameObject.Find("Leave Relics"), Is.Not.Null);
            Assert.That(nextWave.Combat.Step, Is.EqualTo(inventoryStep));
            Click("Leave Relics");
            yield return Until(() => nextWave.Combat.Step > inventoryStep);
        }

        [UnityTest]
        public IEnumerator Round25ShowsTheSoloGrandChampionAndKeepsPreparationAccessibleAroundTheMerchant()
        {
            if (!UnityEngine.Application.isBatchMode)
                Assert.Ignore("Run with -batchmode to isolate the dungeon from the player's save.");

            yield return SceneManager.LoadSceneAsync("Assets/_Game/Scenes/Dungeon.unity");
            yield return Until(() => GameObject.Find("Draw Room") != null);
            var view = UnityEngine.Object.FindFirstObjectByType<DungeonCombatView>();
            var run = GetRun(view);
            var state = run.Capture();
            state.Round = 25;
            state.LastRoomId = 1;
            state.Slots[0] = 1;
            state.Rooms = new[]
            {
                new RoomSnapshot { Id = 1, Name = "가시의 방", FixedCard = "2C", BaseAttack = 900, EffectAmount = "0" }
            };
            RestoreScene(view, run, state);
            Click("Start Battle");

            var arena = GameObject.Find("Room Closeup").transform;
            Assert.That(arena.Find("Hero 1"), Is.Not.Null);
            Assert.That(arena.Find("Hero 2"), Is.Null);
            yield return Until(() => arena.GetComponentsInChildren<TMP_Text>().Any(label => label.text.StartsWith("용사   ·")));
            Capture(arena.GetComponentInParent<Canvas>(), "Dungeon-v04-round25.png");
            yield return Until(() => GameObject.Find("Select Relic 1") != null);
            Assert.That(run.Round, Is.EqualTo(26));
            Assert.That(run.Gold, Is.EqualTo(166));
            Assert.That(run.RelicChoices.Count, Is.EqualTo(3));
            Assert.That(run.RelicChoices.All(relic => relic.Rarity >= RoomRarity.Rare), Is.True);
            Assert.That(GameObject.Find("Merchant Center Frame"), Is.Null);
            Assert.That(GameObject.Find("Dungeon HUD").GetComponentsInChildren<TMP_Text>()
                .Any(label => label.text == "초월석 5"), Is.True);

            Click("Select Relic 1");
            // The merchant replaces the reward UI, so let the new graphics render before sending input.
            yield return null;
            Assert.That(run.OwnedRelics.Count, Is.EqualTo(1));
            Assert.That(run.CloverWeightBonus, Is.EqualTo(0.10m));
            var frame = (RectTransform)GameObject.Find("Merchant Center Frame").transform;
            var preview = (RectTransform)GameObject.Find("Room Closeup").transform;
            Assert.That(frame.position, Is.EqualTo(preview.position));
            Assert.That(frame.rect.size, Is.EqualTo(preview.rect.size));
            var canvas = frame.GetComponentInParent<Canvas>();
            var collapse = AssertRaycastReaches("Collapse Merchant");
            AssertRaycastReaches("Draw Room");
            AssertRaycastReaches("Room 2");
            Capture(canvas, "Dungeon-v04-merchant-expanded.png");

            var offer = run.MerchantRoom;
            ClickFromRaycast(collapse);
            yield return null;
            Assert.That(GameObject.Find("Merchant Center Frame"), Is.Null);
            Assert.That(GameObject.Find("Build Panel"), Is.Not.Null);
            var expand = AssertRaycastReaches("Expand Merchant");
            AssertRaycastReaches("Draw Room");
            Capture(canvas, "Dungeon-v04-merchant-collapsed.png");
            Click("Draw Room");
            Assert.That(run.DrawCount, Is.EqualTo(1));
            Assert.That(run.Gold, Is.EqualTo(156));
            ClickFromRaycast(expand);
            yield return null;
            Assert.That(run.MerchantRoom, Is.SameAs(offer));
            Assert.That(GameObject.Find("Merchant Board").GetComponentsInChildren<TMP_Text>()
                .Any(label => label.text.Contains("골드 156")), Is.True);
            ClickFromRaycast(AssertRaycastReaches("Buy Merchant Room"));
            Assert.That(run.MerchantRoom, Is.Null);
            Assert.That(run.HandCount, Is.EqualTo(2));
            Click("Leave Merchant");
            Assert.That(GameObject.Find("Merchant Center Frame"), Is.Null);
            Click("Merchant");
            Assert.That(GameObject.Find("Merchant Center Frame"), Is.Not.Null);
        }

        private static DungeonRun GetRun(DungeonCombatView view) =>
            (DungeonRun)typeof(DungeonCombatView).GetField("_run", PrivateInstance).GetValue(view);

        private static void RestoreScene(DungeonCombatView view, DungeonRun run, DungeonRunSnapshot state)
        {
            run.Restore(state);
            typeof(DungeonCombatView).GetMethod("OnManagementChanged", PrivateInstance).Invoke(view, null);
            var growth = typeof(DungeonCombatView).GetField("_growthHud", PrivateInstance).GetValue(view);
            growth.GetType().GetMethod("Open").Invoke(growth, new object[] { false });
        }

        private static string TextOf(string name) => GameObject.Find(name).GetComponentInChildren<TMP_Text>().text;

        private static PointerEventData AssertRaycastReaches(string name)
        {
            var targetObject = GameObject.Find(name);
            Assert.That(targetObject, Is.Not.Null, name);
            var target = targetObject.transform;
            var data = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, target.position),
                button = PointerEventData.InputButton.Left
            };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            Assert.That(hits.Count, Is.GreaterThan(0), name);
            var hit = hits[0].gameObject.transform;
            Assert.That(hit == target || hit.IsChildOf(target), Is.True, $"{name} hit {hit.name}");
            data.pointerCurrentRaycast = hits[0];
            return data;
        }

        private static void ClickFromRaycast(PointerEventData data)
        {
            var hit = data.pointerCurrentRaycast.gameObject;
            var clicked = ExecuteEvents.ExecuteHierarchy(hit, data, ExecuteEvents.pointerClickHandler);
            Assert.That(clicked, Is.Not.Null, hit.name);
        }

        private static void Click(string name)
        {
            var button = GameObject.Find(name)?.GetComponent<Button>();
            Assert.That(button, Is.Not.Null, name);
            Assert.That(button.interactable, Is.True, name);
            button.onClick.Invoke();
        }

        private static void Capture(Canvas canvas, string name)
        {
            var folder = Environment.GetEnvironmentVariable("POKERDUNGEON_UI_CAPTURE_DIR");
            if (string.IsNullOrEmpty(folder)) return;

            const int width = 1920;
            const int height = 1080;
            var camera = Camera.main;
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            var previousMode = canvas.renderMode;
            var previousCamera = canvas.worldCamera;
            var previousDistance = canvas.planeDistance;
            var target = RenderTexture.GetTemporary(width, height, 24);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1;
                camera.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                Assert.That(image.GetPixel(960, 170), Is.Not.EqualTo(image.GetPixel(15, 15)));
                File.WriteAllBytes(Path.Combine(folder, name), image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                canvas.renderMode = previousMode;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = previousDistance;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(image);
                Canvas.ForceUpdateCanvases();
            }
        }

        private static IEnumerator Until(Func<bool> condition)
        {
            var deadline = Time.realtimeSinceStartup + 12;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, "Dungeon playback did not reach the expected state.");
        }
    }
}
