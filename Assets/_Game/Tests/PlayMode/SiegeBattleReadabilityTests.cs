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
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeBattleReadabilityTests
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
            var host=new GameObject("Battle readability 32");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            _screen=host.AddComponent<SiegeScreen>();
            _canvas=host.GetComponentInChildren<Canvas>();
            _touch=UnityEngine.Application.isMobilePlatform ||
                System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
            Set("_desktop",!_touch);
            Set("_coach",false);
            Set("_music",false);
            Set("_sound",false);
            Call("Fit");
            _run=SiegeRun.CreateForProfile(1,Get<string>("_json"),null,new SiegeCodex(),difficulty:0)
                .EnableAdventures().EnableVeterans().EnableTactics();
            _run.Choose(_run.Offer[0]);
            _run.Reveal(-1);
            if (_run.AwaitingSummon) _run.ConfirmSummon();
            Set("_battleStart",_run.Mana);
            _run.Fight();
            ((List<SiegeUnit>)_run.Units).Clear();
            ((List<SiegeUnit>)_run.Participants).Clear();
            Stat(_run,"Wave",50);
            Set("_run",_run);
        }

        [TearDown]
        public void Cleanup()
        {
            if (_screen) Object.DestroyImmediate(_screen.gameObject);
        }

        private SiegeUnit Spawn(string key,double x,double y)
        {
            var u=(SiegeUnit)Sim("Spawn",key,-1);
            Stat(u,"PosX",x);
            Stat(u,"PosY",y);
            return u;
        }

        private T ActorPart<T>(SiegeUnit unit,string part)
        {
            var actor=Get<System.Collections.IDictionary>("_actorById")[unit.Id];
            return (T)actor.GetType().GetField(part).GetValue(actor);
        }

        private bool HealthShown(SiegeUnit unit)
        {
            var track=ActorPart<CanvasGroup>(unit,"TrackFade");
            return track.gameObject.activeInHierarchy && track.alpha>.5f;
        }

        private RectTransform[] Notices()=>_canvas.GetComponentsInChildren<RectTransform>()
            .Where(r=>r.name=="RelicNotice").ToArray();

        private static Rect Bounds(RectTransform rect)
        {
            var p=new Vector3[4];
            rect.GetWorldCorners(p);
            return Rect.MinMaxRect(p[0].x,p[0].y,p[2].x,p[2].y);
        }

        private void Inspect(SiegeUnit unit)
        {
            var hit=ActorPart<Image>(unit,"HitArea");
            var pos=RectTransformUtility.WorldToScreenPoint(null,hit.transform.position);
            var ev=new PointerEventData(EventSystem.current){position=pos,button=PointerEventData.InputButton.Left};
            if (_touch) ExecuteEvents.Execute(hit.gameObject,ev,ExecuteEvents.pointerClickHandler);
            else
            {
                ExecuteEvents.Execute(hit.gameObject,ev,ExecuteEvents.pointerEnterHandler);
                Call("ShowTip",pos);
            }
            Canvas.ForceUpdateCanvases();
            var frame=Get<SiegeBattleFrame>("_battleFrame");
            Assert.That(frame && frame.isActiveAndEnabled && !frame.raycastTarget,Is.True,unit.Key);
            Assert.That(HealthShown(unit),Is.True);
            var foot=ActorPart<Vector2>(unit,"Point");
            Assert.That(frame.rectTransform.anchoredPosition.x,Is.EqualTo(foot.x-800).Within(.1f));
            var box=Bounds(Get<RectTransform>("_tipBox"));
            Assert.That(box.Contains(pos),Is.False,"Finger");
            Assert.That(box.Overlaps(Bounds(frame.rectTransform)),Is.False);
            foreach (var button in Get<RectTransform>("_actions").GetComponentsInChildren<Button>())
                Assert.That(box.Overlaps(Bounds((RectTransform)button.transform)),Is.False,button.name);
            foreach (var notice in Notices()) Assert.That(box.Overlaps(Bounds(notice)),Is.False,"Relic");
            var label=Get<TMP_Text>("_hint");
            label.ForceMeshUpdate();
            Assert.That(label.isTextOverflowing || label.isTextTruncated,Is.False,label.text);
            Assert.That(label.text,Does.Contain(unit.Ally ? "아군" : "적군"));
        }

        [TestCase(1,1),TestCase(1,4),TestCase(18,1),TestCase(18,4),TestCase(100,1),TestCase(100,4)]
        public void SelectionAndFinishTakePriorityAtEitherSpeed(int count,int speed)
        {
            Set("_speed",speed);
            var unit=Spawn("s9",224,70);
            Stat(unit,"MaxHp",5000);
            Stat(unit,"Hp",5000);
            Stat(unit,"Survived",30);
            string[] allies={"h3","s1","c5","d1","h1","s3","d2","c3"};
            for (int i=1;i<count;i++)
            {
                var friend=Spawn(allies[i%allies.Length],58+16*(i%10),16+11*(i/10));
                if (i%5==1) Stat(friend,"Hp",1);
            }
            var boss=Spawn("king",279,67);
            var guard=Spawn("guard",355,112);
            Call("Redraw");
            Assert.That(HealthShown(boss),Is.True);
            Assert.That(HealthShown(unit),Is.False);
            foreach (var ally in _run.Units.Where(u=>u.Ally))
                Assert.That(HealthShown(ally),Is.EqualTo(ally.Hp<ally.MaxHp),ally.Key);
            Call("EnqueueNotice",38);
            Call("EnqueueNotice",35);
            Call("PresentRelicNotices");
            Assert.That(Notices().Length,Is.EqualTo(2));
            Inspect(unit);
            var caption=Get<TMP_Text>("_hint").text;
            Assert.That(caption,Does.Contain("체력 비율이 가장 낮은 적").And.Contain("추가 피해"));
            Assert.That(caption.IndexOf("추가 피해"),Is.LessThan(caption.IndexOf("HP ")));
            if (speed==4) Capture("Inspect"+count);
            var frame=Get<SiegeBattleFrame>("_battleFrame");
            Inspect(guard);
            Assert.That(Get<SiegeBattleFrame>("_battleFrame"),Is.SameAs(frame));
            Assert.That(HealthShown(unit),Is.False);
            Assert.That(HealthShown(guard),Is.True);
            Call("HideTip");
            Assert.That(frame.gameObject.activeSelf,Is.False);

            int steps=_run.BattleSteps;
            float clock=Time.timeScale;
            Stat(boss,"Hp",1);
            Sim("Strike",unit,boss);
            Assert.That(boss.Hp,Is.LessThanOrEqualTo(0));
            Assert.That(Get<RectTransform>("_kingPlaque").gameObject.activeInHierarchy,Is.True);
            Assert.That(Notices(),Is.Empty);
            Call("EnqueueNotice",37);
            Call("EnqueueNotice",35);
            Set("_fxTime",.19f);
            Call("Animate");
            Call("AdvanceKingFinish");
            Call("PresentRelicNotices");
            Assert.That(Notices(),Is.Empty);
            Assert.That(Get<string>("_lastKingStrike"),Is.EqualTo("심연의 군주"));
            Capture("Finish"+count+"x"+speed);
            Set("_paused",true);
            Call("AdvanceEffects");
            Assert.That(Get<float>("_fxTime"),Is.EqualTo(.19f));
            Assert.That(Notices(),Is.Empty);
            Set("_paused",false);
            Set("_fxTime",1.15f);
            Call("AdvanceKingFinish");
            Call("PresentRelicNotices");
            Assert.That(Get<RectTransform>("_kingPlaque"),Is.Null);
            Assert.That(Notices().Length,Is.EqualTo(3));
            if (count==100 && speed==4) Capture("Resume");
            Assert.That(_run.BattleSteps,Is.EqualTo(steps));
            Assert.That(Get<int>("_speed"),Is.EqualTo(speed));
            Assert.That(Time.timeScale,Is.EqualTo(clock));
            Set("_fxTime",3.1f);
            Call("PresentRelicNotices");
            Assert.That(Notices(),Is.Empty);
        }

        [Test]
        public void FirstStrikeTextFitsAllTwelveIncludingThePausedLeftCorner()
        {
            string[] keys={"h7","h8","h9","c7","c8","c9","d7","d8","d9","s7","s8","s9"};
            for (int i=0;i<keys.Length;i++) Spawn(keys[i],44+60*(i%4),12+56*(i/4));
            Spawn("king",400,12);
            Set("_paused",true);
            Call("Redraw");
            foreach (var unit in _run.Units)
            {
                Inspect(unit);
                Assert.That(Bounds(Get<RectTransform>("_tipBox")).Overlaps(
                    Bounds((RectTransform)_canvas.GetComponentsInChildren<Button>().Single(b=>b.name=="기여도").transform)),Is.False);
                if (unit.Key=="d7") Capture("WardPaused");
            }
            Call("HideTip");
        }

        private void Capture(string name)
        {
            int w=_touch ? 844 : 1920,h=_touch ? 390 : 1080;
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;

            var camera=new GameObject("Battle capture").AddComponent<Camera>();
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
                File.WriteAllBytes(Path.Combine(UnityEngine.Application.dataPath,"../Logs",(_touch ? "TouchBattle32-" : "Battle32-")+name+".png"),frame.EncodeToPNG());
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
