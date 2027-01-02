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
    public sealed class SiegeVictoryArtTests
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
            var host=new GameObject("Victory art 29");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            _screen=host.AddComponent<SiegeScreen>();
            _canvas=host.GetComponentInChildren<Canvas>();
            _touch=UnityEngine.Application.isMobilePlatform ||
                System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
            Set("_desktop",!_touch);
            Set("_coach",false);
            Set("_music",false);
            Set("_sound",false);
            Set("_speed",4);
            Call("Fit");
            // A fresh batch profile has only Easy unlocked. Winning Normal out of order
            // correctly awards nothing, so use the actual highest available difficulty.
            var profile=Get<SiegeCodex>("_codex");
            _run=SiegeRun.CreateForProfile(678,Get<string>("_json"),null,profile,difficulty:profile.HighestDifficulty);
            _run.Choose(_run.Offer[0]);
            _run.Reveal(-1);
            Set("_battleStart",_run.Mana);
            _run.Fight();
            ((List<SiegeUnit>)_run.Units).Clear();
            ((List<SiegeUnit>)_run.Participants).Clear();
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

        [TestCase(10)]
        [TestCase(20)]
        [TestCase(30)]
        [TestCase(40)]
        [TestCase(50)]
        public void KingDownUsesTheActualAttackerAndPausesOnlyTheEcho(int wave)
        {
            Stat(_run,"Wave",wave);
            var wolf=Spawn("h8",213,71);
            Spawn("h8",195,38);
            Spawn("c9",135,89);
            Spawn("s7",143,47);
            var boss=Spawn("king",256,70);
            Stat(boss,"Hp",1);
            Call("Redraw");
            Assert.That((bool)Call("BeginVictoryParade"),Is.False);
            float scale=Time.timeScale;
            int steps=_run.BattleSteps;
            Sim("Strike",wolf,boss);
            Assert.That(boss.Hp,Is.LessThanOrEqualTo(0));
            var root=Get<RectTransform>("_kingFinish");
            Assert.That(root,Is.Not.Null);
            var label=root.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="LastStrike");
            Assert.That(label.text,Does.Contain("폭풍 늑대"));
            Assert.That(root.GetComponentsInChildren<Graphic>().All(g=>!g.raycastTarget),Is.True);
            var attacker=Get<Image>("_attackerEcho");
            Assert.That(attacker.sprite.texture.name,Is.EqualTo("h8"));
            var actors=Get<System.Collections.IDictionary>("_actorById");
            var wolfActor=actors[wolf.Id];
            var wolfPoint=(Vector2)wolfActor.GetType().GetField("Point").GetValue(wolfActor);
            Assert.That(attacker.rectTransform.anchoredPosition.x,Is.EqualTo(wolfPoint.x-800).Within(.1f));
            Call("Animate");
            Set("_fxTime",.13f);
            Call("AdvanceKingFinish");
            var ghost=Get<Image>("_kingEcho");
            Assert.That(ghost.sprite.texture.name,Is.EqualTo(wave==50 ? "finalboss" : wave==30 ? "midboss" : "king"));
            Set("_paused",true);
            Call("AdvanceEffects");
            Assert.That(Get<float>("_fxTime"),Is.EqualTo(.13f));
            Set("_paused",false);
            Assert.That(_run.BattleSteps,Is.EqualTo(steps));
            Assert.That(Get<int>("_speed"),Is.EqualTo(4));
            Assert.That(Time.timeScale,Is.EqualTo(scale));
            Capture("King"+wave,_touch ? 1280 : 1920,_touch ? 592 : 1080);
            _run.Tick(.20f);
            Assert.That(_run.BattleSteps,Is.GreaterThan(steps));
            Set("_fxTime",1.2f);
            Call("AdvanceKingFinish");
            Assert.That(root.gameObject.activeSelf,Is.False);
        }

        [Test]
        public void PotionFinisherDoesNotCreditTheNearestAlly()
        {
            Stat(_run,"Wave",50);
            Spawn("s8",201,60);
            var boss=Spawn("king",240,62);
            Stat(boss,"Hp",1);
            Call("Redraw");
            Sim("DamageWithPotion",boss,.5d,"potionLightning");
            Assert.That(Get<string>("_lastKingStrike"),Is.EqualTo("번개 물약"));
            Assert.That(Get<int>("_lastKingAttackerId"),Is.EqualTo(-1));
            Assert.That(Get<Image>("_attackerEcho").sprite.texture.name,Is.EqualTo("PotionLightning"));
            Call("Animate");
            Set("_fxTime",.1f);
            Call("AdvanceKingFinish");
            Capture("Potion",_touch ? 844 : 1600,_touch ? 390 : 900);
        }

        [TestCase(1)]
        [TestCase(18)]
        [TestCase(100)]
        public void VictoryIsSettledBeforeTheExactSurvivingArmyCanBeSkipped(int count)
        {
            Stat(_run,"Wave",50);
            string[] keys={"h8","c7","s9","d2","h3","s7","d8","c8","d9","s3","h4","c5","h9","d3","s4","c2"};
            var ids=new List<string>();
            for(int i=0;i<count;i++)
            {
                var unit=Spawn(keys[i%keys.Length],49+19*(i%10),15+11*(i/10));
                ids.Add("Marcher"+unit.Id);
            }
            var casualty=Spawn("s6",197,57);
            Stat(casualty,"Hp",0);
            var king=Spawn("king",245,63);
            Stat(king,"Hp",1);
            Call("Redraw");
            Sim("Strike",_run.Units[0],king);
            Assert.That(Get<int>("_lastKingAttackerId"),Is.EqualTo(_run.Units[0].Id));
            _run.Tick(2);
            Assert.That(_run.Phase,Is.EqualTo("won"));
            Call("ClearEffects");
            if (count==18)
            {
                Set("_unlockRun",_run);
                Set("_unlockSettled",true);
                Get<List<int>>("_unlockIds").Add(45);
            }
            Call("Redraw");
            var history=Get<SiegeHistory>("_history");
            Assert.That(history.Records.Count,Is.EqualTo(1));
            Assert.That(history.Records[0].Survivors,Is.EqualTo(count));
            Assert.That(Get<bool>("_unlockedDifficulty"),Is.True);
            var overlay=Get<RectTransform>("_modal");
            var page=overlay.Find(count==18 ? "RelicUnlock" : "ResultHonors");
            Assert.That(page,Is.Not.Null);
            var hp=_run.Units.Select(u=>u.Hp).ToArray();
            int steps=_run.BattleSteps;
            Assert.That((bool)Call("BeginVictoryParade"),Is.True);
            var parade=Get<RectTransform>("_parade");
            Assert.That(page.gameObject.activeInHierarchy,Is.False);
            var shown=parade.GetComponentsInChildren<Image>().Where(i=>i.name.StartsWith("Marcher")).ToArray();
            Assert.That(shown.Select(i=>i.name),Is.EquivalentTo(ids));
            Assert.That(shown.All(i=>i.sprite && !i.raycastTarget),Is.True);
            var leader=shown.Single(i=>i.name==ids[0]).rectTransform;
            Assert.That(leader.anchoredPosition.x,Is.Zero);
            Assert.That(leader.anchoredPosition.y,Is.EqualTo(shown.Min(i=>i.rectTransform.anchoredPosition.y)));
            if (count==100)
            {
                Assert.That(shown[0].rectTransform.anchoredPosition.x,Is.LessThan(-600));
                Assert.That(shown[0].rectTransform.anchoredPosition.y,Is.GreaterThan(leader.anchoredPosition.y+280));
                // The two outermost figures in the rear rank are both broad ancient beasts.
                Assert.That(shown.Take(2).All(i=>i.sprite.texture.name=="h9"),Is.True);
                foreach (var body in shown)
                {
                    var rect=body.rectTransform;
                    Assert.That(Mathf.Abs(rect.anchoredPosition.x)+rect.sizeDelta.x/2,Is.LessThan(740));
                    Assert.That(rect.anchoredPosition.y,Is.GreaterThan(-316));
                }
            }
            Set("_paradeAge",.91f);
            Call("PoseParade");
            Capture("Army"+count,_touch ? 1280 : 1920,_touch ? 592 : 1080);
            foreach (var text in parade.GetComponentsInChildren<TMP_Text>())
                Assert.That(text.isTextOverflowing || text.isTextTruncated,Is.False,text.text);
            if (count==18)
            {
                var button=parade.GetComponentInChildren<SiegeButton>();
                var cursor=new PointerEventData(EventSystem.current)
                {
                    position=RectTransformUtility.WorldToScreenPoint(null,button.transform.position),
                    pointerId=_touch ? 0 : -1, eligibleForClick=true, button=PointerEventData.InputButton.Left
                };
                var hits=new List<RaycastResult>();
                _canvas.GetComponent<GraphicRaycaster>().Raycast(cursor,hits);
                Assert.That(hits[0].gameObject,Is.SameAs(button.gameObject));
                ExecuteEvents.Execute(button.gameObject,cursor,ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(button.gameObject,cursor,ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(button.gameObject,cursor,ExecuteEvents.pointerClickHandler);
                Assert.That(Get<int>("_unlockPage"),Is.Zero);
            }
            else if (count==100)
            {
                Set("_paradeAge",4.22f);
                Assert.That((bool)Call("AdvanceVictoryParade"),Is.True);
            }
            else Call("CloseVictoryParade");
            Assert.That(parade.gameObject.activeSelf,Is.False);
            Assert.That(page.gameObject.activeInHierarchy,Is.True);
            Assert.That((bool)Call("BeginVictoryParade"),Is.False);
            Assert.That(_run.BattleSteps,Is.EqualTo(steps));
            Assert.That(_run.Units.Select(u=>u.Hp),Is.EqualTo(hp));
            Assert.That(_run.Phase,Is.EqualTo("won"));
            Call("Redraw");
            Assert.That(history.Records.Count,Is.EqualTo(1));
            Assert.That(Get<RectTransform>("_parade"),Is.Null);
        }

        private void Capture(string name,int w,int h)
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;

            var camera=new GameObject("Victory capture").AddComponent<Camera>();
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
                if (Get<RectTransform>("_parade")) Call("PoseParade");
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                frame=new Texture2D(w,h,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,w,h),0,0);
                frame.Apply();
                File.WriteAllBytes(Path.Combine(UnityEngine.Application.dataPath,"../Logs",(_touch ? "TouchVictory29-" : "Victory29-")+name+".png"),frame.EncodeToPNG());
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
