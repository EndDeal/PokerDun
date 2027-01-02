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
    public sealed class SiegeLateCombatArtTests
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
            var host=new GameObject("Late combat art 33");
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
            Stat(u,"MaxHp",5000);
            Stat(u,"Hp",5000);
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
            var label=Get<TMP_Text>("_hint");
            label.ForceMeshUpdate();
            Assert.That(label.isTextOverflowing || label.isTextTruncated,Is.False,label.text);
            Assert.That(label.text,Does.Contain(unit.Ally ? "아군" : "적군"));
        }

        private void Cue(string kind,SiegeUnit from,SiegeUnit to,int amount=0)
        {
            // Script just the presentation events. These values never enter a saved run.
            var cue=typeof(SiegeCue).GetConstructors(Private).Single()
                .Invoke(new object[]{kind,from,to,amount,null,null});
            Call("ShowCue",cue);
        }

        private TMP_Text[] Numbers()=>Get<RectTransform>("_effects").GetComponentsInChildren<TMP_Text>()
            .Where(t=>t.name=="Damage" || t.name=="CriticalDamage").ToArray();

        [TestCase(45,1),TestCase(45,4),TestCase(50,1),TestCase(50,4)]
        public void HundredAlliesKeepCriticalHealCastAndInspectedFighterReadable(int wave,int speed)
        {
            Stat(_run,"Wave",wave);
            Set("_speed",speed);
            var selected=Spawn("h3",211,63);
            var healed=Spawn("s9",232,110);
            Stat(healed,"Hp",4000);
            var crowd=new SiegeUnit[98];
            string[] keys={"h1","c4","s1","d3","h2","d1","s5","c2"};
            for (int i=0;i<crowd.Length;i++) crowd[i]=Spawn(keys[i%keys.Length],48+11*(i%10),16+11*(i/10));
            var enemy=Spawn(wave==50 ? "king" : "guard",284,68);
            var mage=Spawn("mage",382,24);
            Call("Redraw");
            Set("_clock",1f);
            Set("_fxTime",1f);
            Call("Animate");
            Assert.That(Get<bool>("_denseFight"),Is.True);
            Assert.That(_run.Units.Count(u=>u.Ally && u.Hp>0),Is.EqualTo(100));
            int steps=_run.BattleSteps;
            int records=Get<SiegeHistory>("_history").Records.Count;
            float scale=Time.timeScale;
            Inspect(selected);

            // The first volley is simultaneous. Its cheap hits must not spend the
            // space reserved for the next critical, heal and enemy technique.
            foreach (var unit in crowd) Stat(unit,"Hp",4991);
            Call("Animate");
            Assert.That(Numbers().Length,Is.LessThanOrEqualTo(speed==4 ? 2 : 4));
            var sparks=Get<SiegeHitSparks>("_hitSparks");
            int Contacts()=>(int)typeof(SiegeHitSparks).GetField("_count",Private).GetValue(sparks);
            Assert.That(Contacts(),Is.EqualTo(speed==4 ? 6 : 12));
            Assert.That(sparks.raycastTarget,Is.False);

            Stat(mage,"Damage",27d);
            Sim("Strike",mage,selected);
            if (wave==50) Cue("cleave",enemy,selected);
            Cue("signature",healed,enemy);
            Cue("crit",healed,enemy,1288);
            Stat(enemy,"Hp",3712);
            Stat(healed,"Hp",4217);
            Call("Animate");
            Call("ShowTip",Vector2.zero);
            Canvas.ForceUpdateCanvases();
            var banner=Get<RectTransform>("_majorCue");
            var cast=Get<RectTransform>("_boltCast");
            Assert.That(banner.Find(wave==50 ? "EnemyTag" : "AllyTag"),Is.Not.Null);
            Assert.That(cast.Find("EnemyTag"),Is.Not.Null);
            Assert.That(Bounds(banner).Overlaps(Bounds(Get<RectTransform>("_tipBox"))),Is.False);
            var frame=Get<SiegeBattleFrame>("_battleFrame");
            Assert.That(frame.isActiveAndEnabled && HealthShown(selected) && HealthShown(healed),Is.True);
            Assert.That(ActorPart<Image>(selected,"HitArea").raycastTarget,Is.True);
            Assert.That(enemy.Hp,Is.EqualTo(3712));
            Assert.That(healed.Hp,Is.EqualTo(4217));
            Assert.That(Contacts(),Is.LessThanOrEqualTo(speed==4 ? 6 : 12));

            var numbers=Numbers();
            var values=numbers.Select(t=>t.text).ToArray();
            Assert.That(values,Does.Contain("-1288!"));
            Assert.That(values,Does.Contain("+217"));
            Assert.That(numbers.Length,Is.LessThanOrEqualTo(speed==4 ? 5 : 6));
            foreach (var label in numbers)
            {
                label.ForceMeshUpdate();
                Assert.That(label.raycastTarget || label.isTextOverflowing,Is.False,label.text);
                var box=Bounds(label.rectTransform);
                foreach (var other in numbers)
                    if (label!=other) Assert.That(box.Overlaps(Bounds(other.rectTransform)),Is.False,label.text+" / "+other.text);
                foreach (var item in new[]{banner,cast,frame.rectTransform,Get<RectTransform>("_tipBox")})
                    Assert.That(box.Overlaps(Bounds(item)),Is.False,label.text+" / "+item.name);
            }
            foreach (var flash in _canvas.GetComponentsInChildren<SiegeFlash>())
            {
                Assert.That(flash.raycastTarget,Is.False);
                typeof(SiegeFlash).GetField("_time",Private).SetValue(flash,.09f);
                flash.SetVerticesDirty();
            }
            Set("_fxTime",1.04f);
            Call("Animate");
            Capture(wave+"x"+speed);
            Call("HideTip");
            Assert.That(frame.gameObject.activeSelf,Is.False);
            Assert.That(_run.BattleSteps,Is.EqualTo(steps));
            Assert.That(Get<SiegeHistory>("_history").Records.Count,Is.EqualTo(records));
            Assert.That(Time.timeScale,Is.EqualTo(scale));
            Assert.That(Get<int>("_speed"),Is.EqualTo(speed));
            Call("ClearEffects");
            Assert.That(Numbers(),Is.Empty);
            Assert.That(sparks.gameObject.activeSelf,Is.False);
        }

        [Test]
        public void AFlankingHitReversesTheBodyAndSparksWithoutMovingTheHitArea()
        {
            Stat(_run,"Wave",50);
            Set("_speed",1);
            var caster=Spawn("s9",312,98);
            var victim=Spawn("king",236,53);
            Call("Redraw");
            var root=ActorPart<RectTransform>(victim,"Root");
            var anchor=root.anchoredPosition;
            var hit=ActorPart<Image>(victim,"HitArea");
            var bounds=Bounds(hit.rectTransform);
            Set("_fxTime",1f);
            Cue("crit",caster,victim,1800);
            Stat(victim,"Hp",3200);
            Call("Animate");
            var body=ActorPart<Image>(victim,"Figure").rectTransform;
            Assert.That(body.anchoredPosition.x,Is.LessThan(0));
            var sparks=Get<SiegeHitSparks>("_hitSparks");
            var hits=(System.Array)typeof(SiegeHitSparks).GetField("_hits",Private).GetValue(sparks);
            var contact=hits.GetValue(0);
            var direction=(Vector2)contact.GetType().GetField("Direction").GetValue(contact);
            Assert.That(direction.x,Is.LessThan(0));
            Assert.That(direction.y,Is.GreaterThan(0));
            Assert.That((float)contact.GetType().GetField("Side").GetValue(contact),Is.Positive);
            Assert.That(root.anchoredPosition,Is.EqualTo(anchor));
            Assert.That(Bounds(hit.rectTransform),Is.EqualTo(bounds));
            Assert.That(hit.raycastTarget,Is.True);
            Capture("Flank1x");
            Set("_fxTime",1.4f);
            Call("Animate");
            Assert.That(sparks.gameObject.activeSelf,Is.False);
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
                File.WriteAllBytes(Path.Combine(UnityEngine.Application.dataPath,"../Logs",(_touch ? "TouchLateCombat33-" : "LateCombat33-")+name+".png"),frame.EncodeToPNG());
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
