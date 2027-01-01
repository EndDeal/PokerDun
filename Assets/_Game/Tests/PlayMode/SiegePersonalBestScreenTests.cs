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
    public sealed class SiegePersonalBestScreenTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static bool Touch=>UnityEngine.Application.isMobilePlatform ||
            System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private SiegeScreen _screen;
        private Canvas _canvas;
        private SiegeCodex _book;
        private SiegeHistory _history;

        private void Set(string name,object value)=>typeof(SiegeScreen).GetField(name,Private).SetValue(_screen,value);
        private void Invoke(string name,params object[] args)=>typeof(SiegeScreen).GetMethod(name,Private).Invoke(_screen,args);
        private Button Find(string name)=>_canvas.GetComponentsInChildren<Button>().SingleOrDefault(b=>b.name==name);
        private Transform Detail=>_canvas.transform.Find("SafeArea/Overlay/Codex/CodexDetail");
        private static string Text(Transform parent)=>string.Join(" ",parent.GetComponentsInChildren<TMP_Text>().Select(t=>t.text));

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Use an isolated profile in batch mode.");
            var host=new GameObject("Monster record test");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            _screen=host.AddComponent<SiegeScreen>();
            _canvas=host.GetComponentInChildren<Canvas>();
            _book=new SiegeCodex();
            _history=new SiegeHistory();
            Set("_codex",_book);
            Set("_history",_history);
            Set("_desktop",!Touch);
            Set("_coach",false);
            Set("_music",false);
            Set("_sound",false);
            Invoke("Fit");
            Invoke("Redraw");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_screen) Object.Destroy(_screen.gameObject);
            yield return null;
        }

        private void Report(bool legacy)
        {
            var run=SiegeRun.CreateForProfile(11,Resources.Load<TextAsset>("SiegeBalance").text,null,null,
                difficulty:12).EnableAdventures();
            if (!legacy) run.EnableVeterans();
            run.Choose(run.Offer[0]);
            for (int i=0;i<2;i++)
            {
                typeof(SiegeRun).GetProperty("Wave").SetValue(run,i==0 ? 2 : 12);
                var fighter=(SiegeUnit)typeof(SiegeRun).GetMethod("Spawn",Private)
                    .Invoke(run,new object[]{legacy ? "h1" : "h0",-1});
                typeof(SiegeUnit).GetField("Dealt",Private).SetValue(fighter,i==0 ? 12345 : 8765);
                typeof(SiegeUnit).GetField("Kills",Private).SetValue(fighter,i==0 ? 12 : 20);
                typeof(SiegeUnit).GetField("Taken",Private).SetValue(fighter,i==0 ? 724 : 56);
                typeof(SiegeUnit).GetField("Blocked",Private).SetValue(fighter,i==0 ? 156 : 80);
                if (!legacy) typeof(SiegeUnit).GetProperty("BestSurvival").SetValue(fighter,i==0 ? 8 : 21);
                typeof(SiegeUnit).GetProperty("Hp").SetValue(fighter,0);
            }
            typeof(SiegeRun).GetProperty("Wave").SetValue(run,44);
            typeof(SiegeRun).GetProperty("Phase").SetValue(run,"lost");
            Assert.That(_history.Add(run,new System.DateTime(2027,1,2,18,35,0)),Is.True);
            Assert.That(_history.IsValid(),Is.True);
        }

        [UnityTest]
        public IEnumerator PersonalBestSwitchPreservesTotalsAndIndex()
        {
            Report(false);
            Invoke("RecordCareer",_history.Records[0]);
            Invoke("RecordCareer",_history.Records[0]);
            yield return null;
            yield return Press("도감");
            Assert.That(Text(Detail),Does.Contain(21110.ToString("N0")));
            yield return Press("개인 최고 기록");
            Assert.That(Text(Detail),Does.Not.Contain("#"),"Keep internal unit IDs out of the player record.");
            var kills=Text(Detail.Find("PersonalBestKills"));
            Assert.That(kills,Does.Contain("20마리").And.Contain("12라운드 소환").And.Contain("지옥 10"));
            Assert.That(kills,Does.Contain("44라운드 패배").And.Contain("2027.01.02"));
            Assert.That(Text(Detail.Find("PersonalBestDamage")),Does.Contain(12345.ToString("N0")).And.Contain("2라운드 소환"));
            Assert.That(Text(Detail.Find("PersonalBestDefense")),Does.Contain("880"));
            Assert.That(Text(Detail.Find("PersonalBestSurvival")),Does.Contain("21라운드"));
            yield return Capture();
            yield return Press("몬스터 정보");
            Assert.That(Text(Detail),Does.Contain("들개").And.Contain(21110.ToString("N0")));
            yield return Press("개인 최고 기록");
            yield return Press("Entry2");
            Assert.That(Text(Detail),Does.Contain("미발견"));
            Assert.That(Find("개인 최고 기록"),Is.Null);
            Assert.That(Find("몬스터 정보"),Is.Null);
        }

        [UnityTest]
        public IEnumerator LegacyMigrationAndEmptySpeciesAreDistinct()
        {
            Report(true);
            _book.DiscoverUnit("h0");
            Invoke("RecoverCareer");
            yield return null;
            yield return Press("도감");
            yield return Press("개인 최고 기록");
            Assert.That(Text(Detail),Does.Contain("아직 개인 기록이 없어요"));
            yield return Press("Entry1");
            Assert.That(Text(Detail),Does.Contain("이전 판은 개인 최고 기록에서 확인하세요"));
            yield return Press("개인 최고 기록");
            Assert.That(Text(Detail.Find("PersonalBestSurvival")),Does.Contain("기록 없음"));
            Assert.That(Text(Detail.Find("PersonalBestKills")),Does.Contain("20마리"));
            Assert.That(_book.Career.Summons(1),Is.Zero);
        }

        private IEnumerator Press(string name)
        {
            var button=Find(name);
            Assert.That(button && button.IsInteractable(),Is.True,name);
            float ready=(float)typeof(SiegeButton).GetField("EarliestPress",Private).GetValue(button);
            Assert.That(ready-Time.unscaledTime,Is.LessThan(3),name);
            while (Time.unscaledTime<ready) yield return null;
            Canvas.ForceUpdateCanvases();
            var pointer=new PointerEventData(EventSystem.current)
            {
                button=PointerEventData.InputButton.Left, pointerId=Touch ? 0 : -1, eligibleForClick=true,
                position=RectTransformUtility.WorldToScreenPoint(null,button.transform.position)
            };
            pointer.pressPosition=pointer.position;
            var hits=new List<RaycastResult>();
            _canvas.GetComponent<GraphicRaycaster>().Raycast(pointer,hits);
            if (SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null || hits.Count>0)
            {
                Assert.That(hits,Is.Not.Empty,name);
                Assert.That(hits[0].gameObject.GetComponentInParent<Button>(),Is.SameAs(button),name);
                pointer.pointerCurrentRaycast=hits[0];
            }
            ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerUpHandler);
            Assert.That(pointer.eligibleForClick,Is.True,name);
            ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerClickHandler);
            yield return null;
        }

        private IEnumerator Capture()
        {
            int w=Touch ? 800 : 1920,h=Touch ? 360 : 1080,inset=Touch ? 32 : 0;
            var mode=_canvas.renderMode;
            var oldCamera=_canvas.worldCamera;
            var distance=_canvas.planeDistance;
            var active=RenderTexture.active;
            Camera camera=null;
            RenderTexture target=null;
            Texture2D frame=null;
            try
            {
                if (SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
                {
                    camera=new GameObject("Personal best capture").AddComponent<Camera>();
                    camera.enabled=false;
                    camera.orthographic=true;
                    camera.orthographicSize=h*.5f;
                    camera.targetTexture=target=RenderTexture.GetTemporary(w,h,24);
                    _canvas.renderMode=RenderMode.ScreenSpaceCamera;
                    _canvas.worldCamera=camera;
                    _canvas.planeDistance=1;
                }
                Invoke("FitViewport",new Rect(inset,0,w-2*inset,h),new Vector2(w,h));
                Canvas.ForceUpdateCanvases();
                Assert.That(Find("몬스터 정보"),Is.Not.Null);
                foreach(var button in Detail.GetComponentsInChildren<SiegeButton>())
                {
                    if (!camera) continue;
                    var corners=new Vector3[4];
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    foreach(var corner in corners)
                    {
                        var screen=RectTransformUtility.WorldToScreenPoint(camera,corner);
                        Assert.That(screen.x,Is.InRange(inset-1f,w-inset+1f),button.name);
                        Assert.That(screen.y,Is.InRange(-1f,h+1f),button.name);
                    }
                }
                foreach (var label in Detail.GetComponentsInChildren<TMP_Text>())
                {
                    label.ForceMeshUpdate();
                    Assert.That(label.isTextOverflowing || label.isTextTruncated,Is.False,label.text);
                    if (label.name!="Result") continue;
                    var date=label.transform.parent.Find("Ended").GetComponent<TMP_Text>();
                    date.ForceMeshUpdate();
                    float resultRight=label.transform.localPosition.x+label.textBounds.max.x;
                    float dateLeft=date.transform.localPosition.x+date.textBounds.min.x;
                    Assert.That(dateLeft-resultRight,Is.GreaterThan(12f),label.text);
                }
                if (camera)
                {
                    camera.Render();
                    RenderTexture.active=target;
                    frame=new Texture2D(w,h,TextureFormat.RGB24,false);
                    frame.ReadPixels(new Rect(0,0,w,h),0,0);
                    frame.Apply();
                    string name=Touch ? "PersonalBest-Touch.png" : "PersonalBest-PC.png";
                    string folder=Path.Combine(UnityEngine.Application.dataPath,"../Logs/QA-20270102-Release29/02");
                    Directory.CreateDirectory(folder);
                    File.WriteAllBytes(Path.Combine(folder,name),frame.EncodeToPNG());
                }
            }
            finally
            {
                if (camera) camera.targetTexture=null;
                _canvas.renderMode=mode;
                _canvas.worldCamera=oldCamera;
                _canvas.planeDistance=distance;
                RenderTexture.active=active;
                if (target) RenderTexture.ReleaseTemporary(target);
                if (frame) Object.Destroy(frame);
                if (camera) Object.Destroy(camera.gameObject);
                Invoke("Fit");
                Canvas.ForceUpdateCanvases();
            }
            yield return null;
        }
    }
}
