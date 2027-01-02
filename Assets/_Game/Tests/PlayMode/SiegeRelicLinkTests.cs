using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeRelicLinkTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private SiegeScreen _screen;
        private SiegeRun _run;
        private Canvas _canvas;
        private bool _touch;
        private void Set(string key,object value)=>typeof(SiegeScreen).GetField(key,Private).SetValue(_screen,value);
        private T Get<T>(string key)=>(T)typeof(SiegeScreen).GetField(key,Private).GetValue(_screen);
        private object Call(string key,params object[] args)=>typeof(SiegeScreen).GetMethod(key,Private).Invoke(_screen,args);
        private object Sim(string key,params object[] args)=>typeof(SiegeRun).GetMethod(key,Private).Invoke(_run,args);
        private static void Stat(object item,string key,object value)=>
            item.GetType().GetProperty(key,Private|BindingFlags.Public).SetValue(item,value);

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Isolate the player's profile.");
            var host=new GameObject("Preparation relics");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            _screen=host.AddComponent<SiegeScreen>();
            _canvas=host.GetComponentInChildren<Canvas>();
            _touch=UnityEngine.Application.isMobilePlatform ||
                System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
            Set("_desktop",!_touch);
            Set("_coach",false);
            Set("_music",false);
            Set("_sound",false);
            _screen.enabled=false;
            Call("Fit");
            _run=SiegeRun.CreateForProfile(1,Get<string>("_json"),null,new SiegeCodex(),difficulty:0)
                .EnableAdventures().EnableVeterans().EnableTactics();
            _run.Choose(_run.Offer[0]);
            _run.Reveal(-1);
            if (_run.AwaitingSummon) _run.ConfirmSummon();
            Assert.That(_run.Phase,Is.EqualTo("prepare"));
            ((List<SiegeUnit>)_run.Units).Clear();
            ((List<SiegeUnit>)_run.Participants).Clear();
            ((List<int>)_run.Relics).Clear();
            Set("_run",_run);
        }

        [TearDown]
        public void Cleanup()
        {
            if (_screen) Object.DestroyImmediate(_screen.gameObject);
        }

        private SiegeUnit Spawn(string key,double x,double y,int source=-1)
        {
            var u=(SiegeUnit)Sim("Spawn",key,source);
            Stat(u,"PosX",x);
            Stat(u,"PosY",y);
            return u;
        }

        private void Draw()
        {
            Call("CaptureUnlockBaseline");
            Call("Redraw");
            Canvas.ForceUpdateCanvases();
        }

        private Vector2 Local(float x,float y)
        {
            var p=(Vector2)Call("PreparationPoint",x,y);
            return new Vector2(p.x-800,450-p.y);
        }

        private Vector2 ScreenAt(float x,float y,float lift=0) => RectTransformUtility.WorldToScreenPoint(null,
            Get<RectTransform>("_root").TransformPoint(Local(x,y)+Vector2.up*lift));

        private GameObject Target(SiegeUnit unit)
        {
            var actor=Get<System.Collections.IDictionary>("_actorById")[unit.Id];
            return ((Image)actor.GetType().GetField("HitArea").GetValue(actor)).gameObject;
        }

        private PointerEventData Pointer(SiegeUnit unit)
        {
            var point=ScreenAt(unit.X,unit.Y,20);
            return new PointerEventData(EventSystem.current) { pointerId=_touch ? 0 : -1,
                button=PointerEventData.InputButton.Left,position=point,pressPosition=point,eligibleForClick=true };
        }

        private void Inspect(SiegeUnit unit)
        {
            var target=Target(unit);
            var e=Pointer(unit);
            if (_touch) ExecuteEvents.Execute(target,e,ExecuteEvents.pointerClickHandler);
            else
            {
                ExecuteEvents.Execute(target,e,ExecuteEvents.pointerEnterHandler);
                Call("ShowTip",e.position);
            }
            Canvas.ForceUpdateCanvases();
            Assert.That(Get<RectTransform>("_tip").gameObject.activeInHierarchy,Is.True);
        }

        private RectTransform[] Borders() => Get<List<RectTransform>>("_linkedFrames").ToArray();

        [TestCase("h9",33,"광풍 발톱","25%")]
        [TestCase("c9",34,"망자의 바늘","85%")]
        [TestCase("d9",36,"수정 갑옷","45%")]
        [TestCase("s9",35,"지옥불 눈동자","4배")]
        public void OnlyTheActiveTraitAndCompletedRedMoonAppear(string key,int trait,string title,string value)
        {
            var unit=Spawn(key,145,65);
            var enemy=Spawn("knight",342,66);
            Stat(unit,"Survived",28);
            var relics=(List<int>)_run.Relics;
            relics.AddRange(new[]{33,34,35,36});
            Draw();
            var icons=Get<Dictionary<int,RectTransform>>("_relicIcons");
            double attack=unit.Attack;
            Inspect(unit);
            var hint=Get<TMP_Text>("_hint");
            hint.ForceMeshUpdate();
            Assert.That(hint.text,Does.Contain(title).And.Contain(value));
            Assert.That(hint.text.Contains("적월"),Is.EqualTo(key=="h9"));
            Assert.That(hint.isTextOverflowing,Is.False);
            var tip=Get<RectTransform>("_tip");
            var box=Get<RectTransform>("_tipBox");
            float half=box.sizeDelta.y*box.localScale.y/2;
            Assert.That(tip.anchoredPosition.y-half,Is.GreaterThan(_touch ? -194 : -450+162*Get<float>("_uiScale")));
            Assert.That(tip.anchoredPosition.y+half,Is.LessThan(450-136*Get<float>("_uiScale")));
            Assert.That(hint.textInfo.lineCount,Is.EqualTo(hint.text.Split('\n').Length));
            var frames=Borders();
            Assert.That(frames.Length,Is.EqualTo(key=="h9" ? 2 : 1));
            Assert.That(frames.Select(f=>f.parent),Does.Contain(icons[trait]));
            foreach (var mark in frames) Assert.That(mark.GetComponent<Graphic>().raycastTarget,Is.False);
            Assert.That(unit.Attack,Is.EqualTo(attack));
            if (key=="h9" || key=="s9") Capture(key,_touch ? 844 : 1920,_touch ? 390 : 1080);
            Inspect(enemy);
            Assert.That(Borders(),Is.Empty);
            Assert.That(frames.All(f=>!f.gameObject.activeSelf),Is.True);
            Assert.That(hint.text,Does.Not.Contain(title));
            Inspect(unit);
            CollectionAssert.AreEquivalent(frames,Borders());
            Call("HideTip");
            Assert.That(Borders(),Is.Empty);
        }

        [Test]
        public void OneMoonRelicIsNotASetAndWrongClanDoesNotGlow()
        {
            ((List<int>)_run.Relics).Add(36);
            var unit=Spawn("h1",145,65);
            Spawn("knight",331,60);
            Draw();
            Inspect(unit);
            Assert.That(Borders(),Is.Empty);
            Assert.That(Get<TMP_Text>("_hint").text,Does.Not.Contain("적월").And.Not.Contain("수정 갑옷"));
        }

        [Test]
        public void SummonOriginFollowsHoldAndClearsOnCancelWithoutChangingTheRun()
        {
            ((List<int>)_run.Relics).AddRange(new[]{30,34});
            var unit=Spawn("c7",144,65,30);
            Spawn("knight",345,69);
            Draw();
            var target=Target(unit);
            var e=Pointer(unit);
            ExecuteEvents.Execute(target,e,ExecuteEvents.pointerDownHandler);
            var marks=Borders();
            Assert.That(marks.Length,Is.EqualTo(2));
            e.position=ScreenAt(180,91);
            e.delta=e.position-e.pressPosition;
            ExecuteEvents.Execute(target,e,ExecuteEvents.beginDragHandler);
            e.dragging=true;
            ExecuteEvents.Execute(target,e,ExecuteEvents.dragHandler);
            CollectionAssert.AreEquivalent(marks,Borders());
            e.position=ScreenAt(12,5);
            ExecuteEvents.Execute(target,e,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(target,e,ExecuteEvents.endDragHandler);
            Assert.That(Borders(),Is.Empty);
            Assert.That(unit.X,Is.EqualTo(144));
            Assert.That(_run.Phase,Is.EqualTo("prepare"));
            _run.Fight();
            Assert.That((string)Call("PrepareRelicLine",unit),Is.Empty);
        }

        private void Capture(string name,int w,int h)
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;

            var camera=new GameObject("Relic link capture").AddComponent<Camera>();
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
                int inset=_touch ? 32 : 0;
                Call("FitViewport",new Rect(inset,0,w-2*inset,h),new Vector2(w,h));
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                frame=new Texture2D(w,h,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,w,h),0,0);
                frame.Apply();
                File.WriteAllBytes(Path.Combine(UnityEngine.Application.dataPath,"../Logs",(_touch ? "TouchRelics33-" : "Relics33-")+name+".png"),frame.EncodeToPNG());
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
                Call("Fit");
                Canvas.ForceUpdateCanvases();
            }
        }
    }
}
