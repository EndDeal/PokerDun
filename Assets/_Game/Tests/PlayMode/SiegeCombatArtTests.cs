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
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeCombatArtTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private SiegeScreen _screen;
        private SiegeRun _run;
        private Canvas _canvas;
        private bool _touch;
        private void Set(string key,object value)=>typeof(SiegeScreen).GetField(key,Private).SetValue(_screen,value);
        private T Get<T>(string key)=>(T)typeof(SiegeScreen).GetField(key,Private).GetValue(_screen);
        private object Call(string key,params object[] args)=>typeof(SiegeScreen).GetMethod(key,Private).Invoke(_screen,args);
        private static void Stat(SiegeUnit u,string key,object value)=>
            typeof(SiegeUnit).GetProperty(key,Private|BindingFlags.Public).SetValue(u,value);
        private T Part<T>(SiegeUnit u,string key)
        {
            var actor=Get<IDictionary>("_actorById")[u.Id];
            return (T)actor.GetType().GetField(key).GetValue(actor);
        }

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Use an isolated profile.");
            var host=new GameObject("Combat art 28");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            _screen=host.AddComponent<SiegeScreen>();
            _canvas=host.GetComponentInChildren<Canvas>();
            _touch=UnityEngine.Application.isMobilePlatform ||
                System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
            Set("_desktop",!_touch);
            Set("_coach",false);
            Set("_music",false);
            Set("_sound",false);
            _run=SiegeRun.Create(678,Get<string>("_json"));
            _run.Choose(_run.Offer[0]);
            _run.Reveal(-1);
            Set("_battleStart",_run.Mana);
            _run.Fight();
            ((List<SiegeUnit>)_run.Units).Clear();
            Set("_run",_run);
            Call("Fit");
        }

        [TearDown]
        public void Cleanup()
        {
            if (_screen) Object.DestroyImmediate(_screen.gameObject);
        }

        private SiegeUnit Spawn(string key,double x,double y,int rounds=0)
        {
            var unit=(SiegeUnit)typeof(SiegeRun).GetMethod("Spawn",Private).Invoke(_run,new object[]{key,-1});
            Stat(unit,"PosX",x);
            Stat(unit,"PosY",y);
            Stat(unit,"MaxHp",5000);
            Stat(unit,"Hp",5000);
            if (rounds>0) Stat(unit,"Survived",rounds);
            return unit;
        }

        private void Pose(float time)
        {
            Set("_fxTime",time);
            Call("Animate");
            Canvas.ForceUpdateCanvases();
        }

        [Test]
        public void StrongHitHoldsOnlyTheBodyAndFinishesLeaveNoDeadTargets()
        {
            var ally=Spawn("h7",190,71,30);
            var foe=Spawn("guard",248,71);
            Call("Redraw");
            var body=Part<Image>(foe,"Figure");
            var root=Part<RectTransform>(foe,"Root");
            var track=Part<RectTransform>(foe,"Track");
            var hit=Part<Image>(foe,"HitArea");
            var anchor=root.anchoredPosition;
            var bar=track.anchoredPosition;
            float scale=Time.timeScale;
            Stat(foe,"Hp",3000);
            Pose(1);
            var sprite=body.sprite;
            var at=body.rectTransform.anchoredPosition;
            Stat(foe,"Swing",.11d);
            Set("_clock",.03f);
            Pose(1.03f);
            Assert.That(body.sprite,Is.SameAs(sprite));
            Assert.That(body.rectTransform.anchoredPosition,Is.EqualTo(at));
            Assert.That(root.anchoredPosition,Is.EqualTo(anchor));
            Assert.That(track.anchoredPosition,Is.EqualTo(bar));
            Assert.That(hit.raycastTarget && hit.isActiveAndEnabled,Is.True);
            Assert.That(foe.Hp,Is.EqualTo(3000));
            Assert.That(Get<float>("_clock"),Is.EqualTo(.03f));
            Assert.That(Time.timeScale,Is.EqualTo(scale));
            Capture("Brace",_touch ? 844 : 1600,_touch ? 390 : 900);
            Pose(1.09f);
            Assert.That(body.sprite,Is.SameAs(Part<Sprite[]>(foe,"Frames")[3]));
            Stat(foe,"Hp",0);
            Stat(ally,"Hp",0);
            Pose(1.2f);
            Pose(1.35f);
            var sparks=Get<SiegeHitSparks>("_hitSparks");
            Assert.That(root.gameObject.activeSelf || track.gameObject.activeSelf || hit.isActiveAndEnabled,Is.False);
            Assert.That(sparks.raycastTarget,Is.False);
            Assert.That(sparks.isActiveAndEnabled,Is.True);
            Capture("Finish",_touch ? 844 : 1600,_touch ? 390 : 900);
            Set("_paused",true);
            Call("AdvanceEffects");
            Assert.That(Get<float>("_fxTime"),Is.EqualTo(1.35f));
            Set("_paused",false);
            Pose(1.60f);
            Assert.That(sparks.gameObject.activeSelf,Is.False);
        }

        [Test]
        public void DecorationsFollowTheLivingAllyAndLeaveFootprintsAndFocusClear()
        {
            var team=new[]{Spawn("s7",72,61,9),Spawn("c8",124,61,10),
                Spawn("d7",183,61,20),Spawn("h9",224,61,30)};
            var foe=Spawn("guard",316,74,30);
            Call("Redraw");
            Pose(1);
            Assert.That(Part<RectTransform>(foe,"Root").GetComponentsInChildren<SiegeCombatTrim>()
                .Any(g=>g.name=="Survival"),Is.False);
            Assert.That(_canvas.GetComponentsInChildren<SiegeCombatTrim>().Count(g=>g.name=="Survival"),Is.EqualTo(3));
            for (int i=0;i<team.Length;i++)
            {
                var aura=Part<RectTransform>(team[i],"Aura");
                var trim=aura.Find("Survival");
                if (i==0) { Assert.That(trim,Is.Null); continue; }
                var mark=trim.GetComponent<SiegeCombatTrim>();
                Assert.That(mark.raycastTarget,Is.False);
                Assert.That(typeof(SiegeCombatTrim).GetField("_survival",Private).GetValue(mark),Is.EqualTo(i));
                Assert.That((string)Call("UnitTip",team[i]),Does.Contain(team[i].Survived+"라운드 생존"));
                Assert.That(Part<RectTransform>(team[i],"Track").sizeDelta,Is.EqualTo(new Vector2(44,8)));
            }
            Capture("Survivors",_touch ? 844 : 1920,_touch ? 390 : 1080);
            Set("_focus",0);
            Pose(1.1f);
            Assert.That(_canvas.GetComponentsInChildren<SiegeCombatTrim>().Any(g=>g.name=="Survival"),Is.False);
            Set("_focus",-1);
            Pose(1.2f);
            Assert.That(_canvas.GetComponentsInChildren<SiegeCombatTrim>().Count(g=>g.name=="Survival"),Is.EqualTo(3));
        }

        [Test]
        public void HundredAlliesShareBoundedEffectsAndKeepHealthAndSkillReadable()
        {
            var team=new SiegeUnit[100];
            string[] keys={"h7","s7","c8","d8","h4","c2","d3","s5","h3","d0"};
            for (int i=0;i<team.Length;i++)
                team[i]=Spawn(keys[i%10],46+21*(i%10),13+12*(i/10),10*(1+i%3));
            var target=Spawn("guard",276,74);
            Spawn("mage",325,56);
            Spawn("bomber",336,100);
            Call("Redraw");
            Set("_clock",1f);
            Pose(1);
            Assert.That(Get<bool>("_denseFight"),Is.True);
            var strike=typeof(SiegeRun).GetMethod("Strike",Private);
            for (int i=0;i<8;i++) strike.Invoke(_run,new object[]{team[10*i],target});
            foreach (var unit in team) Stat(unit,"Hp",4700);
            Pose(1.01f);
            var flashes=_canvas.GetComponentsInChildren<SiegeFlash>();
            Assert.That(flashes.Length,Is.EqualTo(1),"One signature at the same target");
            var label=_canvas.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="SignatureName");
            Assert.That(label.isTextOverflowing || label.raycastTarget,Is.False);
            Assert.That(_canvas.GetComponentsInChildren<SiegeCombatTrim>().Count(g=>g.name=="Survival"),Is.EqualTo(100));
            var tracks=team.Select(u=>Part<RectTransform>(u,"Track")).ToArray();
            for (int i=1;i<tracks.Length;i++)
                for (int j=0;j<i;j++)
                {
                    var gap=tracks[i].anchoredPosition-tracks[j].anchoredPosition;
                    Assert.That(Mathf.Abs(gap.x)>=44 || Mathf.Abs(gap.y)>=9,Is.True,"clipped HP");
                }
            Assert.That(Get<IList>("_numbers").Count,Is.LessThanOrEqualTo(6));
            var cue=Get<RectTransform>("_majorCue");
            // Reserve the full 17% pulse and upward travel between notices and the stage text.
            Assert.That(450-cue.anchoredPosition.y-16-36,Is.GreaterThan(751));
            Assert.That(800+cue.anchoredPosition.x+211,Is.LessThan(524));
            foreach(RectTransform number in Get<IList>("_floatingText"))
            {
                var d=number.anchoredPosition-cue.anchoredPosition;
                Assert.That(Mathf.Abs(d.x)>=212+number.sizeDelta.x*.59f || Mathf.Abs(d.y)>=110,Is.True);
            }
            typeof(SiegeFlash).GetField("_time",Private).SetValue(flashes[0],.10f);
            flashes[0].SetVerticesDirty();
            Pose(1.11f);
            Capture("Crowd100",_touch ? 1280 : 1920,_touch ? 592 : 1080);
        }

        private void Capture(string name,int w,int h)
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            Set("_refreshAt",0f);
            Call("Stats");

            var camera=new GameObject("Battle art capture").AddComponent<Camera>();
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
                File.WriteAllBytes(Path.Combine(UnityEngine.Application.dataPath,"../Logs",(_touch ? "TouchCombatArt28-" : "CombatArt28-")+name+".png"),frame.EncodeToPNG());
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
