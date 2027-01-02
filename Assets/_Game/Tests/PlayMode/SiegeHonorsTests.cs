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
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeHonorsTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static bool Touch => UnityEngine.Application.isMobilePlatform ||
            System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private GameObject _host;
        private SiegeScreen _screen;
        private Canvas _canvas;
        private SiegeRun _run;
        private string _json;

        private void Set(string key,object value) => typeof(SiegeScreen).GetField(key,Private).SetValue(_screen,value);
        private object Show(string method,params object[] args) => typeof(SiegeScreen).GetMethod(method,Private).Invoke(_screen,args);
        private object Sim(string method,params object[] args) => typeof(SiegeRun).GetMethod(method,Private).Invoke(_run,args);
        private static void Total(SiegeUnit unit,string key,int value) => typeof(SiegeUnit).GetField(key,Private).SetValue(unit,value);
        private SiegeUnit Spawn(string key) => (SiegeUnit)Sim("Spawn",key,-1);
        private int[] Counts() => (int[])Show("ExportHonorRelics");
        private RectTransform Find(string key) => _canvas.GetComponentsInChildren<RectTransform>().SingleOrDefault(t=>t.name==key);
        private static string Text(Transform p,string path) => p.Find(path).GetComponent<TMP_Text>().text;
        private void Phase(string value) => typeof(SiegeRun).GetProperty("Phase").SetValue(_run,value);
        private void Wave(int wave) => typeof(SiegeRun).GetProperty("Wave").SetValue(_run,wave);

        [SetUp]
        public void Start()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Keep the player's profile isolated.");
            _host=new GameObject("Honors fixture");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen=_host.AddComponent<SiegeScreen>();
            _canvas=_host.GetComponentInChildren<Canvas>();
            Set("_desktop",!Touch);
            Set("_coach",false);
            Show("Fit");
            _json=Resources.Load<TextAsset>("SiegeBalance").text;
            _run=SiegeRun.Create(678,_json);
            _run.Choose(_run.Offer[0]);
            _run.Reveal(-1);
            Set("_run",_run);
            // The runner may run Update between SetUp and the first coroutine step.
            // Bind the same castle, HUD and cue listeners as a normal session before yielding.
            Show("Redraw");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_host) Object.Destroy(_host);
            yield return null;
        }

        private void CheckText(RectTransform panel)
        {
            Assert.That(panel,Is.Not.Null);
            Canvas.ForceUpdateCanvases();
            foreach (var label in panel.GetComponentsInChildren<TMP_Text>())
            {
                label.ForceMeshUpdate();
                Assert.That(label.isTextOverflowing || label.isTextTruncated,Is.False,label.name+" "+label.text);
            }
        }

        [UnityTest]
        public IEnumerator RoundHonorsCompareDeltasRetainCasualtiesAndCountLateSummons()
        {
            var old=Spawn("h8");
            var fallen=Spawn("c9");
            Total(old,"Dealt",3040);
            Total(old,"Taken",600);
            Show("Redraw");
            Show("BeginBattle");
            Total(old,"Dealt",3041);
            Total(fallen,"Dealt",62);
            typeof(SiegeUnit).GetProperty("Hp").SetValue(fallen,0);
            var late=Spawn("d2");
            Total(late,"Dealt",62);
            Total(late,"Taken",31);
            Total(late,"Blocked",33);
            // Complete the normal Update transition with a minimal end delay.
            typeof(SiegeRun).GetField("_endDelay",Private).SetValue(_run,.001);
            float deadline=Time.unscaledTime+3;
            while (_run.Phase=="battle" && Time.unscaledTime<deadline) yield return null;
            Assert.That(_run.Phase,Is.EqualTo("draw"));
            Assert.That(_run.Units,Has.No.Member(fallen));
            var panel=Find("RoundHonors");
            CheckText(panel);
            Assert.That(Text(panel,"HonorRound"),Does.Contain("1라운드"));
            Assert.That(Text(panel,"HonorAttack"),Does.Contain("불사의 군주").And.Contain("62"));
            Assert.That(Text(panel,"HonorTank"),Does.Contain("방패 골렘").And.Contain("64"));
            Assert.That(panel.GetComponentsInChildren<Graphic>().All(g=>!g.raycastTarget),Is.True);
            Assert.That(panel.GetComponent<CanvasGroup>().blocksRaycasts,Is.False);
            Capture("Draw");
            Show("ShowRoundHonors");
            Assert.That(Find("RoundHonors"),Is.EqualTo(panel));
            _run.Reveal(-1);
            Show("Redraw");
            Assert.That(Find("RoundHonors"),Is.Null);
        }

        [UnityTest]
        public IEnumerator RewardAndMerchantKeepTheNoticeOutsideChoiceButtons()
        {
            foreach (int wave in new[]{4,10})
            {
                if (_run.IsMarket) { _run.Choose(-1); _run.Reveal(-1); }
                Wave(wave);
                Show("Redraw");
                Show("BeginBattle");
                var unit=Spawn("c7");
                Total(unit,"Dealt",1245);
                Total(unit,"Taken",943);
                typeof(SiegeRun).GetField("_kingDefeated",Private).SetValue(_run,wave==10);
                Sim("FinishWave");
                Show("EndHonors");
                Show("Redraw");
                Show("ShowRoundHonors");
                var notice=Find("RoundHonors");
                CheckText(notice);
                Assert.That(_run.IsMarket,Is.EqualTo(wave==4));
                Assert.That(Text(notice,"HonorRound"),Is.EqualTo(wave+"라운드 MVP"));
                Assert.That(Text(notice,"HonorAttack"),Does.Contain("언데드 드래곤"));
                var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(_canvas.transform,notice);
                foreach (var button in _canvas.GetComponentsInChildren<Button>())
                {
                    var rect=(RectTransform)button.transform;
                    var corners=new Vector3[4];
                    rect.GetWorldCorners(corners);
                    var box=new Bounds(_canvas.transform.InverseTransformPoint(corners[0]),Vector3.zero);
                    foreach (var corner in corners) box.Encapsulate(_canvas.transform.InverseTransformPoint(corner));
                    Assert.That(bounds.Intersects(box),Is.False,button.name);
                }
                Capture(wave==4 ? "Shop" : "Reward");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator FeatherRevertsAttemptOnlyAndTheNextRunStartsClean()
        {
            var relics=(List<int>)_run.Relics;
            relics.Clear();
            relics.AddRange(new[]{20,39});
            Show("Redraw");
            Sim("Trigger",20,null);
            Show("BeginBattle");
            Sim("Trigger",20,null);
            Sim("Trigger",20,null);
            Assert.That(Counts()[20],Is.EqualTo(1),"A live battle saves its confirmed baseline");
            Assert.That(Sim("TryReturnToPreparation"),Is.EqualTo(true));
            Show("EndHonors");
            Show("Redraw");
            Show("ShowRoundHonors");
            Assert.That(Find("RoundHonors"),Is.Null);
            Assert.That(Counts()[20],Is.EqualTo(1));
            Assert.That(Counts()[39],Is.EqualTo(1));
            var saved=Counts();
            Show("RestoreHonorRelics",saved);
            saved[20]=999;
            Show("BeginBattle");
            Sim("Trigger",20,null);
            Sim("Trigger",20,null);
            Phase("lost");
            Show("EndHonors");
            Assert.That(Counts()[20],Is.EqualTo(3));
            Assert.That(Counts()[39],Is.EqualTo(1));
            Set("_run",SiegeRun.CreatePractice(_json));
            Show("Redraw");
            Show("BeginHonors");
            Show("EndHonors");
            Assert.That(Counts().Sum(),Is.Zero);
            Set("_run",SiegeRun.Create(678,_json));
            Show("Redraw");
            Assert.That(Counts().Sum(),Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SettlementUsesHistoryAndActualRelicTriggersAcrossRedraws()
        {
            var relics=(List<int>)_run.Relics;
            relics.Clear();
            relics.AddRange(Enumerable.Range(0,15));
            relics.Add(16);
            var attack=Spawn("h8");
            var tank=Spawn("c9");
            Total(attack,"Dealt",24318);
            Total(tank,"Taken",602);
            Total(tank,"Blocked",310);
            Wave(50);
            Show("Redraw");
            Sim("Trigger",2,null);
            Sim("Trigger",2,null);
            Sim("Trigger",5,null);
            Phase("won");
            for (int pass=0;pass<2;pass++)
            {
                Show("Redraw");
                var result=Find("ResultHonors");
                CheckText(result);
                Assert.That(Text(result,"ResultAttack/HonorName"),Is.EqualTo("폭풍 늑대"));
                Assert.That(Text(result,"ResultAttack/HonorDetail"),Does.Contain(24318.ToString("N0")));
                Assert.That(Text(result,"ResultTank/HonorName"),Is.EqualTo("불사의 군주"));
                Assert.That(Text(result,"ResultTank/HonorDetail"),Does.Contain("912"));
                Assert.That(Text(result,"ResultTreasure/HonorName"),Is.EqualTo("회귀의 모래시계"));
                Assert.That(Text(result,"ResultTreasure/HonorDetail"),Is.EqualTo("2회 발동"));
                Assert.That(result.GetComponentsInChildren<SiegePointer>().Count(i=>i.name.StartsWith("ResultRelic")),Is.EqualTo(16));
                for (int i=0;i<8;i++)
                {
                    int n=_run.SynergyCount(i);
                    Assert.That(Text(result,"ResultSet"+i),Does.EndWith((n>=6 ? 6 : n>=4 ? 4 : 2)+"세트"));
                }
                Assert.That(result.Find("다시 도전").GetComponent<Button>().IsInteractable(),Is.True);
                Assert.That(result.Find("타이틀").GetComponent<Button>().IsInteractable(),Is.True);
                Assert.That(result.Find("게임 종료")!=null,Is.EqualTo(!Touch));
            }
            Capture("Won");
            yield return null;
        }

        [UnityTest]
        public IEnumerator LossWithoutContributionsDoesNotInventAnAward()
        {
            int summons=_run.Participants.Count;
            foreach (var ally in _run.Participants) typeof(SiegeUnit).GetProperty("Hp").SetValue(ally,0);
            Phase("lost");
            Show("Redraw");
            var result=Find("ResultHonors");
            CheckText(result);
            Assert.That(result.Find("ResultAttack"),Is.Null);
            Assert.That(result.Find("ResultTank"),Is.Null);
            Assert.That(result.Find("ResultTreasure"),Is.Null);
            Assert.That(Text(result,"ResultSummary"),Does.Contain($"소환 {summons}마리")
                .And.Contain($"보유 유물 {_run.Relics.Count}개"));
            Capture("Lost");
            yield return null;
        }

        private void Capture(string name)
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            int w=Touch ? 844 : 1920,h=Touch ? 390 : 1080;
            var camera=new GameObject("Honors preview").AddComponent<Camera>();
            camera.enabled=false;
            var target=RenderTexture.GetTemporary(w,h,24);
            var previous=RenderTexture.active;
            var mode=_canvas.renderMode;
            var oldCamera=_canvas.worldCamera;
            float distance=_canvas.planeDistance;
            Texture2D frame=null;
            try
            {
                camera.orthographic=true;
                camera.orthographicSize=h/2f;
                camera.aspect=(float)w/h;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=Color.black;
                camera.targetTexture=target;
                _canvas.renderMode=RenderMode.ScreenSpaceCamera;
                _canvas.worldCamera=camera;
                _canvas.planeDistance=1;
                Show("FitViewport",new Rect(0,0,w,h),new Vector2(w,h));
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                frame=new Texture2D(w,h,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,w,h),0,0);
                frame.Apply();
                File.WriteAllBytes(Path.Combine(UnityEngine.Application.dataPath,"../Logs",
                    (Touch ? "TouchHonors-" : "Honors-")+name+".png"),frame.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=null;
                _canvas.renderMode=mode;
                _canvas.worldCamera=oldCamera;
                _canvas.planeDistance=distance;
                RenderTexture.active=previous;
                if (frame) Object.Destroy(frame);
                Object.Destroy(camera.gameObject);
                RenderTexture.ReleaseTemporary(target);
                Show("Fit");
                Canvas.ForceUpdateCanvases();
            }
        }
    }
}
