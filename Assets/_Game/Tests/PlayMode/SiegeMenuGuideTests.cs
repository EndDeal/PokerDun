using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeMenuGuideTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static bool Touch => UnityEngine.Application.isMobilePlatform ||
            System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private SiegeScreen _screen;
        private Canvas _canvas;
        private SiegeCodex _book;
        private T Get<T>(string field) => (T)typeof(SiegeScreen).GetField(field,Private).GetValue(_screen);
        private void Set(string field,object value) => typeof(SiegeScreen).GetField(field,Private).SetValue(_screen,value);
        private void Call(string method,params object[] args) =>
            typeof(SiegeScreen).GetMethod(method,Private).Invoke(_screen,args);
        private Button Find(string name) => _canvas.GetComponentsInChildren<Button>().Single(b=>b.name==name);
        private TMP_Text[] Labels => _canvas.GetComponentsInChildren<TMP_Text>();

        [SetUp]
        public void Create()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Keep player progress separate.");
            var host=new GameObject("Menu guides");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            _screen=host.AddComponent<SiegeScreen>();
            _screen.enabled=false;
            _canvas=host.GetComponentInChildren<Canvas>();
            _book=Get<SiegeCodex>("_codex");
            Set("_desktop",!Touch);
            Set("_practiceDone",true);
            Set("_learned",true);
            Set("_coach",false);
            Call("Fit");
            Call("Redraw");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_screen) Object.Destroy(_screen.gameObject);
            yield return null;
        }

        private void Tap(string name)
        {
            var button=Find(name);
            Assert.That(button.IsInteractable(),Is.True,name);
            button.onClick.Invoke();
            Assert.That(Get<bool>("_screenRecovery"),Is.False,name);
        }

        private static void CheckLine(TMP_Text label)
        {
            label.ForceMeshUpdate();
            Assert.That(label.isTextOverflowing || label.isTextTruncated || label.raycastTarget,Is.False,label.text);
            Assert.That(label.textInfo.lineCount,Is.EqualTo(1),label.text);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(22)]
        public void OneLegendAndAVisibleMarkForEachUnvisitedEncounter(int known)
        {
            // Seed the batch-only book directly so every entry on all three pages can be checked.
            var visits=(long[])typeof(SiegeCareer).GetField("_visits",Private).GetValue(_book.Career);
            for (int id=0;id<known;id++) visits[id]=id+1;
            Tap("도감");
            Tap("운 시험");
            for (int id=0;id<visits.Length;id++)
            {
                if (id%8==0)
                {
                    if (id>0) Tap("다음 쪽");
                    Assert.That(Labels.Single(t=>t.name=="Collection5").text,Does.StartWith($"{known} / 22"));
                    var legends=Labels.Where(t=>t.text.Contains("방문 전")).ToArray();
                    Assert.That(legends.Length,Is.EqualTo(known==22 ? 0 : 1));
                    if (legends.Length>0) Assert.That(legends[0].text,Is.EqualTo("◇ 방문 전"));
                    if (id==0) Capture("Visits"+known);
                }
                var cell=Find("Entry"+id);
                var labels=cell.GetComponentsInChildren<TMP_Text>();
                Assert.That(labels.Select(t=>t.text),Is.EquivalentTo(new[]
                    { SiegeRun.EncounterName(id),id<known ? $"방문 {id+1}회" : "◇" }));
                foreach (var label in labels) CheckLine(label);
            }
            Tap("특수 카드");
            Assert.That(Labels.Any(t=>t.name is "VisitLegend" or "Unvisited"),Is.False);
            Assert.That(_book.Career.VisitedEvents,Is.EqualTo(known));
        }

        [Test]
        public void OutcomeRowsStaySeparateAndDoNotInventOddsForCertainEvents()
        {
            Tap("도감");
            Tap("운 시험");
            for (int id=0;id<SiegeRun.EncounterCount;id++)
            {
                if (id>0 && id%8==0) Tap("다음 쪽");
                Tap("Entry"+id);
                // Clear hides the old detail immediately. Destroy retires it at the end of the frame.
                var labels=Get<RectTransform>("_detail").GetComponentsInChildren<TMP_Text>();
                foreach (var label in labels) CheckLine(label);
                var reward=(RectTransform)labels.Single(t=>t.name=="Condition" && t.transform.parent.name=="GuideReward").transform.parent;
                var risk=(RectTransform)labels.Single(t=>t.name=="Condition" && t.transform.parent.name=="GuideRisk").transform.parent;
                Assert.That(reward.anchoredPosition.y-risk.anchoredPosition.y,
                    Is.GreaterThan((reward.rect.height+risk.rect.height)/2));
                var expected=id switch
                {
                    15 => ("성공","실패"), 17 => ("확정","조건"), 19 => ("확정","종류"),
                    20 => ("성공 1/3","실패 2/3"), _ => ("성공 50%","실패 50%")
                };
                Assert.That(reward.Find("Condition").GetComponent<TMP_Text>().text,Is.EqualTo(expected.Item1));
                Assert.That(risk.Find("Condition").GetComponent<TMP_Text>().text,Is.EqualTo(expected.Item2));
                if (id==10)
                {
                    string note=labels.Single(t=>t.name=="GuideNote").text;
                    Assert.That(note,Does.Contain("검").And.Contain("공격력").And.Contain("샘").And.Contain("전체 회복 봉인"));
                }
                if (id==15) Assert.That(labels.Single(t=>t.name=="GuideOffer").text,Does.Contain("각 25%"));
                if (id is 10 or 15 or 17 or 20) Capture("Event"+id);
            }
            Assert.That(_book.Career.VisitedEvents,Is.Zero);
        }

        private void CheckPage(int page,bool intro=false)
        {
            var labels=Labels;
            Assert.That(labels.Single(t=>t.name=="DifficultyRange").text,Is.EqualTo($"{page}/5쪽"));
            var eclipses=_canvas.GetComponentsInChildren<RectTransform>().Where(t=>t.name=="EclipseInlay").ToArray();
            Assert.That(eclipses.Length,Is.EqualTo(page==5 ? 1 : 0));
            if (page==5)
            {
                Assert.That(eclipses[0].parent,Is.EqualTo(Find("지옥 10").transform));
                Assert.That(eclipses[0].GetComponent<UnityEngine.UI.Graphic>().raycastTarget,Is.False);
            }
            Assert.That(labels.Count(t=>t.text.Contains("50라운드")),Is.EqualTo(intro ? 1 : 0));
            Assert.That(labels.Any(t=>t.text.Contains("단계") || t.text.Contains("~")),Is.False);
            foreach (var label in labels) CheckLine(label);
        }

        [Test]
        public void FirstPageShowsTheUnlockRuleOnceAndKeepsTheLockedCardConditions()
        {
            Tap("게임 시작");
            CheckPage(1,true);
            Assert.That(Find("보통").IsInteractable(),Is.False);
            Assert.That(Find("보통").GetComponentsInChildren<TMP_Text>().Select(t=>t.text),Has.Member("쉬움 승리 시 해금"));
            Capture("First");
            Tap("다음 난이도");
            CheckPage(2);
            Tap("이전 난이도");
            CheckPage(1);
            Tap("뒤로");
            Tap("게임 시작");
            CheckPage(1);
            Assert.That(Get<SiegeRun>("_run"),Is.Null);
            Assert.That(_book.HighestDifficulty,Is.Zero);
            for (int i=0;i<4;i++) Tap("다음 난이도");
            CheckPage(5);
            Assert.That(Find("지옥 10").IsInteractable(),Is.False);
            Capture("LockedEclipse37");
        }

        [TestCase(3,2)]
        [TestCase(12,5)]
        public void OpenAndRetryKeepTheCorrectPageAtHellOneAndTen(int level,int page)
        {
            for (int i=0;i<level;i++) Assert.That(_book.CompleteDifficulty(i),Is.True);
            Tap("게임 시작");
            CheckPage(page);
            string name="지옥 "+(level-2);
            Capture("Hell"+(level-2));
            Tap(name);
            var run=Get<SiegeRun>("_run");
            Assert.That(run.Difficulty,Is.EqualTo(level));
            run.Choose(run.Offer[0]);
            typeof(SiegeRun).GetProperty("Wave").SetValue(run,30);
            typeof(SiegeRun).GetProperty("Phase").SetValue(run,"lost");
            Call("Redraw");
            Tap("다시 도전");
            CheckPage(page);
            Assert.That(Find(name).IsInteractable(),Is.True);
            Assert.That(Get<SiegeHistory>("_history").Records.Count,Is.EqualTo(1));
            Assert.That(_book.HighestDifficulty,Is.EqualTo(level));
        }

        private void Capture(string name)
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            int w=Touch ? 800 : 1920,h=Touch ? 360 : 1080,inset=Touch ? 32 : 0;
            var camera=new GameObject("Menu guide capture").AddComponent<Camera>();
            camera.enabled=false;
            var mode=_canvas.renderMode;
            var oldCamera=_canvas.worldCamera;
            float distance=_canvas.planeDistance;
            var previous=RenderTexture.active;
            var target=RenderTexture.GetTemporary(w,h,24);
            Texture2D frame=null;
            try
            {
                camera.orthographic=true;
                camera.orthographicSize=h/2f;
                camera.targetTexture=target;
                _canvas.renderMode=RenderMode.ScreenSpaceCamera;
                _canvas.worldCamera=camera;
                _canvas.planeDistance=1;
                Call("FitViewport",new Rect(inset,0,w-2*inset,h),new Vector2(w,h));
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                frame=new Texture2D(w,h,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,w,h),0,0);
                frame.Apply();
                File.WriteAllBytes(Path.Combine(UnityEngine.Application.dataPath,"../Logs",
                    (Touch ? "TouchMenus32-" : "Menus32-")+name+".png"),frame.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=null;
                _canvas.renderMode=mode;
                _canvas.worldCamera=oldCamera;
                _canvas.planeDistance=distance;
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                if (frame) Object.Destroy(frame);
                Object.Destroy(camera.gameObject);
                Call("Fit");
                Canvas.ForceUpdateCanvases();
            }
        }
    }
}
