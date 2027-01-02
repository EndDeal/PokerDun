using System.Collections;
using System.Collections.Generic;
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
    public sealed class SiegeDifficultyTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static bool Touch => UnityEngine.Application.isMobilePlatform ||
            System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private static string Level(int i) => i switch
        {
            0=>"쉬움", 1=>"보통", 2=>"어려움", _=>"지옥 "+(i-2)
        };
        private SiegeScreen _screen;
        private Canvas _canvas;
        private T Read<T>(string field) => (T)typeof(SiegeScreen).GetField(field,Private).GetValue(_screen);
        private void Invoke(string method,params object[] args) =>
            typeof(SiegeScreen).GetMethod(method,Private).Invoke(_screen,args);
        private Button Find(string name) => _canvas.GetComponentsInChildren<Button>().Single(b=>b.name==name);

        [UnitySetUp]
        public IEnumerator Create()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Keep test progress separate from player saves.");
            var host=new GameObject("Difficulty test");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            _screen=host.AddComponent<SiegeScreen>();
            _canvas=host.GetComponentInChildren<Canvas>();
            typeof(SiegeScreen).GetField("_practiceDone",Private).SetValue(_screen,true);
            typeof(SiegeScreen).GetField("_desktop",Private).SetValue(_screen,!Touch);
            Invoke("Fit");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator DestroyScreen()
        {
            if (_screen) Object.Destroy(_screen.gameObject);
            yield return null;
        }

        private IEnumerator Gesture(string name,float dx=0,float dy=0,bool bodyDown=false,bool bodyUp=false)
        {
            while (Time.unscaledTime<Read<float>("_protectUntil")) yield return null;
            var button=Find(name);
            Canvas.ForceUpdateCanvases();
            var card=(RectTransform)button.transform;
            var action=(RectTransform)card.Find("CardAction");
            var rect=bodyDown || !action ? card : action;
            var pointer=new PointerEventData(EventSystem.current)
            {
                pointerId=Touch ? 0 : -1, button=PointerEventData.InputButton.Left, eligibleForClick=true,
                position=RectTransformUtility.WorldToScreenPoint(null,rect.position)
            };
            pointer.pressPosition=pointer.position;
            var hits=new List<RaycastResult>();
            _canvas.GetComponent<GraphicRaycaster>().Raycast(pointer,hits);
            if (SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null || hits.Count!=0)
            {
                Assert.That(hits,Is.Not.Empty,name);
                Assert.That(hits[0].gameObject.GetComponentInParent<Button>(),Is.EqualTo(button),name);
                pointer.pointerCurrentRaycast=pointer.pointerPressRaycast=hits[0];
            }
            ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerDownHandler);
            bool drag=dx!=0 || dy!=0;
            if (bodyDown || bodyUp)
            {
                Assert.That(action,Is.Not.Null,name);
                pointer.position=RectTransformUtility.WorldToScreenPoint(null,bodyUp ? card.position : action.position);
            }
            if (drag)
            {
                pointer.pointerDrag=ExecuteEvents.GetEventHandler<IDragHandler>(button.gameObject);
                Assert.That(pointer.pointerDrag,Is.Not.Null);
                pointer.position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(new Vector3(dx,dy)));
                ExecuteEvents.Execute(pointer.pointerDrag,pointer,ExecuteEvents.beginDragHandler);
                Assert.That(pointer.eligibleForClick,Is.False);
                ExecuteEvents.Execute(pointer.pointerDrag,pointer,ExecuteEvents.dragHandler);
            }
            ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerUpHandler);
            // A late click delivered on the original card must not start a run, even at a page edge.
            ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerClickHandler);
            if (drag) ExecuteEvents.Execute(pointer.pointerDrag,pointer,ExecuteEvents.endDragHandler);
            yield return null;
        }

        [UnityTest]
        public IEnumerator DragAcrossOpenOrLockedCardsNeverStartsARun()
        {
            yield return Gesture("게임 시작");
            yield return Gesture("쉬움",bodyDown:true,bodyUp:true);
            Assert.That(Read<SiegeRun>("_run"),Is.Null);
            yield return Gesture("쉬움",bodyDown:true);
            Assert.That(Read<SiegeRun>("_run"),Is.Null);
            yield return Gesture("쉬움",bodyUp:true);
            Assert.That(Read<SiegeRun>("_run"),Is.Null);
            foreach (var move in new[] { new Vector2(150,0), new Vector2(-45,0), new Vector2(-95,170) })
            {
                yield return Gesture("쉬움",move.x,move.y);
                Assert.That(Read<SiegeRun>("_run"),Is.Null);
                Assert.That(Find("쉬움").IsInteractable(),Is.True);
            }
            yield return Gesture("쉬움",-155);
            foreach (int first in new[] {3,6,9,10})
            {
                Assert.That(Find(Level(first)).IsInteractable(),Is.False);
                yield return Gesture(Level(first),-155);
                Assert.That(Read<SiegeRun>("_run"),Is.Null);
            }
            Assert.That(Find("다음 난이도").IsInteractable(),Is.False);
            foreach (int first in new[] {10,9,6,3}) yield return Gesture(Level(first),155);
            Assert.That(Find("이전 난이도").IsInteractable(),Is.False);
            yield return Gesture("보통");
            Invoke("StartDifficulty",1);
            Assert.That(Read<SiegeRun>("_run"),Is.Null);
            yield return Gesture("쉬움");
            Assert.That(Read<SiegeRun>("_run").Difficulty,Is.Zero);
        }

        [UnityTest]
        public IEnumerator HighestUnlockedPageShowsArtAndGatesWithoutStatOrProgressLabels()
        {
            var book=Read<SiegeCodex>("_codex");
            for (int level=0;level<13;level++)
            {
                if (level>0) Assert.That(book.CompleteDifficulty(level-1),Is.True);
                yield return Gesture("게임 시작");
                CheckHeading();
                var row=Find(Level(level)).transform.parent;
                var cards=row.GetComponentsInChildren<Button>();
                Assert.That(cards.Length,Is.EqualTo(3));
                int first=Mathf.Min(10,level/3*3);
                for (int i=0;i<3;i++)
                {
                    int id=first+i;
                    var card=cards[i];
                    Assert.That(card.name,Is.EqualTo(Level(id)));
                    Assert.That(card.IsInteractable(),Is.EqualTo(id<=level));
                    var action=(RectTransform)card.transform.Find("CardAction");
                    Assert.That(action!=null,Is.EqualTo(id<=level),card.name);
                    if (action) Assert.That(action.rect.size,Is.EqualTo(new Vector2(316,88)));
                    var labels=card.GetComponentsInChildren<TMP_Text>();
                    foreach (var label in labels)
                    {
                        label.ForceMeshUpdate();
                        Assert.That(label.isTextOverflowing || label.isTextTruncated,Is.False,label.text);
                    }
                    var text=labels.Select(t=>t.text).ToArray();
                    Assert.That(text,Is.EquivalentTo(new[] { Level(id), id<=level ? "시작" : Level(id-1)+" 승리 시 해금" }));
                    var sky=(RectTransform)card.transform.Find("DifficultySky"+i);
                    Assert.That(sky,Is.Not.Null);
                    Assert.That(sky.GetComponent<Image>().sprite,Is.Not.Null);
                    Assert.That(sky.rect.height,Is.GreaterThan(card.GetComponent<RectTransform>().rect.height*.5f));
                }
                yield return Gesture(Level(level));
                var run=Read<SiegeRun>("_run");
                Assert.That(run.Difficulty,Is.EqualTo(level));
                Assert.That(run.IsPractice,Is.False);
                Assert.That(run.Phase,Is.EqualTo("offer"));
                Assert.That(run.Offer.Count,Is.EqualTo(3));
                Invoke("ReturnToTitle");
            }
        }

        private void CheckHeading()
        {
            var text=_canvas.GetComponentsInChildren<TMP_Text>().Select(t=>t.text).ToArray();
            Assert.That(text,Has.Member("난이도 선택"));
            foreach (string removed in new[] { "현재", "최고 해금", "새로 해금", "적 체력", "적 공격", "%" })
                Assert.That(text.Any(t=>t.Contains(removed)),Is.False,removed);
        }

        private void Finish(SiegeRun run,bool won)
        {
            run.Choose(run.Offer[0]);
            if (won) run.Reveal(-1);
            typeof(SiegeRun).GetProperty("Wave").SetValue(run,won ? 50 : 30);
            typeof(SiegeRun).GetProperty("Phase").SetValue(run,won ? "won" : "lost");
            Invoke("Redraw");
        }

        [UnityTest]
        public IEnumerator RetryKeepsThePriorPageAcrossAnUnlockAndExcludesOnlyItsOpening()
        {
            var book=Read<SiegeCodex>("_codex");
            for (int level=0;level<5;level++) Assert.That(book.CompleteDifficulty(level),Is.True);
            yield return Gesture("게임 시작");
            yield return Gesture("지옥 3");
            var run=Read<SiegeRun>("_run");
            Finish(run,true);
            yield return null;
            Assert.That(book.HighestDifficulty,Is.EqualTo(6));
            yield return Gesture("다시 도전");
            CheckHeading();
            Assert.That(Read<SiegeRun>("_run"),Is.Null);
            Assert.That(Read<int>("_difficultyPage"),Is.EqualTo(1));
            Assert.That(Find("지옥 3").IsInteractable(),Is.True);
            yield return Gesture("다음 난이도");
            Assert.That(Find("지옥 4").IsInteractable(),Is.True);
            Assert.That(Find("지옥 5").IsInteractable(),Is.False);
            Invoke("StartDifficulty",7);
            Assert.That(Read<SiegeRun>("_run"),Is.Null);
            yield return Gesture("이전 난이도");
            yield return Gesture("지옥 3");
            var retry=Read<SiegeRun>("_run");
            Assert.That(retry.Difficulty,Is.EqualTo(5));
            Assert.That(retry.Opening.Intersect(run.Opening),Is.Empty);
            Assert.That(retry.Relics,Is.Empty);
            Assert.That(Read<IReadOnlyList<int>>("_retryOpening"),Is.Null);
            Finish(retry,false);
            yield return null;
            yield return Gesture("다시 도전");
            yield return Gesture("다음 난이도");
            yield return Gesture("지옥 4");
            var changed=Read<SiegeRun>("_run");
            Assert.That(changed.Difficulty,Is.EqualTo(6));
            int seed=(int)typeof(SiegeRun).GetField("_seed",Private).GetValue(changed);
            var fresh=SiegeRun.CreateForProfile(seed,Read<string>("_json"),null,book,difficulty:6);
            Assert.That(changed.Opening,Is.EqualTo(fresh.Opening));
            var history=Read<SiegeHistory>("_history");
            Assert.That(history.Records.Count,Is.EqualTo(2));
            Assert.That(history.Records[0].Won,Is.False);
            Assert.That(history.Records[1].Won,Is.True);
            Assert.That(history.Records[0].Survivors,Is.Zero);
            Assert.That(history.Records[1].Survivors,Is.Positive);
            Assert.That(history.IsValid(),Is.True);
        }

        [UnityTest]
        public IEnumerator BackFromRetryReturnsToTitleAndDropsThePendingExclusions()
        {
            var book=Read<SiegeCodex>("_codex");
            for (int level=0;level<12;level++) Assert.That(book.CompleteDifficulty(level),Is.True);
            yield return Gesture("게임 시작");
            yield return Gesture("이전 난이도");
            yield return Gesture("지옥 7");
            var run=Read<SiegeRun>("_run");
            Finish(run,false);
            yield return null;
            yield return Gesture("다시 도전");
            Assert.That(Read<int>("_difficultyPage"),Is.EqualTo(3));
            Assert.That(Read<IReadOnlyList<int>>("_retryOpening"),Is.EqualTo(run.Opening));
            yield return Gesture("뒤로");
            Assert.That(Read<SiegeRun>("_run"),Is.Null);
            Assert.That(Read<IReadOnlyList<int>>("_retryOpening"),Is.Null);
            Assert.That(Read<SiegeHistory>("_history").Records.Count,Is.EqualTo(1));
            Assert.That(Find("전적").IsInteractable(),Is.True);
            yield return Gesture("게임 시작");
            Assert.That(Read<int>("_difficultyPage"),Is.EqualTo(4));
            yield return Gesture("지옥 10");
            Assert.That(Read<SiegeRun>("_run").Difficulty,Is.EqualTo(12));
        }
    }
}
