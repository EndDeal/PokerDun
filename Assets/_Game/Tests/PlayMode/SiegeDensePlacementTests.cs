using System.Collections;
using System.Collections.Generic;
using UnityEngine.EventSystems;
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
    public sealed class SiegeDensePlacementTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static bool Touch=>UnityEngine.Application.isMobilePlatform ||
            System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private SiegeScreen _screen;
        private Canvas _canvas;

        private void Set(string field,object value)=>typeof(SiegeScreen).GetField(field,Private).SetValue(_screen,value);
        private void Call(string method,params object[] args)=>typeof(SiegeScreen).GetMethod(method,Private).Invoke(_screen,args);

        [UnitySetUp]
        public IEnumerator Create()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Requires the isolated batch profile.");
            var host=new GameObject("Dense placement tests");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            _screen=host.AddComponent<SiegeScreen>();
            _canvas=host.GetComponentInChildren<Canvas>();
            _screen.enabled=false;
            Set("_desktop",!Touch);
            Set("_coach",false);
            Set("_music",false);
            Set("_sound",false);
            Call("Fit");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_screen) Object.Destroy(_screen.gameObject);
            yield return null;
        }

        private T Read<T>(string name) => (T)typeof(SiegeScreen).GetField(name,Private).GetValue(_screen);
        private RectTransform Root => Read<RectTransform>("_root");
        private SiegeRun Run => Read<SiegeRun>("_run");
        private SiegeUnit Target => Read<SiegeUnit>("_riskTarget");
        private SiegeButton Find(string name) =>
            _canvas.GetComponentsInChildren<SiegeButton>().SingleOrDefault(b=>b.name==name);
        private Vector2 Field(float x,float y) =>
            (Vector2)typeof(SiegeScreen).GetMethod("PreparationPoint",Private).Invoke(_screen,new object[]{x,y});
        private Vector2 At(Vector2 point) => RectTransformUtility.WorldToScreenPoint(null,
            Root.TransformPoint(new Vector3(point.x-800,450-point.y)));

        private PointerEventData Down(Vector2 position,string name)
        {
            Canvas.ForceUpdateCanvases();
            var e=new PointerEventData(EventSystem.current)
            {
                pointerId=Touch ? 0 : -1, button=PointerEventData.InputButton.Left, eligibleForClick=true,
                pressPosition=position, position=position
            };
            var hits=new List<RaycastResult>();
            _canvas.GetComponent<GraphicRaycaster>().Raycast(e,hits);
            Assert.That(hits,Is.Not.Empty,$"{name} at {position}");
            e.pointerPressRaycast=e.pointerCurrentRaycast=hits[0];
            var hit=hits[0].gameObject;
            Assert.That(hit.name,Is.EqualTo(name),position.ToString());
            e.pointerPress=e.rawPointerPress=hit;
            e.pointerDrag=ExecuteEvents.GetEventHandler<IDragHandler>(hit);
            ExecuteEvents.Execute(hit,e,ExecuteEvents.pointerDownHandler);
            return e;
        }

        private void Tap(Vector2 position,string name)
        {
            var e=Down(position,name);
            ExecuteEvents.Execute(e.pointerPress,e,ExecuteEvents.pointerUpHandler);
            Assert.That(e.eligibleForClick,Is.True,name);
            ExecuteEvents.Execute(e.pointerPress,e,ExecuteEvents.pointerClickHandler);
        }

        private void Press(string name)
        {
            var button=Find(name);
            Assert.That(button,Is.Not.Null,name);
            Tap(RectTransformUtility.WorldToScreenPoint(null,button.transform.position),name);
        }

        private void Prepare(int wave)
        {
            var run=SiegeRun.CreateForProfile(678,Resources.Load<TextAsset>("SiegeBalance").text,null,null,difficulty:0)
                .EnableAdventures().EnableVeterans().EnableTactics();
            run.Choose(run.Offer[0]);
            typeof(SiegeRun).GetProperty("Wave").SetValue(run,wave);
            typeof(SiegeRun).GetMethod("BeginWave",Private).Invoke(run,null);
            run.Choose(-1);
            if (run.HasPendingEvent) run.ResolveEvent(run.EventChoices-1);
            run.Reveal(-1);
            if (run.AwaitingSummon) run.ConfirmSummon();
            Assert.That(run.Phase,Is.EqualTo("prepare"));
            var allies=run.Units.Where(u=>u.Ally).ToList();
            var spawn=typeof(SiegeRun).GetMethod("Spawn",Private);
            while (allies.Count<96) allies.Add((SiegeUnit)spawn.Invoke(run,new object[]{allies.Count<6 ? "h7" : "s2",-1}));
            for (int i=0;i<allies.Count;i++)
            {
                // The first six feet overlap on purpose. Tapping through the silhouettes is ambiguous.
                var unit=allies[i];
                typeof(SiegeUnit).GetProperty("PosX",Private).SetValue(unit,i<6 ? 76d+i : 144d+i%10*10);
                typeof(SiegeUnit).GetProperty("PosY",Private).SetValue(unit,i<6 ? 68d : 12d+i/10*12);
            }
            Set("_run",run);
            Call("CaptureUnlockBaseline");
            Call("Redraw");
            Call("Animate");
            Canvas.ForceUpdateCanvases();
        }

        [UnityTest] public IEnumerator Fan20() => Check(20);
        [UnityTest] public IEnumerator Storm40() => Check(40);
        [UnityTest] public IEnumerator Volley45() => Check(45);

        [UnityTest]
        public IEnumerator DesktopBoxUndoesEveryPinAndOnlyShowsACheckOnSafeGround()
        {
            Set("_desktop",true);
            Call("Fit");
            Prepare(45);
            yield return null;
            yield return new WaitForSecondsRealtime(.25f);
            var feet=Run.Units.Select(u=>(u.Id,u.X,u.Y)).ToArray();
            var box=Down(At(Field(50,40)),"GroupSelectArea");
            box.position=At(Field(120,80));
            ExecuteEvents.Execute(box.pointerDrag,box,ExecuteEvents.beginDragHandler);
            ExecuteEvents.Execute(box.pointerDrag,box,ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(box.pointerPress,box,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(box.pointerDrag,box,ExecuteEvents.endDragHandler);
            Assert.That(Read<List<int>>("_selectedAllies").Count,Is.EqualTo(6));
            var e=Down(At(Field(76,68)-Vector2.up*20),"UnitInfo");
            e.position=At(Field(76,113));
            ExecuteEvents.Execute(e.pointerDrag,e,ExecuteEvents.beginDragHandler);
            ExecuteEvents.Execute(e.pointerDrag,e,ExecuteEvents.dragHandler);
            Assert.That(Read<RectTransform>("_groupTools").Find("GroupLandingCheck"),Is.Null);
            var foot=Read<Image>("_dropShadow").rectTransform;
            Assert.That(foot.Find("FootMarker").GetComponent<Graphic>().isActiveAndEnabled,Is.True);
            Assert.That(foot.Find("FootMarker").GetComponent<RectTransform>().anchoredPosition,Is.EqualTo(Vector2.zero));
            Assert.That(Read<TextMeshProUGUI>("_groupHelp").gameObject.activeInHierarchy,Is.False);
            ExecuteEvents.Execute(e.pointerPress,e,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(e.pointerDrag,e,ExecuteEvents.endDragHandler);
            Assert.That(Run.Units.Count(u=>Run.IsPlaced(u.Id)),Is.EqualTo(6));
            Assert.That(Find("위험 아군 선택"),Is.Null);
            // The newly shown button must be the top hit on its first rendered frame.
            yield return null;
            Press("되돌리기");
            Assert.That(Run.HasPlacements,Is.False);
            Assert.That(Run.Units.Select(u=>(u.Id,u.X,u.Y)),Is.EqualTo(feet));
            Assert.That(Find("위험 아군 선택"),Is.Not.Null);
            Assert.That(Find("되돌리기"),Is.Null);
        }

        private IEnumerator Check(int wave)
        {
            Prepare(wave);
            yield return null;
            yield return new WaitForSecondsRealtime(.25f);
            var threatened=Run.Units.Where(Run.ThreatensAlly).ToArray();
            var risk=Root.Find("EliteNotice").GetComponentsInChildren<TMP_Text>().Single(x=>x.name=="EliteRisk");
            Assert.That(threatened.Length,Is.GreaterThanOrEqualTo(6));
            Assert.That(risk.text,Does.Contain($"위험 {threatened.Length}마리"));
            Assert.That(Find("되돌리기"),Is.Null);
            const string next="위험 아군 선택", area="RiskDestination";
            Press(next);
            Assert.That(Target,Is.SameAs(threatened[0]));
            Press(next);
            var selected=threatened[1];
            Assert.That(Target,Is.SameAs(selected));
            Assert.That(Run.HasPlacements,Is.False);
            Assert.That(Read<Image>("_riskDestination").raycastTarget,Is.True);
            Assert.That(Read<TextMeshProUGUI>("_riskInstructions").text,
                Does.Contain("빈 곳을 누르세요").And.Not.Contain("#"));
            yield return null;
            var cancelled=Down(At(Field(48,116)),area);
            cancelled.eligibleForClick=false;
            ExecuteEvents.Execute(cancelled.pointerPress,cancelled,ExecuteEvents.pointerUpHandler);
            Assert.That(Run.HasPlacements,Is.False);
            Assert.That(Target,Is.SameAs(selected));
            Press("선택 해제");
            Assert.That(Target,Is.Null);
            Assert.That(Read<Image>("_riskDestination").raycastTarget,Is.False);
            Press(next);
            selected=threatened[2];
            Assert.That(Target,Is.SameAs(selected));
            Tap(At(Field(77,68)),area);
            Assert.That(Target,Is.SameAs(selected));
            Assert.That(Read<TextMeshProUGUI>("_riskInstructions").text,
                Does.Contain("다른 빈 곳").And.Not.Contain("#"));
            Assert.That(Run.HasPlacements,Is.False);
            var old=(selected.X,selected.Y);
            Tap(At(Field(48,116)),area);
            Assert.That(Target,Is.Null);
            Assert.That(Run.IsPlaced(selected.Id),Is.True);
            Assert.That(selected.X,Is.EqualTo(48).Within(.002f));
            Assert.That(selected.Y,Is.EqualTo(116).Within(.002f));
            Assert.That(risk.text,Does.Contain($"위험 {threatened.Length-1}마리"));
            Assert.That(Run.Units.Count(u=>Run.IsPlaced(u.Id)),Is.EqualTo(1));
            yield return null;
            Capture(wave+"-Moved");
            // Switching back from a render texture rebuilds overlay draw order.
            yield return null;
            Press("되돌리기");
            Assert.That((selected.X,selected.Y),Is.EqualTo(old));
            Assert.That(Run.HasPlacements,Is.False);
            Assert.That(Find("되돌리기"),Is.Null);
            Assert.That(risk.text,Does.Contain($"위험 {threatened.Length}마리"));
            yield return null;
            var caster=threatened.First(u=>u.Key=="h7");
            foreach (var unit in threatened)
            {
                Press(next);
                Assert.That(Target,Is.SameAs(unit));
                if (unit==caster) break;
            }
            Assert.That(Read<RectTransform>("_tacticClip").gameObject.activeSelf,Is.True);
            Assert.That(Read<RectTransform>("_riskFoot").gameObject.activeInHierarchy,Is.True);
            yield return null;
            Capture(wave+"-Selected");
            yield return null;
            var e=Down(At(Field(76,68)),area);
            e.position=At(Field(52,116));
            ExecuteEvents.Execute(e.pointerDrag,e,ExecuteEvents.beginDragHandler);
            e.dragging=true;
            ExecuteEvents.Execute(e.pointerDrag,e,ExecuteEvents.dragHandler);
            Assert.That(Read<int>("_picked"),Is.EqualTo(caster.Id));
            ExecuteEvents.Execute(e.pointerPress,e,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(e.pointerDrag,e,ExecuteEvents.endDragHandler);
            Assert.That(Run.IsPlaced(caster.Id),Is.True);
            Assert.That(Read<RectTransform>("_tacticClip").gameObject.activeSelf,Is.False);
            Press(next);
            Call("HandleBack");
            Assert.That(Target,Is.Null);
            Run.Fight();
            Call("Redraw");
            Assert.That(Find(next),Is.Null);
            Assert.That(Find("되돌리기"),Is.Null);
            Assert.That(Run.CanUndoFormation,Is.False);
        }

        private void Capture(string stage)
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            int w=Touch ? 800 : 1920,h=Touch ? 360 : 1080;
            var camera=new GameObject("Dense placement capture").AddComponent<Camera>();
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
                Call("FitViewport",new Rect(0,0,w,h),new Vector2(w,h));
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                frame=new Texture2D(w,h,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,w,h),0,0);
                frame.Apply();
                string folder=Path.Combine(UnityEngine.Application.dataPath,"../Logs/QA-20270102-Release32/02");
                Directory.CreateDirectory(folder);
                string device=Touch ? "Touch" : "PC";
                File.WriteAllBytes(Path.Combine(folder,$"Dense-{device}-{stage}.png"),frame.EncodeToPNG());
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
