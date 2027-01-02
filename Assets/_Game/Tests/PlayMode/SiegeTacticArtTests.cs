using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public abstract class SiegeFieldArtFixture
    {
        protected const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        protected SiegeScreen _screen;
        protected SiegeRun _run;
        protected Canvas _canvas;
        protected bool _touch;
        protected void Set(string key,object value)=>typeof(SiegeScreen).GetField(key,Private).SetValue(_screen,value);
        protected T Get<T>(string key)=>(T)typeof(SiegeScreen).GetField(key,Private).GetValue(_screen);
        protected object Call(string key,params object[] args)=>typeof(SiegeScreen).GetMethod(key,Private).Invoke(_screen,args);
        protected object Sim(string key,params object[] args)=>typeof(SiegeRun).GetMethod(key,Private).Invoke(_run,args);
        protected static void Stat(object item,string key,object value)=>
            item.GetType().GetProperty(key,Private|BindingFlags.Public).SetValue(item,value);

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Isolate the player's profile.");
            var host=new GameObject("Siege field art");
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
            Set("_run",_run);
        }

        [TearDown]
        public void Cleanup()
        {
            if (_screen) Object.DestroyImmediate(_screen.gameObject);
        }

        protected SiegeUnit Spawn(string key,double x,double y)
        {
            var u=(SiegeUnit)Sim("Spawn",key,-1);
            Stat(u,"PosX",x);
            Stat(u,"PosY",y);
            return u;
        }

        protected void Draw()
        {
            Call("CaptureUnlockBaseline");
            Call("Redraw");
            Canvas.ForceUpdateCanvases();
        }

        protected Vector2 Local(float x,float y)
        {
            var p=(Vector2)Call("PreparationPoint",x,y);
            return new Vector2(p.x-800,450-p.y);
        }

        protected Vector2 ScreenAt(float x,float y,float lift=0) => RectTransformUtility.WorldToScreenPoint(null,
            Get<RectTransform>("_root").TransformPoint(Local(x,y)+Vector2.up*lift));

        protected static T Glyph<T>(SiegeTacticGlyph glyph,string field) =>
            (T)typeof(SiegeTacticGlyph).GetField(field,Private).GetValue(glyph);

        protected void Capture(string name,int w,int h,string series="Tactic30")
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;

            var camera=new GameObject("Tactic capture").AddComponent<Camera>();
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
                File.WriteAllBytes(Path.Combine(UnityEngine.Application.dataPath,"../Logs",(_touch ? "Touch" : "")+series+"-"+name+".png"),frame.EncodeToPNG());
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

    public sealed class SiegeTacticArtTests : SiegeFieldArtFixture
    {
        private void CheckProjection(SiegeTactic plan)
        {
            var floor=Get<SiegeTacticGlyph>("_tacticGround");
            var marks=Get<SiegeTacticGlyph>("_tacticMarks");
            Assert.That(floor && floor.isActiveAndEnabled && marks && marks.isActiveAndEnabled,Is.True,plan.Key);
            Assert.That(floor.raycastTarget || marks.raycastTarget,Is.False);
            Assert.That(floor.transform.parent.GetSiblingIndex(),Is.LessThan(Get<RectTransform>("_field").GetSiblingIndex()));
            Assert.That(Glyph<string>(floor,"_key"),Is.EqualTo(plan.Key));
            Assert.That(Glyph<int>(floor,"_count"),Is.EqualTo(plan.Count));
            Assert.That(Glyph<float>(floor,"_radius"),Is.EqualTo(plan.Radius).Within(.01f));
            Assert.That(Glyph<SiegeTacticGlyph>(marks,"_ground"),Is.SameAs(floor));
            var spots=Glyph<Vector2[]>(floor,"_spots");
            for (int i=0;i<plan.Count;i++)
                Assert.That(Vector2.Distance(spots[i],Local(plan.TargetX(i),plan.TargetY(i))),Is.LessThan(.1f));
            var ghost=Get<Image>("_tacticGhost");
            Assert.That(ghost.raycastTarget,Is.False);
            Assert.That(ghost.enabled,Is.EqualTo(plan.Moves));
            if (!plan.Moves) return;
            Assert.That(ghost.sprite,Is.Not.Null);
            Assert.That(Vector2.Distance(ghost.rectTransform.anchoredPosition,Local(plan.EndX,plan.EndY)),Is.LessThan(.1f));
        }

        [TestCase("h7"),TestCase("h8"),TestCase("h9")]
        [TestCase("c7"),TestCase("c8"),TestCase("c9")]
        [TestCase("d7"),TestCase("d8"),TestCase("d9")]
        [TestCase("s7"),TestCase("s8"),TestCase("s9")]
        public void PressAndDragPreviewOnlyTheFirstStrikeMarks(string key)
        {
            var unit=Spawn(key,114,85);
            Spawn("h4",176,36);
            Spawn("d4",222,93);
            var hurt=Spawn("s3",126,43);
            Stat(hurt,"Hp",Mathf.Max(1,hurt.MaxHp/4));
            Spawn("c5",70,110);
            Spawn("knight",331,24);
            var front=Spawn("guard",324,66);
            Stat(front,"Hp",Mathf.Max(1,front.MaxHp/3));
            Spawn("knight",331,108);
            Spawn("mage",361,66);
            var back=Spawn("knight",398,66);
            Stat(back,"Hp",Mathf.Max(1,back.MaxHp*2/3));
            Draw();

            var actor=Get<System.Collections.IDictionary>("_actorById")[unit.Id];
            var target=((Image)actor.GetType().GetField("HitArea").GetValue(actor)).gameObject;
            var e=new PointerEventData(EventSystem.current)
            {
                pointerId=_touch ? 0 : -1,button=PointerEventData.InputButton.Left,
                eligibleForClick=true,position=ScreenAt(unit.X,unit.Y,20)
            };
            e.pressPosition=e.position;
            var plan=new SiegeTactic();
            Assert.That(_run.PreviewTactic(unit,unit.X,unit.Y,plan),Is.True);
            ExecuteEvents.Execute(target,e,ExecuteEvents.pointerDownHandler);
            CheckProjection(plan);
            var first=Get<SiegeTacticGlyph>("_tacticGround");
            e.position=ScreenAt(199,66);
            e.delta=e.position-e.pressPosition;
            ExecuteEvents.Execute(target,e,ExecuteEvents.beginDragHandler);
            e.dragging=true;
            ExecuteEvents.Execute(target,e,ExecuteEvents.dragHandler);
            Assert.That(_run.PreviewTactic(unit,199,66,plan),Is.True);
            Assert.That(plan.Count,Is.GreaterThan(0));
            Call("AdvanceTacticArt");
            Canvas.ForceUpdateCanvases();
            CheckProjection(plan);
            Assert.That(Get<SiegeTacticGlyph>("_tacticGround"),Is.SameAs(first));
            Capture(key,_touch ? 1280 : 1920,_touch ? 592 : 1080);

            e.position=ScreenAt(126,43);
            ExecuteEvents.Execute(target,e,ExecuteEvents.dragHandler);
            Assert.That(first.gameObject.activeInHierarchy,Is.False,"Occupied foot");
            e.position=ScreenAt(204,58);
            ExecuteEvents.Execute(target,e,ExecuteEvents.dragHandler);
            Assert.That(first.gameObject.activeInHierarchy,Is.True);
            e.position=ScreenAt(15,8);
            ExecuteEvents.Execute(target,e,ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(target,e,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(target,e,ExecuteEvents.endDragHandler);
            Assert.That(first.gameObject.activeInHierarchy,Is.False);
            Assert.That(Get<SiegeTacticGlyph>("_tacticMarks").gameObject.activeInHierarchy,Is.False);
            Assert.That(unit.X,Is.EqualTo(114));
            Assert.That(unit.Y,Is.EqualTo(85));
        }

        [TestCase("c9"),TestCase("d7")]
        public void EmptySupportAreaDoesNotInventAPatient(string key)
        {
            var unit=Spawn(key,100,66);
            Spawn("guard",324,66);
            Draw();
            var plan=new SiegeTactic();
            Assert.That(_run.PreviewTactic(unit,100,66,plan),Is.True);
            Assert.That(plan.Count,Is.Zero);
            Call("ShowTacticArt",plan);
            Canvas.ForceUpdateCanvases();
            CheckProjection(plan);
            Set("_paused",true);
            Call("AdvanceTacticArt");
            Assert.That(Get<RectTransform>("_tacticClip").gameObject.activeSelf,Is.False);
        }

        [Test]
        public void WholeArmyProjectsShiftedGroupOnceAndReusesBothMeshes()
        {
            var unit=Spawn("d9",50,16);
            for (int i=1;i<96;i++) Spawn("h1",50+15*(i%12),16+14*(i/12));
            Spawn("knight",324,66);
            Draw();
            var group=_run.Units.Where(u=>u.Ally).Select(u=>u.Id).Take(6).ToArray();
            var plan=new SiegeTactic();
            Assert.That(_run.PreviewTactic(unit,53,19,plan,group),Is.True);
            Assert.That(plan.Count,Is.EqualTo(96));
            Call("ShowTacticArt",plan);
            var floor=Get<SiegeTacticGlyph>("_tacticGround");
            var spots=Glyph<Vector2[]>(floor,"_spots");
            var marks=Get<SiegeTacticGlyph>("_tacticMarks");
            for (int i=0;i<24;i++)
            {
                Assert.That(_run.PreviewTactic(unit,50+i*.2f,16,plan,group),Is.True);
                Call("ShowTacticArt",plan);
                Call("AdvanceTacticArt");
            }
            Canvas.ForceUpdateCanvases();
            CheckProjection(plan);
            Assert.That(Get<SiegeTacticGlyph>("_tacticGround"),Is.SameAs(floor));
            Assert.That(Get<SiegeTacticGlyph>("_tacticMarks"),Is.SameAs(marks));
            Assert.That(Glyph<Vector2[]>(floor,"_spots"),Is.SameAs(spots));
            Capture("Crowd",_touch ? 1280 : 1920,_touch ? 592 : 1080);
            Call("HideTacticArt");
            Assert.That(marks.isActiveAndEnabled || floor.isActiveAndEnabled,Is.False);
        }
    }
}
