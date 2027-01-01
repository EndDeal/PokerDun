using System.Collections;
using System.Collections.Generic;
using UnityEngine.TestTools;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeGroupPlacementTests
    {
        private const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
        private SiegeScreen _screen;
        private Canvas _canvas;
        private RectTransform _root;
        private SiegeRun _run;
        private SiegeUnit[] _army;
        private T Read<T>(string name) => (T)typeof(SiegeScreen).GetField(name,Private).GetValue(_screen);
        private void Set(string name,object value) => typeof(SiegeScreen).GetField(name,Private).SetValue(_screen,value);
        private object Invoke(string name,params object[] args) =>
            typeof(SiegeScreen).GetMethod(name,Private).Invoke(_screen,args);
        private List<int> Selected => Read<List<int>>("_selectedAllies");
        private SiegeFormationInput Area => _root.GetComponentsInChildren<SiegeFormationInput>()
            .SingleOrDefault(input=>input.name=="GroupSelectArea");

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Isolate the player profile in batch mode.");
            var host=new GameObject("Formation rectangle fixture");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            _screen=host.AddComponent<SiegeScreen>();
            _screen.enabled=false;
            Set("_coach",false);
            Set("_music",false);
            Set("_sound",false);
            _canvas=host.GetComponentInChildren<Canvas>();
            _root=Read<RectTransform>("_root");
        }

        [TearDown]
        public void Cleanup()
        {
            if (_screen) Object.DestroyImmediate(_screen.gameObject);
        }

        private void Prepare(bool desktop)
        {
            Set("_desktop",desktop);
            Invoke("Fit");
            // Easy seed 1 reaches round two with a wolf and two golems.
            _run=SiegeRun.CreateForProfile(1,Read<string>("_json"),null,new SiegeCodex(),difficulty:0)
                .EnableAdventures().EnableVeterans();
            _run.Choose(_run.Offer[0]);
            _run.Reveal(-1);
            _run.Fight();
            _run.Tick(120);
            Assert.That(_run.Wave,Is.EqualTo(2));
            if (_run.HasPendingEvent) Assert.That(_run.ResolveEvent(_run.EventChoices-1),Is.True);
            _run.Reveal(-1);
            if (_run.AwaitingSummon) _run.ConfirmSummon();
            Assert.That(_run.Phase,Is.EqualTo("prepare"));
            _army=_run.Units.Where(u=>u.Ally && u.Hp>0).ToArray();
            Assert.That(_army.Length,Is.EqualTo(3));
            Assert.That(_run.PlaceUnit(_army[0].Id,88,64),Is.True);
            Assert.That(_run.PlaceUnit(_army[1].Id,123,66),Is.True);
            Assert.That(_run.PlaceUnit(_army[2].Id,188,96),Is.True);
            Set("_run",_run);
            Invoke("CaptureUnlockBaseline");
            Invoke("Redraw");
            Canvas.ForceUpdateCanvases();
        }

        private Vector2 Field(float x,float y) => (Vector2)Invoke("PreparationPoint",x,y);
        private Vector2 ScreenAt(Vector2 point) => RectTransformUtility.WorldToScreenPoint(null,
            _root.TransformPoint(new Vector3(point.x-800,450-point.y)));
        private PointerEventData Press(Vector2 point,out GameObject target)
        {
            Canvas.ForceUpdateCanvases();
            var e=new PointerEventData(EventSystem.current)
            {
                pointerId=-1,button=PointerEventData.InputButton.Left,eligibleForClick=true,
                pressPosition=ScreenAt(point),position=ScreenAt(point)
            };
            var hits=new List<RaycastResult>();
            _canvas.GetComponent<GraphicRaycaster>().Raycast(e,hits);
            Assert.That(hits,Is.Not.Empty,"No hit at "+point);
            target=hits[0].gameObject;
            e.pointerCurrentRaycast=e.pointerPressRaycast=hits[0];
            e.pointerPress=e.rawPointerPress=target;
            e.pointerDrag=ExecuteEvents.GetEventHandler<IDragHandler>(target);
            ExecuteEvents.Execute(target,e,ExecuteEvents.pointerDownHandler);
            if (e.pointerDrag) ExecuteEvents.Execute(e.pointerDrag,e,ExecuteEvents.initializePotentialDrag);
            return e;
        }

        private void Drag(Vector2 start,Vector2 end,bool box,string capture=null)
        {
            var e=Press(start,out var hit);
            var target=e.pointerDrag;
            Assert.That(target && target.GetComponent<SiegeFormationInput>(),Is.True,"Unexpected press "+hit.name);
            Assert.That(target.name=="GroupSelectArea",Is.EqualTo(box),hit.name);
            e.position=ScreenAt(end);
            e.delta=e.position-e.pressPosition;
            ExecuteEvents.Execute(target,e,ExecuteEvents.beginDragHandler);
            e.dragging=true;
            ExecuteEvents.Execute(target,e,ExecuteEvents.dragHandler);
            if (capture!=null) Capture(capture);
            ExecuteEvents.Execute(hit,e,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(target,e,ExecuteEvents.endDragHandler);
            Canvas.ForceUpdateCanvases();
        }

        private void SelectPair(bool reverse=false,bool bodyOnly=false,string capture=null)
        {
            Assert.That(Area,Is.Not.Null);
            Vector2 a=Field(88,64)+new Vector2(-60,bodyOnly ? -19 : -68);
            Vector2 b=Field(123,66)+new Vector2(60,bodyOnly ? -8 : 21);
            Drag(reverse ? b : a,reverse ? a : b,true,capture);
            CollectionAssert.AreEquivalent(new[]{_army[0].Id,_army[1].Id},Selected);
        }

        private void MovePair(float x,float y,string capture=null) =>
            Drag(Field(_army[0].X,_army[0].Y)-Vector2.up*20,Field(x,y),false,capture);

        private static void At(SiegeUnit u,float x,float y)
        {
            Assert.That(u.X,Is.EqualTo(x).Within(.002f));
            Assert.That(u.Y,Is.EqualTo(y).Within(.002f));
        }

        [UnityTest]
        public IEnumerator DesktopBoxMovesBothByTheSameWorldDeltaAndPreservesTheThirdAlly()
        {
            Prepare(true);
            yield return null;
            SelectPair(capture:"Box");
            MovePair(117,99,"Moving");
            At(_army[0],117,99);
            At(_army[1],152,101);
            At(_army[2],188,96);
            var bytes=_run.CaptureProgress();
            Assert.That(SiegeRun.TryRestoreProgress(Read<string>("_json"),bytes,out var loaded),Is.True);
            CollectionAssert.AreEqual(bytes,loaded.CaptureProgress());
            foreach (var unit in _army)
                At(loaded.Units.Single(u=>u.Id==unit.Id),unit.X,unit.Y);
        }

        [UnityTest]
        public IEnumerator DesktopRejectsEveryMemberWhenOnlyTheOtherAllyIsBlockedOrOutOfBounds()
        {
            Prepare(true);
            yield return null;
            byte[] original=_run.CaptureProgress();
            // The anchor is legal both times. Its partner overlaps the third ally or crosses x=240.
            foreach (var target in new[]{new Vector2(153,94),new Vector2(219,90)})
            {
                SelectPair(reverse:true);
                Assert.That(_run.CanPlaceUnit(_army[0].Id,target.x,target.y),Is.True);
                MovePair(target.x,target.y);
                At(_army[0],88,64);
                At(_army[1],123,66);
                At(_army[2],188,96);
                CollectionAssert.AreEqual(original,_run.CaptureProgress());
            }
        }

        [UnityTest]
        public IEnumerator DesktopBodyIntersectionAndEmptyClickOrEscapeLeaveTheBoardAlone()
        {
            Prepare(true);
            yield return null;
            var original=_run.CaptureProgress();
            SelectPair(bodyOnly:true);
            var e=Press(Field(68,105),out var target);
            Assert.That(target.name,Is.EqualTo("GroupSelectArea"));
            ExecuteEvents.Execute(target,e,ExecuteEvents.pointerUpHandler);
            if (e.eligibleForClick) ExecuteEvents.Execute(target,e,ExecuteEvents.pointerClickHandler);
            Assert.That(Selected,Is.Empty,"Empty ground click");
            SelectPair();
            var settings=InputSystem.settings;
            var old=settings.backgroundBehavior;
            var input=settings.editorInputBehaviorInPlayMode;
            settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var previous=Keyboard.current;
            settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard=InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));
                InputSystem.Update();
                keyboard.MakeCurrent();
                Assert.That(keyboard.escapeKey.wasPressedThisFrame,Is.True);
                Invoke("Update");
                Assert.That(Selected,Is.Empty,"Escape");
                Assert.That(Read<bool>("_settings"),Is.False);
                CollectionAssert.AreEqual(original,_run.CaptureProgress());
            }
            finally
            {
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                InputSystem.Update();
                InputSystem.RemoveDevice(keyboard);
                if (previous!=null && previous.added) previous.MakeCurrent();
                settings.backgroundBehavior=old;
                settings.editorInputBehaviorInPlayMode=input;
            }
        }

        [UnityTest]
        public IEnumerator TouchHasOnlyTheThreeIndividualDragHandles()
        {
            Prepare(false);
            yield return null;
            Assert.That(Area,Is.Null);
            Assert.That(_root.GetComponentsInChildren<RectTransform>(true).Any(r=>
                r.gameObject.activeInHierarchy && r.name=="GroupSelectArea"),Is.False);
            Assert.That(_root.GetComponentsInChildren<SiegeFormationInput>().Length,Is.EqualTo(3));
            MovePair(117,99);
            At(_army[0],117,99);
            At(_army[1],123,66);
            At(_army[2],188,96);
        }

        private void Capture(string suffix)
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null || UnityEngine.Application.isMobilePlatform ||
                System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA")) return;
            const int w=1920,h=1080;
            var mode=_canvas.renderMode;
            var oldCamera=_canvas.worldCamera;
            float distance=_canvas.planeDistance;
            var active=RenderTexture.active;
            var camera=new GameObject("Group selection capture").AddComponent<Camera>();
            camera.enabled=false;
            var target=RenderTexture.GetTemporary(w,h,24);
            var frame=new Texture2D(w,h,TextureFormat.RGB24,false);
            try
            {
                camera.orthographic=true;
                camera.orthographicSize=h*.5f;
                camera.targetTexture=target;
                _canvas.renderMode=RenderMode.ScreenSpaceCamera;
                _canvas.worldCamera=camera;
                _canvas.planeDistance=1;
                Invoke("FitViewport",new Rect(0,0,w,h),new Vector2(w,h));
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                frame.ReadPixels(new Rect(0,0,w,h),0,0);
                frame.Apply();
                File.WriteAllBytes(Path.Combine(UnityEngine.Application.dataPath,"../Logs/GroupSelect28"+suffix+".png"),
                    frame.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=null;
                _canvas.renderMode=mode;
                _canvas.worldCamera=oldCamera;
                _canvas.planeDistance=distance;
                RenderTexture.active=active;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(frame);
                Invoke("Fit");
                Canvas.ForceUpdateCanvases();
            }
        }
    }
}
