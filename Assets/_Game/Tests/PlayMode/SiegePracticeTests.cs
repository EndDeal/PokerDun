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
    public sealed class SiegePracticeTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static bool Touch => UnityEngine.Application.isMobilePlatform ||
            System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private GameObject _host;
        private SiegeScreen _screen;
        private Canvas _canvas;

        private T Read<T>(string field) => (T)typeof(SiegeScreen).GetField(field, Private).GetValue(_screen);
        private void Set(string field, object value) => typeof(SiegeScreen).GetField(field, Private).SetValue(_screen, value);
        private void Invoke(string name, params object[] args) => typeof(SiegeScreen).GetMethod(name, Private).Invoke(_screen, args);
        private Button Find(string name) => _canvas.GetComponentsInChildren<Button>().SingleOrDefault(b => b.name == name);

        [UnitySetUp]
        public IEnumerator Create()
        {
            if (!UnityEngine.Application.isBatchMode)
                Assert.Ignore("Use batch mode so practice tests do not touch the player's codex.");
            _host = new GameObject("Practice test");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen = _host.AddComponent<SiegeScreen>();
            _canvas = _host.GetComponentInChildren<Canvas>();
            Set("_desktop", !Touch);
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

        private IEnumerator Press(string name, bool enabled = true, float y = .5f)
        {
            var button = CheckButton(name, enabled);
            float first = (float)typeof(SiegeButton).GetField("EarliestPress", Private).GetValue(button);
            Assert.That(first - Time.unscaledTime, Is.LessThan(3), name);
            while (Time.unscaledTime < first || Time.unscaledTime < Read<float>("_protectUntil")) yield return null;
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform.Find("CardAction") ?? (RectTransform)button.transform;
            var pointer = new PointerEventData(EventSystem.current)
            {
                pointerId = Touch ? 0 : -1,
                button = PointerEventData.InputButton.Left,
                eligibleForClick = true,
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(Rect.NormalizedToPoint(rect.rect, new Vector2(.5f, y))))
            };
            pointer.pressPosition = pointer.position;
            var hits = new List<RaycastResult>();
            _canvas.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null || hits.Count > 0)
            {
                Assert.That(hits, Is.Not.Empty, $"{name} pos={pointer.position} screen={Screen.width}x{Screen.height} rect={rect.rect} wave={Read<SiegeRun>("_run")?.Wave}");
                pointer.pointerPressRaycast = pointer.pointerCurrentRaycast = hits[0];
                Assert.That(hits[0].gameObject.GetComponentInParent<Button>(), Is.EqualTo(button),
                    name + " covered by " + hits[0].gameObject.name);
            }
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            yield return null;
            var exit=Read<CanvasGroup>("_lessonExit");
            if (exit)
            {
                Assert.That(exit.blocksRaycasts,Is.False);
                Assert.That(Read<CanvasGroup>("_lessonHands").alpha,Is.Zero);
                Assert.That(Read<TMP_Text>("_practiceText").text,Does.Contain(name=="EventChoice0" ? "숫돌" : "획득"));
                yield return Until(()=>!Read<CanvasGroup>("_lessonExit"),3,"Keep the chosen reward visible");
                yield return null;
            }
        }

        private static IEnumerator Until(System.Func<bool> ready, float seconds, string stage)
        {
            float limit = Time.realtimeSinceStartup + seconds;
            while (!ready() && Time.realtimeSinceStartup < limit) yield return null;
            Assert.That(ready(), Is.True, stage);
        }

        private IEnumerator TakePracticeStone(SiegeRun run, bool capture = false)
        {
            Assert.That(run.IsPractice && run.Adventures && run.HasPendingEvent, Is.True);
            Assert.That(run.EventChoices, Is.EqualTo(1));
            Assert.That(Find("Card0"), Is.Null);
            CheckMerchantHint();
            CheckPracticeStep(2);
            AssertGuide("EventChoice0");
            var labels=_canvas.GetComponentsInChildren<TMP_Text>();
            Assert.That(labels.Single(t=>t.name=="EventTitle").text,Is.EqualTo(run.EventTitle));
            Assert.That(labels.Single(t=>t.name=="GiftName").text,Is.EqualTo("숫돌"));
            Assert.That(labels.Single(t=>t.name=="EventAction").text,Is.EqualTo("숫돌 받기"));
            Assert.That(_canvas.GetComponentsInChildren<RectTransform>().Any(t=>t.name=="EventVisitor"),Is.True);
            Assert.That(Find("EventChoice1"),Is.Null);
            var emblem = _canvas.GetComponentsInChildren<SiegeSpecialIcon>().Single();
            Assert.That(emblem.raycastTarget, Is.False);
            var renderer = emblem.GetComponent<CanvasRenderer>();
            Assert.That(renderer, Is.Not.Null, "The stone needs a visible emblem, not just its card background.");
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                Assert.That(renderer.GetMesh()?.vertexCount ?? 0, Is.GreaterThan(4), "Missing stone emblem");
            if (capture) yield return Capture("Event");
            yield return Press("EventChoice0");
            Assert.That(run.HasPendingEvent, Is.False);
            Assert.That(run.PotionAt(0), Is.EqualTo(SiegePotion.Guard));
            Assert.That(run.PotionAt(1), Is.EqualTo(SiegePotion.Stone));
            Assert.That(run.Cards, Is.All.Null);
            CheckPracticeStep(3);
        }

        private IEnumerator CompletePracticeHand(SiegeRun run, bool capture = false)
        {
            yield return Until(() => Find("SpecialSlot1"), 7, "Practice special card available");
            // The final flip replaces the card tray in Update. Its freshly created
            // graphics enter the raycaster only after that frame has been rendered.
            yield return null;
            Assert.That(run.AwaitingSummon, Is.True);
            Assert.That(run.Cards, Is.EqualTo(new[] { "9s", "Js", "Qs", "Ks", "As" }));
            Assert.That(run.Survivors, Is.Zero);
            foreach (string button in new[] { "SpecialSlot1", "SpecialTarget0", "SpecialChoice1", "소환 확정" })
            {
                Assert.That(run.AwaitingSummon, Is.True);
                Assert.That(run.Survivors, Is.Zero, "Summon only when confirmed");
                CheckPracticeStep(4);
                CheckMerchantHint();
                AssertGuide(button);
                if (button=="소환 확정")
                {
                    Assert.That(run.PotionAt(1), Is.EqualTo(SiegePotion.None));
                    Assert.That(run.Cards[0], Is.EqualTo("Ts"));
                }
                else Assert.That(run.PotionAt(1), Is.EqualTo(SiegePotion.Stone));
                if (capture) yield return Capture(button=="소환 확정" ? "ConfirmSummon" : button);
                yield return Press(button);
            }
            Assert.That(run.AwaitingSummon, Is.False);
            Assert.That(run.Survivors, Is.EqualTo(1));
            Assert.That(run.Summons, Is.EqualTo(new[] { "s9" }));
        }

        [UnityTest]
        public IEnumerator ReservationButtonsSurviveRedrawAndLeaveManualUseAvailableInBattle()
        {
            var run = SiegeRun.Create(678, Read<string>("_json"), null, 3);
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            var slots = (SiegePotion[])typeof(SiegeRun).GetField("_potions", Private).GetValue(run);
            slots[2] = SiegePotion.Frost;
            Set("_run", run);
            Set("_coach", false);
            Invoke("Redraw");
            yield return null;

            void CheckState(int index, bool reserved)
            {
                Assert.That(run.IsPotionReserved(index), Is.EqualTo(reserved));
                var labels = CheckButton("PotionSlot" + index).GetComponentsInChildren<TMP_Text>();
                Assert.That(labels.Select(t => t.text), Does.Contain(reserved ? "예약" : "수동"));
            }

            CheckState(0, false);
            CheckButton("PotionSlot1", false);
            yield return Press("PotionSlot2");
            CheckState(2, true);
            yield return Press("PotionSlot2");
            CheckState(2, false);
            yield return Press("PotionSlot0");
            CheckState(0, true);
            Invoke("Redraw");
            yield return null;
            CheckState(0, true);
            CheckState(2, false);
            Assert.That(run.Potions, Is.EqualTo(2));
            yield return Capture("Reserved");
            yield return Press("전투 시작");
            Assert.That(run.OpeningPotionAt(0), Is.EqualTo(SiegePotion.Guard));
            Assert.That(run.PotionSecondsLeft, Is.Positive);
            Assert.That(run.FrostSecondsLeft, Is.Zero);
            CheckButton("PotionSlot0", false);
            Assert.That(Read<TMP_Text[]>("_timerText")[0].text, Does.Match(@"^\d+[.,]\d$"));
            yield return Press("PotionSlot2");
            Assert.That(run.Potions, Is.Zero);
            Assert.That(run.OpeningPotionAt(2), Is.EqualTo(SiegePotion.None));
            Assert.That(run.FrostSecondsLeft, Is.Positive);
            CheckButton("PotionSlot2", false);
        }

        [UnityTest]
        public IEnumerator PracticePickupRejectsTheNextClickAndSurvivesBack()
        {
            yield return Press("연습 전투");
            var run=Read<SiegeRun>("_run");
            int first=run.Offer[1];
            var alternate=CheckButton("Relic0");
            CheckButton("Relic1").onClick.Invoke();
            Assert.That(Read<CanvasGroup>("_lessonExit"), Is.Not.Null);
            alternate.onClick.Invoke();
            Assert.That(run.Relics,Is.EqualTo(new[]{first}));
            Assert.That(run.HasPendingEvent,Is.True);
            Invoke("HandleBack");
            Assert.That(Read<bool>("_settings"),Is.True);
            Assert.That(Read<CanvasGroup>("_lessonExit"),Is.Null);
            Invoke("CloseSettings");
            yield return null;
            var receive=CheckButton("EventChoice0");
            Assert.That(receive.targetGraphic,Is.TypeOf<SiegeInlay>());
            receive.onClick.Invoke();
            receive.onClick.Invoke();
            Assert.That(run.Potions,Is.EqualTo(2));
            Assert.That(run.PotionAt(1),Is.EqualTo(SiegePotion.Stone));
            Assert.That(Find("Card0"),Is.Null);
            yield return Until(()=>Find("Card0"),3,"Leave the reward screen");
            var card=CheckButton("Card0");
            var early=new PointerEventData(EventSystem.current)
            {
                pointerId=Touch ? 0 : -1, button=PointerEventData.InputButton.Left, eligibleForClick=true
            };
            ExecuteEvents.Execute(card.gameObject,early,ExecuteEvents.pointerDownHandler);
            yield return Until(()=>Read<CanvasGroup>("_lessonHands").alpha>=.99f,3,"First prompt");
            ExecuteEvents.Execute(card.gameObject,early,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(card.gameObject,early,ExecuteEvents.pointerClickHandler);
            Assert.That(run.Cards,Is.All.Null,"A press before the deal must not open a card on release");
            card.onClick.Invoke();
            Assert.That(run.Cards[0],Is.EqualTo("9s"));
            Assert.That(Read<RectTransform>("_lessonFront").localScale.x,Is.Zero);
            Assert.That(Read<CanvasGroup>("_lessonHands").alpha,Is.Zero);
            yield return Until(()=>Read<CanvasGroup>("_lessonHands").alpha>=.99f,3,"Second prompt");
            Assert.That(Read<RectTransform>("_lessonFront")==null,Is.True);
            Assert.That(run.Cards.Skip(1),Is.All.Null);
            AssertGuide("Card1");
        }

        [UnityTest]
        public IEnumerator ReservingPracticeGuardSkipsTheManualDrinkPause()
        {
            yield return Press("연습 전투");
            var run = Read<SiegeRun>("_run");
            yield return Press("Relic0");
            yield return TakePracticeStone(run);
            for (int i = 0; i < 5; i++) yield return Press("Card" + i);
            yield return CompletePracticeHand(run);
            yield return Until(() => run.Phase == "prepare" &&
                _canvas.transform.Find("SafeArea/Arrival/SummonRank"), 8, "Practice preparation");
            // The reveal attaches the controls before its result animation enables input.
            yield return Until(() => Read<CanvasGroup>("_summaryFade").blocksRaycasts, 5, "Royal result ready");
            yield return Press("♠ 악마", true, .21f);
            yield return Press("배치 생략");
            AssertGuide("PotionSlot0");
            yield return Capture("ReservePrompt");
            yield return Press("PotionSlot0");
            Assert.That(run.IsPotionReserved(0), Is.True);
            Assert.That(Read<bool>("_practiceDrank"), Is.False);
            var reserved=Read<RectTransform>("_coachLine").Find("FirstHint").GetComponent<TMP_Text>();
            Assert.That(reserved.text, Does.Contain("예약 완료").And.Contain("전투 시작"));
            AssertGuide("전투 시작");
            yield return Press("PotionSlot0");
            AssertGuide("PotionSlot0");
            yield return Press("PotionSlot0");
            AssertGuide("전투 시작");
            yield return Press("전투 시작");
            Assert.That(run.OpeningPotionAt(0), Is.EqualTo(SiegePotion.Guard));
            Assert.That(Read<bool>("_practiceDrank"), Is.True);
            Assert.That(run.Potions, Is.Zero);
            yield return Until(() => Read<float>("_clock") > 1.15f, 5, "No second guard prompt");
        }

        [UnityTest]
        public IEnumerator DifficultyCardsGateNewRunsAndBackDoesNotConsumeASelection()
        {
            Set("_practiceDone", true);
            var book = Read<SiegeCodex>("_codex");
            string[] levels = new[] { "쉬움", "보통", "어려움" }
                .Concat(Enumerable.Range(1, 10).Select(i => "지옥 " + i)).ToArray();
            for (int highest = 0; highest <= 3; highest++)
            {
                yield return Press("게임 시작");
                Assert.That(Read<SiegeRun>("_run"), Is.Null);
                Assert.That(Find("Relic0"), Is.Null);
                Assert.That(Find("게임 시작"), Is.Null);
                if (highest == 3) yield return Press("이전 난이도");
                int[] starts = { 0, 3, 6, 9, 10 };
                for (int page = 0; page < starts.Length; page++)
                {
                    if (page > 0) yield return Press("다음 난이도");
                    CheckButton("이전 난이도", page > 0);
                    CheckButton("다음 난이도", page < starts.Length - 1);
                    for (int i = 0; i < levels.Length; i++)
                    {
                        if (i >= starts[page] && i < starts[page] + 3) CheckButton(levels[i], i <= highest);
                        else Assert.That(Find(levels[i]), Is.Null, levels[i]);
                    }
                }
                for (int page = starts.Length - 1; page > (highest + 1) / 3; page--)
                    yield return Press("이전 난이도");
                yield return Press(levels[highest + 1], false);
                Assert.That(Read<SiegeRun>("_run"), Is.Null);
                Assert.That(Read<int>("_difficulty"), Is.Zero);
                if (highest == 3) break;
                yield return Press("뒤로");
                CheckButton("게임 시작");
                Assert.That(Read<SiegeRun>("_run"), Is.Null);
                Assert.That(book.CompleteDifficulty(highest), Is.True);
            }

            yield return Capture("DifficultyFirstHell");
            yield return Press("지옥 1");
            var run = Read<SiegeRun>("_run");
            Assert.That(run.IsPractice, Is.False);
            Assert.That(run.Difficulty, Is.EqualTo(3));
            Assert.That(run.Phase, Is.EqualTo("offer"));
            CheckButton("Relic0");
            Assert.That(Find("뒤로"), Is.Null);
        }

        private void CheckPracticeStep(int step)
        {
            var hint = Read<RectTransform>("_coachLine").Find("PracticeStep").GetComponent<TMP_Text>();
            Assert.That(hint.text, Is.EqualTo(step + " / 11"));
        }

        private void CheckPracticeShop(int step)
        {
            CheckPracticeStep(step);
            Assert.That(_canvas.GetComponentsInChildren<TMP_Text>().Any(t => t.name is "MarketHint" or "MerchantSpeech"), Is.False);
            CheckMerchantHint();
            if (step == 9) CheckPurchaseChoices("Relic0", "Relic1", "Relic2");
            else if (step == 10) CheckPurchaseChoices("물약 구매", "물약 구매 2", "물약 구매 3");
            else AssertGuide("물약 판매 1");
            CheckButton("실전으로", false);
        }

        private void CheckPurchasedRelic()
        {
            for (int i = 0; i < 3; i++)
            {
                var card = CheckButton("Relic" + i, false);
                var back = card.transform.Find("RelicBack");
                var labels = card.GetComponentsInChildren<TMP_Text>().Select(t => t.text);
                if (i == 1)
                {
                    Assert.That(back == null || !back.gameObject.activeInHierarchy, Is.True);
                    Assert.That(labels, Does.Contain("구매 완료"));
                }
                else
                {
                    Assert.That(back, Is.Not.Null);
                    Assert.That(back.gameObject.activeInHierarchy, Is.True);
                    Assert.That(back.GetComponent<Image>().sprite.texture.name, Is.EqualTo("Back"));
                    Assert.That(card.GetComponentsInChildren<Image>().Any(image => image.raycastTarget), Is.False);
                    Assert.That(labels, Is.EquivalentTo(new[] { "판매 종료" }));
                }
            }
        }

        [UnityTest]
        public IEnumerator FirstStartRequiresPracticeEvenAfterHintsAreDisabledOrPracticeIsInterrupted()
        {
            yield return Press("설정");
            yield return Press("첫 안내 켬");
            yield return Press("닫기");
            Assert.That(Read<bool>("_learned"), Is.True);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                yield return Press("게임 시작");
                Assert.That(Read<SiegeRun>("_run").IsPractice, Is.True);
                Assert.That(Find("쉬움"), Is.Null);
                CheckOpeningChoices();
                yield return Press("Relic" + (attempt + 1));
                yield return TakePracticeStone(Read<SiegeRun>("_run"));
                AssertGuide("Card0");
                Invoke("FinishPractice");
                Assert.That(Read<bool>("_practiceDone"), Is.False);
                Invoke("ReturnToTitle");
            }
        }

        private IEnumerator TryPracticePlacement(SiegeRun run)
        {
            var safe = (RectTransform)_canvas.transform.Find("SafeArea");
            var actor = run.Units.Single(u => u.Ally);
            float initialX=actor.X, initialY=actor.Y;
            var warning=safe.Find("PracticeWarning");
            Assert.That(warning.gameObject.activeInHierarchy,Is.True);
            Assert.That(warning.GetComponentsInChildren<Graphic>(true).Any(g=>g.raycastTarget),Is.False);
            var lane=warning.Find("PracticeLane").GetComponent<SiegeEliteLane>();
            var prompt=Read<RectTransform>("_coachLine");
            var intro=prompt.Find("FirstHint").GetComponent<TMP_Text>();
            var preview=warning.Find("PracticeDrop").GetComponentInChildren<TMP_Text>(true);
            Assert.That(run.ElitePattern,Is.Zero);
            Assert.That(intro.text, Does.Contain("붉은 띠").And.Contain("검기").And.Contain("끌어"));
            AssertGuide("UnitInfo");
            yield return Capture("PlacementBefore");
            Vector2 Point(float x, float y, float lift = 0)
            {
                var p = (Vector2)typeof(SiegeScreen).GetMethod("PreparationPoint", Private)
                    .Invoke(_screen, new object[] { x, y });
                return RectTransformUtility.WorldToScreenPoint(null, safe.TransformPoint(new Vector3(p.x - 800, 450 - p.y + lift)));
            }
            Canvas.ForceUpdateCanvases();
            var midpoint=(Point(44,initialY)+Point(240,initialY))*.5f;
            Assert.That(Vector2.Distance(RectTransformUtility.WorldToScreenPoint(null,lane.transform.position),
                midpoint),Is.LessThan(.25f),"The practice strip must cross the initial feet.");
            var pointer = new PointerEventData(EventSystem.current)
            {
                pointerId = Touch ? 4 : -1,
                button = PointerEventData.InputButton.Left,
                position = Point(actor.X, actor.Y, 20)
            };
            pointer.pressPosition = pointer.position;
            var hits = new List<RaycastResult>();
            _canvas.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
            Assert.That(hits, Is.Not.Empty);
            var hit = hits[0].gameObject;
            Assert.That(hit.name, Is.EqualTo("UnitInfo"));
            ExecuteEvents.Execute(hit, pointer, ExecuteEvents.beginDragHandler);
            pointer.position=Point(110,initialY);
            ExecuteEvents.Execute(hit,pointer,ExecuteEvents.dragHandler);
            Assert.That(preview.text,Does.Contain("검기"));
            pointer.position=Point(110,96);
            ExecuteEvents.Execute(hit,pointer,ExecuteEvents.dragHandler);
            Assert.That(preview.text,Does.Contain("안전"));
            Invoke("CloseFormation");
            Assert.That(preview.gameObject.activeInHierarchy,Is.False);
            Assert.That(actor.X,Is.EqualTo(initialX));
            Assert.That(actor.Y,Is.EqualTo(initialY));
            Assert.That(run.HasPlacements,Is.False);
            pointer.position=pointer.pressPosition;
            ExecuteEvents.Execute(hit,pointer,ExecuteEvents.beginDragHandler);
            pointer.position = Point(110, 96);
            ExecuteEvents.Execute(hit, pointer, ExecuteEvents.dragHandler);
            yield return null;
            Assert.That(Read<RectTransform>("_coachLine").gameObject.activeSelf, Is.False);
            ExecuteEvents.Execute(hit, pointer, ExecuteEvents.endDragHandler);
            Assert.That(run.IsPlaced(actor.Id), Is.True);
            Assert.That(actor.X, Is.EqualTo(110).Within(.01f));
            Assert.That(actor.Y, Is.EqualTo(96).Within(.01f));
            yield return null;
            Assert.That(intro.text,Does.Contain("안전"));
            Assert.That(intro.text,Does.Contain("예약").And.Not.Contain("전투 시작"));
            AssertGuide("PotionSlot0");
            Assert.That(warning.gameObject.activeInHierarchy,Is.True);
            Assert.That(Vector2.Distance(RectTransformUtility.WorldToScreenPoint(null,lane.transform.position),
                midpoint),Is.LessThan(.25f),"Moving the ally must leave the strip in place.");
            CheckMerchantHint();
            yield return Capture("PlacementAfter");
            yield return Capture("Placement");
            yield return Press("예약 생략");
            AssertGuide("전투 시작");
            yield return Capture("StartPrompt");
            yield return Press("자동 배치");
            Assert.That(run.HasPlacements, Is.False);
            Assert.That(actor.Y,Is.EqualTo(initialY));
            Assert.That(intro.text,Does.Contain("붉은 띠"));
            AssertGuide("UnitInfo");
            CheckButton("전투 시작");
        }

        private void AlignFinger()
        {
            foreach (var finger in _canvas.GetComponentsInChildren<SiegePracticeGlove>())
                typeof(SiegePracticeGlove).GetMethod("Align", Private).Invoke(finger, null);
        }

        private void CheckOpeningChoices()
        {
            for (int i = 0; i < 3; i++)
            {
                var select = CheckButton("Relic" + i).GetComponentsInChildren<TMP_Text>().Single(t => t.text == "선택");
                AssertGuide("Relic" + i, select.rectTransform);
            }
        }

        private void CheckPurchaseChoices(params string[] buttons)
        {
            foreach (var button in buttons)
            {
                var area = (RectTransform)CheckButton(button).transform.Find("CardAction");
                Assert.That(area, Is.Not.Null, button);
                AssertGuide(button, area);
            }
        }

        private void AssertGuide(string target, RectTransform choice = null)
        {
            var fingers = _canvas.GetComponentsInChildren<SiegePracticeGlove>();
            Assert.That(fingers.Length, Is.EqualTo(choice ? 3 : 1), target);
            var targetField = typeof(SiegePracticeGlove).GetField("_target", Private);
            var finger = choice ? fingers.Single(f => (RectTransform)targetField.GetValue(f) == choice) : fingers[0];
            var aim = (RectTransform)targetField.GetValue(finger);
            var line = Read<RectTransform>("_coachLine");
            Assert.That(finger.isActiveAndEnabled, Is.True, target);
            Assert.That(finger.raycastTarget, Is.False);
            Assert.That(aim.gameObject.activeInHierarchy, Is.True, target);
            var corners = new Vector3[4];
            Rect Bounds(RectTransform area)
            {
                area.GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }

            Vector2 CheckLayout()
            {
                Canvas.ForceUpdateCanvases();
                AlignFinger();
                var pos = RectTransformUtility.WorldToScreenPoint(null, finger.transform.position);
                Assert.That(RectTransformUtility.RectangleContainsScreenPoint(aim, pos), Is.True,
                    $"Glove misses {target} at {pos}");
                if (target.StartsWith("Relic") || target.StartsWith("물약 구매"))
                {
                    var area = (RectTransform)CheckButton(target).transform.Find("CardAction");
                    Assert.That(area, Is.Not.Null, target);
                    Assert.That(RectTransformUtility.RectangleContainsScreenPoint(area, pos), Is.True,
                        $"Glove points outside {target} confirmation button at {pos}");
                }
                if (!Touch && (target=="전투 시작" || target=="♠ 악마"))
                {
                    var price=(RectTransform)Find("전체 회복").transform.Find("ServicePrice");
                    var band=Bounds(price);
                    // Bounds() assumes unrotated panels. The glove pivots at its fingertip.
                    finger.rectTransform.GetWorldCorners(corners);
                    var glove=Rect.MinMaxRect(corners.Min(p=>p.x),corners.Min(p=>p.y),
                        corners.Max(p=>p.x),corners.Max(p=>p.y));
                    Assert.That(glove.Overlaps(band),Is.False,target+" glove covers heal price");
                    Assert.That(glove.xMax,Is.LessThanOrEqualTo(Bounds(Read<RectTransform>("_root")).xMax));
                }
                if (target == "판매 확정")
                {
                    Assert.That(line.gameObject.activeInHierarchy, Is.False);
                    Assert.That(finger.transform.IsChildOf(Read<RectTransform>("_saleConfirm")), Is.True);
                    return pos;
                }
                Rect dialog = Bounds(line);
                Assert.That(dialog.Overlaps(Bounds(aim)), Is.False, "Dialogue covers " + target);
                foreach (var rect in _canvas.GetComponentsInChildren<RectTransform>())
                {
                    if (rect.name is "전투 시작" or "자동 배치" or "족보" or "일시정지" or "실전으로" or
                        "SynergyTag0" or "SynergyTag1" or "PlayedCard" or "♠ 악마" or "물약 판매 1")
                        Assert.That(dialog.Overlaps(Bounds(rect)), Is.False, "Dialogue covers " + rect.name);
                }
                return pos;
            }

            try
            {
                if (Touch) Invoke("FitViewport", new Rect(72, 18, 710, 348), new Vector2(844, 390));
                else Invoke("FitViewport", new Rect(0, 0, 1280, 720), new Vector2(1280, 720));
                CheckLayout();
            }
            finally { Invoke("Fit"); }
            var point = CheckLayout();
            var hits = new List<RaycastResult>();
            _canvas.GetComponent<GraphicRaycaster>().Raycast(
                new PointerEventData(EventSystem.current) { position = point }, hits);
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null && hits.Count == 0) return;
            Assert.That(hits, Is.Not.Empty, target);
            var hit = hits[0].gameObject;
            if (target == "UnitInfo") Assert.That(hit.transform, Is.EqualTo(aim));
            else Assert.That(hit.GetComponentInParent<Button>(), Is.EqualTo(CheckButton(target)), hit.name);
        }

        private void CheckMerchantHint(bool placement = false)
        {
            var line = Read<RectTransform>("_coachLine");
            Assert.That(line.gameObject.activeInHierarchy, Is.True);
            Assert.That(line.Find("PracticeMerchant").GetComponent<Image>().sprite, Is.Not.Null);
            Assert.That(line.rect.height, Is.GreaterThanOrEqualTo(124));
            Assert.That(line.Find("PracticeMerchant").GetComponent<RectTransform>().rect.width, Is.GreaterThanOrEqualTo(100));
            Assert.That(line.GetComponentsInChildren<Graphic>().Any(g => g.raycastTarget && !g.GetComponent<SiegeButton>()), Is.False);
            var text = line.Find("FirstHint").GetComponent<TMP_Text>();
            if (placement)
                Assert.That(text.text, Does.Contain("배치"));
            foreach (var label in line.GetComponentsInChildren<TMP_Text>())
            {
                label.ForceMeshUpdate();
                Assert.That(label.isTextOverflowing, Is.False, label.text);
            }
            Assert.That(text.fontSize, Is.GreaterThanOrEqualTo(30));
        }

        [UnityTest]
        public IEnumerator FirstLaunchGuidesRoyalSummonGuardRewardAndTradeBeforeANewRun()
        {
            var book = Read<SiegeCodex>("_codex");
            book.DiscoverUnit("h1");
            book.DiscoverRelic(6);
            book.AddTraits(3, 7);
            var entries = book.CopyUnitKeys();
            var relics = book.CopyRelicIds();
            var traits = Enumerable.Range(0, 4).Select(book.TraitTotal).ToArray();
            Assert.That(Read<bool>("_practiceDone"), Is.False);
            yield return Press("게임 시작");
            Assert.That(Find("쉬움"), Is.Null);
            CheckMerchantHint();
            CheckPracticeStep(1);
            CheckOpeningChoices();
            yield return Capture("MerchantGuide");
            var run = Read<SiegeRun>("_run");
            Assert.That(run.IsPractice, Is.True);
            int first = run.Offer[0];
            yield return Press("Relic0");
            Assert.That(run.Relics, Is.EqualTo(new[] { first }));
            yield return TakePracticeStone(run, true);
            CheckMerchantHint();
            SiegeScreenTests.AssertDealSlots(_canvas, true);
            yield return Until(() => !Read<bool>("_dealing"), 3, "Opening cards dealt");
            yield return Capture("GuidedDraw");
            for (int i = 0; i < 5; i++)
            {
                AssertGuide("Card" + i);
                Assert.That(Find("한 번에 공개"), Is.Null);
                Assert.That(run.Cards.Count(card => card != null), Is.EqualTo(i));
                for (int j = i; j < 5; j++) CheckButton("Card" + j, i == j);
                if (i == 0) yield return Press("Card4", false);
                yield return Press("Card" + i);
            }
            yield return Until(() => Read<int>("_turnSlot") == 4, 1, "Last card heartbeat");
            Assert.That(Read<RectTransform>("_coachLine").gameObject.activeSelf, Is.False);
            Assert.That(Find("Card4").GetComponentsInChildren<RectTransform>().Any(t => t.name == "Heartbeat"), Is.True);
            Assert.That(run.Cards[4], Is.Null);
            float deadline = Time.unscaledTime + 6;
            while ((!run.AwaitingSummon || Read<RectTransform>("_turnCard")) && Time.unscaledTime<deadline)
                yield return null;
            double visible=Time.unscaledTimeAsDouble;
            Assert.That(_canvas.GetComponentsInChildren<Image>().Count(i=>i.name=="Face" &&
                i.rectTransform.rect.width>=148),Is.EqualTo(5));
            Assert.That(Find("전투 시작"),Is.Null);
            Assert.That(Find("넘기기"),Is.Null);
            Assert.That(_canvas.transform.Find("SafeArea/Arrival/SummonRank"),Is.Null);
            Assert.That(_canvas.GetComponentsInChildren<Image>().Any(i => i.name == "PracticeMerchant"), Is.False);
            yield return Capture("FullHand");
            yield return Until(() => Find("SpecialSlot1"), 5, "Full hand before special card lesson");
            Assert.That(Time.unscaledTimeAsDouble-visible,Is.GreaterThanOrEqualTo(1d));
            yield return CompletePracticeHand(run, true);
            yield return Until(() => run.Phase == "prepare" &&
                _canvas.transform.Find("SafeArea/Arrival/SummonRank"), 5, "Royal result");
            Assert.That(run.Cards, Is.EqualTo(new[] { "Ts", "Js", "Qs", "Ks", "As" }));
            Assert.That(run.Summons, Is.EqualTo(new[] { "s9" }));
            if (Touch)
            {
                CheckButton("넘기기");
                Assert.That(Find("전투 시작"), Is.Null);
            }
            else CheckButton("전투 시작", false);
            foreach (string name in new[] { "♥ 야수", "♣ 언데드", "♦ 골렘", "전체 회복" }) CheckButton(name, false);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Capture("Royal");
            if (Touch)
            {
                yield return Press("넘기기");
                Assert.That(Find("넘기기"), Is.Null);
                CheckButton("전투 시작", false);
            }
            yield return Press("전투 시작", false);
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            yield return Until(() => Read<RectTransform>("_coachLine").gameObject.activeInHierarchy, 8, "Upgrade prompt");
            CheckMerchantHint();
            CheckPracticeStep(5);
            Assert.That(Read<TMP_Text>("_practiceText").text, Does.Contain("마력").And.Contain("강화"));
            AssertGuide("♠ 악마");
            yield return Capture("UpgradePrompt");
            yield return Press("♠ 악마", true, .21f);
            Assert.That(run.Levels, Is.EqualTo(new[] { 0, 0, 0, 1 }));
            yield return Until(() => Read<RectTransform>("_coachLine").gameObject.activeSelf, 5, "Placement prompt");
            CheckPracticeStep(6);
            CheckMerchantHint(true);
            yield return TryPracticePlacement(run);
            CheckButton("♠ 악마", false);
            yield return Press("전투 시작");
            Assert.That(_canvas.transform.Find("SafeArea/PracticeWarning").gameObject.activeInHierarchy,Is.False);
            yield return Until(() => Read<float>("_clock") >= 1.149f, 5, "Guard prompt");
            Assert.That(run.EliteStrikeState,Is.Zero);
            CheckButton("PotionSlot0");
            Assert.That(run.PotionAt(0), Is.EqualTo(SiegePotion.Guard));
            var hp = run.Units.Select(u => u.Hp).ToArray();
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(Read<float>("_clock"), Is.EqualTo(1.15f).Within(.001f));
            Assert.That(run.Units.Select(u => u.Hp), Is.EqualTo(hp));
            Assert.That(run.Phase, Is.EqualTo("battle"));
            CheckPracticeStep(7);
            AssertGuide("PotionSlot0");
            yield return Capture("Guard");
            CheckMerchantHint();
            yield return Press("PotionSlot0");
            Assert.That(run.Potions, Is.Zero);
            Assert.That(Read<SiegePracticeGlove>("_practiceFinger").gameObject.activeInHierarchy, Is.False);
            yield return Until(() => Read<float>("_clock") > 1.15f, 3, "Combat resumed");
            yield return Until(() => run.EliteReward, 30, "King reward");
            Assert.That(run.Offer.Count, Is.EqualTo(3));
            Assert.That(run.Offer.Select(run.RelicPrice), Is.All.EqualTo(0));
            int reward = run.Offer[0];
            yield return null;
            CheckPracticeStep(8);
            CheckOpeningChoices();
            yield return Capture("Reward");
            CheckMerchantHint();
            yield return Press("Relic0");
            Assert.That(run.IsMarket, Is.True);
            Assert.That(run.Relics, Is.EqualTo(new[] { first, reward }));
            Assert.That(_canvas.GetComponentsInChildren<TMP_Text>().Select(t => t.text), Does.Contain("보부상 거래 연습"));
            CheckPracticeShop(9);
            for (int i = 0; i < 3; i++) CheckButton("Relic" + i);
            var stock = new[] { "물약 구매", "물약 구매 2", "물약 구매 3" };
            foreach (string name in stock) CheckButton(name, false);
            int before = run.Mana, chosen = run.Offer[1], relicCost = run.RelicPrice(chosen);
            yield return Capture("MerchantRelics");
            yield return Press(stock[1], false);
            Assert.That(run.BoughtPotion, Is.False);
            Assert.That(run.Mana, Is.EqualTo(before));
            yield return Press("Relic1");
            Assert.That(run.BoughtRelic, Is.True);
            Assert.That(run.Relics, Is.EqualTo(new[] { first, reward, chosen }));
            Assert.That(run.Mana, Is.EqualTo(before - relicCost));
            Assert.That(run.BoughtPotion, Is.False);
            CheckPracticeShop(10);
            float afterPurchase = Read<float>("_fxTime");
            yield return Until(() => Read<float>("_fxTime") >= afterPurchase + .4f, 5, "Practice relic flip");
            CheckPurchasedRelic();
            yield return Capture("MerchantPurchased");
            Assert.That(run.Relics, Is.EqualTo(new[] { first, reward, chosen }));
            Assert.That(run.Mana, Is.EqualTo(before - relicCost));
            foreach (string name in stock) CheckButton(name);
            int mana = run.Mana, price = run.PotionPriceAt(1);
            var item = run.ShopPotionAt(1);
            yield return Press(stock[1]);
            Assert.That(run.PotionAt(0), Is.EqualTo(item));
            Assert.That(run.Mana, Is.EqualTo(mana - price));
            foreach (string name in stock) CheckButton(name, false);
            CheckPurchasedRelic();
            CheckPracticeShop(11);
            yield return Capture("Merchant");
            yield return Press("물약 판매 1");
            Assert.That(run.Potions, Is.EqualTo(1));
            Assert.That(Read<RectTransform>("_coachLine").gameObject.activeInHierarchy, Is.False);
            AssertGuide("판매 확정");
            yield return Capture("SaleConfirm");
            yield return Press("취소");
            CheckPracticeShop(11);
            yield return Capture("SaleCancelled");
            yield return Press("물약 판매 1");
            AssertGuide("판매 확정");
            yield return Press("판매 확정");
            Assert.That(run.Potions, Is.Zero);
            Assert.That(run.Mana, Is.EqualTo(mana - price + 12));
            CheckPurchasedRelic();
            Assert.That(Read<TMP_Text>("_practiceText").text, Is.EqualTo("이제 실전으로 가 보자!"));
            AssertGuide("실전으로");
            yield return Capture("MerchantComplete");
            yield return Press("실전으로");
            Assert.That(Read<bool>("_practiceDone"), Is.True);
            Assert.That(_canvas.GetComponentsInChildren<SiegePracticeGlove>(), Is.Empty);
            Assert.That(Read<SiegeRun>("_run"), Is.Null);
            CheckButton("쉬움");
            CheckButton("보통", false);
            yield return Capture("AfterTutorial");
            yield return Press("뒤로");
            yield return Press("게임 시작");
            Assert.That(Read<SiegeRun>("_run"), Is.Null);
            yield return Press("쉬움");
            var fresh = Read<SiegeRun>("_run");
            Assert.That(fresh.IsPractice, Is.False);
            Assert.That(fresh.Difficulty, Is.Zero);
            Assert.That(Find("쉬움"), Is.Null);
            Assert.That(fresh.Wave, Is.EqualTo(1));
            Assert.That(fresh.Mana, Is.EqualTo(80));
            Assert.That(fresh.Potions, Is.EqualTo(1));
            Assert.That(fresh.PotionAt(0), Is.EqualTo(SiegePotion.Guard));
            Assert.That(fresh.Relics, Is.Empty);
            Assert.That(fresh.Levels, Is.All.EqualTo(0));
            var kept = Read<SiegeCodex>("_codex");
            Assert.That(kept.CopyUnitKeys(), Is.EqualTo(entries));
            Assert.That(kept.CopyRelicIds(), Is.EqualTo(relics));
            Assert.That(Enumerable.Range(0, 4).Select(kept.TraitTotal), Is.EqualTo(traits));
            yield return Press("Relic0");
            CheckButton("한 번에 공개");
            for (int i = 0; i < 5; i++) CheckButton("Card" + i);

            // Reuse the result screen's return action without playing through another 50 waves.
            Invoke("ReturnToTitle");
            yield return Press("연습 전투");
            var replay = Read<SiegeRun>("_run");
            Assert.That(replay.IsPractice, Is.True);
            Assert.That(replay.Offer, Is.EqualTo(run.Opening));
            yield return Press("Relic0");
            yield return TakePracticeStone(replay);
            CheckButton("Card0");
            CheckButton("Card1", false);
            Assert.That(Find("한 번에 공개"), Is.Null);
        }

        private IEnumerator Capture(string stage)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            var coach=Read<RectTransform>("_coachLine");
            if (coach && coach.gameObject.activeInHierarchy && Read<CanvasGroup>("_lessonHands"))
                yield return Until(()=>Read<CanvasGroup>("_lessonHands").alpha>=.99f,3,stage+" pointers");
            int w = Touch ? 844 : 1920, h = Touch ? 390 : 1080;
            var camera = new GameObject("Practice capture").AddComponent<Camera>();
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
                AlignFinger();
                var shade=_canvas.GetComponentsInChildren<SiegePracticeSpotlight>();
                bool highlighted=stage is "SpecialSlot1" or "UpgradePrompt" or "Merchant" or "SaleCancelled";
                Assert.That(shade.Length,Is.EqualTo(highlighted ? 1 : 0),stage);
                if (highlighted)
                {
                    var spot=shade.Single();
                    Assert.That(spot.raycastTarget,Is.False);
                    Assert.That(spot.color.a,Is.InRange(.35f,.6f));
                    spot.SendMessage("Align");
                    Canvas.ForceUpdateCanvases();
                }
                camera.Render();
                RenderTexture.active = target;
                frame = new Texture2D(w, h, TextureFormat.RGB24, false);
                frame.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                frame.Apply();
                var path = Path.Combine(UnityEngine.Application.dataPath, "../Logs",
                    (Touch ? "TouchPractice-" : "Practice-") + stage + ".png");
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
                AlignFinger();
            }
            yield return null;
        }
    }
}
