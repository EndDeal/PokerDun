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
    public sealed class SiegeVeteranReportTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static bool Touch => UnityEngine.Application.isMobilePlatform ||
            System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private GameObject _host;
        private SiegeScreen _screen;
        private Canvas _canvas;
        private string _json;

        private void Set(string key,object value) => typeof(SiegeScreen).GetField(key,Private).SetValue(_screen,value);
        private T Read<T>(string key) => (T)typeof(SiegeScreen).GetField(key,Private).GetValue(_screen);
        private void Call(string key,params object[] args) => typeof(SiegeScreen).GetMethod(key,Private).Invoke(_screen,args);
        private static void Assign(object instance,string key,object value) =>
            instance.GetType().GetProperty(key,Private|BindingFlags.Public).SetValue(instance,value);
        private RectTransform Find(string key) => _canvas.GetComponentsInChildren<RectTransform>().Single(t=>t.name==key);
        private string Text(string key) => Find(key).GetComponent<TMP_Text>().text;
        private void Press(string key)
        {
            var button=Find(key).GetComponent<Button>();
            Assert.That(button.IsInteractable(),Is.True,key);
            button.onClick.Invoke();
        }

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Keep player data isolated.");
            _host=new GameObject("Veteran report fixture");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen=_host.AddComponent<SiegeScreen>();
            _canvas=_host.GetComponentInChildren<Canvas>();
            _json=Resources.Load<TextAsset>("SiegeBalance").text;
            Set("_desktop",!Touch);
            Set("_coach",false);
            Set("_learned",true);
            Set("_music",false);
            Set("_sound",false);
            Call("Fit");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_host) Object.Destroy(_host);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SettlementAndArchiveKeepOneFullJourneyAcrossBackAndRedraw()
        {
            var run=SiegeRun.Create(7,_json).EnableAdventures().EnableVeterans();
            run.Choose(run.Offer[0]);
            SiegeUnit Spawn(string key) => (SiegeUnit)typeof(SiegeRun).GetMethod("Spawn",Private)
                .Invoke(run,new object[]{key,-1});
            var scorer=Spawn("c7");
            var survivor=Spawn("s9");
            typeof(SiegeUnit).GetField("Dealt",Private).SetValue(scorer,93812);
            typeof(SiegeUnit).GetField("Blocked",Private).SetValue(scorer,512);
            Assign(survivor,"BestSurvival",48);
            var ids=(int[])typeof(SiegeRun).GetField("_eventIds",Private).GetValue(run);
            new[]{2,20,7,10,9}.CopyTo(ids,0);
            for (int i=0;i<5;i++)
            {
                Assign(run,"Wave",run.EventWave(i));
                Assert.That(run.ResolveEvent(i==1 ? 3 : 0),Is.True);
            }
            Assign(run,"Wave",50);
            run.Reveal(-1);
            run.ConfirmSummon();
            Assign(run,"BestHandRank",9);
            Assign(run,"SpecialRoyal",true);
            for (int i=0;i<8;i++) run.MagicUses[i]=i+1;
            var relics=(List<int>)run.Relics;
            relics.Clear();
            relics.AddRange(Enumerable.Range(0,18));
            Set("_run",run);
            Assign(run,"Phase","won");
            Call("Redraw");
            Call("Redraw");
            var history=Read<SiegeHistory>("_history");
            Assert.That(history.IsValid(),Is.True);
            var record=history.Records.Single();
            Assert.That(Read<SiegeCodex>("_codex").Career.CardUses(7),Is.EqualTo(8));
            Assert.That(Find("JourneyMvp").Find("LeaderScore").GetComponent<TMP_Text>().text,
                Does.Contain(record.Mvp.Contribution.ToString("N0")));
            Assert.That(Find("JourneySurvivor").Find("LeaderScore").GetComponent<TMP_Text>().text,
                Is.EqualTo("48라운드"));
            Assert.That(Find("결과 공유").GetComponent<Button>().IsInteractable(),Is.True);
            Capture("Result","ResultHonors");
            Press("타이틀");
            Press("전적");
            Press("전적 1");
            Capture("Fighters","Archive");
            Assert.That(Text("LeadingScore"),Is.EqualTo(93812.ToString("N0")));
            Call("SortReport",true);
            Assert.That(Text("LeadingScore"),Is.EqualTo("512"));
            Call("SortReport",false);
            Press("모험 기록");
            Assert.That(Text("JourneyHand"),Is.EqualTo("로열 플러시"));
            Assert.That(Text("JourneyRoyal"),Is.EqualTo("특수 카드로 완성"));
            for (int i=0;i<8;i++) Assert.That(Text("JourneyCard"+i),Does.EndWith((i+1)+"회"));
            for (int i=0;i<record.Visits.Length;i++)
            {
                var visit=record.Visits[i];
                var lines=Find("JourneyVisit"+i).GetComponentsInChildren<TMP_Text>().Select(x=>
                {
                    x.ForceMeshUpdate();
                    return x.GetParsedText();
                }).ToArray();
                string option=visit.Id==2 ? "왼쪽 카드 뽑기" : visit.Option;
                string[] expected=visit.Passed ? new[]{visit.Wave+"라운드",visit.Title,"지나침"} :
                    new[]{visit.Wave+"라운드",visit.Title,option,visit.Positive ? "성공" : "실패",visit.Result.Replace('\n',' ')};
                Assert.That(lines,Is.EqualTo(expected));
            }
            for (int i=0;i<record.SynergyTiers.Length;i++)
                if (record.SynergyTiers[i]>0)
                    Assert.That(Text("JourneySet"+i),Does.EndWith(record.SynergyTiers[i]+"세트"));
            Capture("Journey","Archive");
            Press("돌아가기");
            Assert.That(Find("모험 기록").GetComponent<Button>().IsInteractable(),Is.True);
            Press("목록");
            Assert.That(Find("전적 1"),Is.Not.Null);
            Assert.That(history.Records.Count,Is.EqualTo(1));
            yield return null;
        }

        [TestCase(0)]
        [TestCase(42)]
        public void ReportHighlightsTiedLeadersButNotAnEmptyColumn(int points)
        {
            var run=SiegeRun.Create(11,_json).EnableAdventures().EnableVeterans();
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            var spawn=typeof(SiegeRun).GetMethod("Spawn",Private);
            for (int i=0;i<2;i++)
            {
                var fighter=(SiegeUnit)spawn.Invoke(run,new object[]{i==0 ? "c7" : "d7",-1});
                typeof(SiegeUnit).GetField("Dealt",Private).SetValue(fighter,points);
                typeof(SiegeUnit).GetField(i==0 ? "Taken" : "Blocked",Private).SetValue(fighter,points);
            }
            Assign(run,"Phase","lost");
            var history=Read<SiegeHistory>("_history");
            Assert.That(history.Add(run,System.DateTime.Now),Is.True);
            Call("OpenHistory");
            Press("전적 1");
            foreach(bool tank in new[]{false,true})
            {
                Call("SortReport",tank);
                var labels=_canvas.GetComponentsInChildren<TMP_Text>().Where(x=>x.name=="LeadingScore").ToArray();
                Assert.That(labels.Length,Is.EqualTo(points==0 ? 0 : 2));
                Assert.That(labels.All(x=>x.text==points.ToString("N0")),Is.True);
            }
        }

        [UnityTest]
        public IEnumerator ReviewShowsEachSavedBossShapeAndHitCount()
        {
            var history=Read<SiegeHistory>("_history");
            foreach (int wave in new[]{20,30,40})
            {
                var run=SiegeRun.Create(11,_json).EnableAdventures().EnableVeterans();
                run.Choose(run.Offer[0]);
                Assign(run,"Wave",wave);
                typeof(SiegeRun).GetMethod("BeginWave",Private).Invoke(run,null);
                run.Choose(-1);
                run.Reveal(-1);
                ((List<int>)run.Relics).Clear();
                foreach (var ally in run.Units.Where(u=>u.Ally))
                {
                    Assign(ally,"Hp",1);
                    Assign(ally,"PosX",SiegeRun.StormRearX);
                    Assign(ally,"PosY",SiegeRun.EliteCenterY);
                }
                run.Fight();
                run.Tick(240);
                Assert.That(history.Add(run,System.DateTime.Now),Is.True,run.Phase);
                Call("OpenHistory");
                Press("전적 1");
                Press("마지막 전투");
                var area=Find("ReviewWarning");
                Assert.That(area.GetComponent<SiegeVeteranZone>()!=null,Is.EqualTo(wave!=30));
                Assert.That(Text("ReviewDanger"),Does.Contain(wave==20 ? "부채꼴 검기" : wave==30 ? "후열 기습" : "낙뢰")
                    .And.Contain(run.LastBattle.DangerHits+"마리"));
                Capture("Review"+wave,"Archive");
                Press("돌아가기");
                Press("목록");
                Press("닫기");
            }
            yield return null;
        }

        private void Capture(string name,string panel) =>
            CapturePanel(_screen,_canvas,Find(panel),"VeteranReport-"+name);

        internal static void CapturePanel(SiegeScreen screen,Canvas canvas,RectTransform panel,string name)
        {
            void Fit(string method,params object[] args) =>
                typeof(SiegeScreen).GetMethod(method,Private).Invoke(screen,args);
            Canvas.ForceUpdateCanvases();
            foreach (var label in panel.GetComponentsInChildren<TMP_Text>())
            {
                label.ForceMeshUpdate();
                Assert.That(label.isTextTruncated || label.isTextOverflowing,Is.False,name+" "+label.name+" "+label.text);
            }
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            int w=Touch ? 800 : 1920,h=Touch ? 360 : 1080;
            var camera=new GameObject("Journey capture").AddComponent<Camera>();
            camera.enabled=false;
            var target=RenderTexture.GetTemporary(w,h,24);
            var previous=RenderTexture.active;
            var mode=canvas.renderMode;
            var oldCamera=canvas.worldCamera;
            float distance=canvas.planeDistance;
            Texture2D frame=null;
            try
            {
                camera.orthographic=true;
                camera.orthographicSize=h/2f;
                camera.aspect=(float)w/h;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=Color.black;
                camera.targetTexture=target;
                canvas.renderMode=RenderMode.ScreenSpaceCamera;
                canvas.worldCamera=camera;
                canvas.planeDistance=1;
                Fit("FitViewport",new Rect(0,0,w,h),new Vector2(w,h));
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                frame=new Texture2D(w,h,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,w,h),0,0);
                frame.Apply();
                File.WriteAllBytes(Path.Combine(UnityEngine.Application.dataPath,"../Logs",
                    (Touch ? "Touch" : "")+name+".png"),frame.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=null;
                canvas.renderMode=mode;
                canvas.worldCamera=oldCamera;
                canvas.planeDistance=distance;
                RenderTexture.active=previous;
                if (frame) Object.Destroy(frame);
                Object.Destroy(camera.gameObject);
                RenderTexture.ReleaseTemporary(target);
                Fit("Fit");
                Canvas.ForceUpdateCanvases();
            }
        }
    }
}
