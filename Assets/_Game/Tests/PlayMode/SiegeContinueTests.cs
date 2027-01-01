using System;
using System.Collections;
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
using Object = UnityEngine.Object;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeContinueTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static bool Touch => UnityEngine.Application.isMobilePlatform ||
            Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private GameObject _host;
        private SiegeScreen _screen;
        private string _path;
        private Canvas _canvas;
        private SiegeRun Run => Get<SiegeRun>("_run");

        private void Set(string key,object value) => typeof(SiegeScreen).GetField(key, Private).SetValue(_screen,value);
        private T Get<T>(string key) => (T)typeof(SiegeScreen).GetField(key, Private).GetValue(_screen);
        private object Call(string method,params object[] args) => typeof(SiegeScreen).GetMethod(method, Private).Invoke(_screen,args);
        private Button Find(string name) => _canvas.GetComponentsInChildren<Button>().SingleOrDefault(b=>b.name==name);

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Isolate automatic saves.");
            _path=Path.Combine(UnityEngine.Application.temporaryCachePath,Guid.NewGuid()+".test-run");
            Create();
        }

        private void Create()
        {
            _host = new GameObject("Resume test");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen=_host.AddComponent<SiegeScreen>();
            _screen.enabled=false;
            _canvas=_host.GetComponentInChildren<Canvas>();
            Set("_desktop",!Touch);
            Set("_practiceDone",true);
            Set("_learned",true);
            Call("OpenProgress",_path);
            Call("Fit");
            Call("Redraw");
        }

        private void Tap(string name)
        {
            var b=Find(name);
            Assert.That(b,Is.Not.Null,name);
            Assert.That(b.IsInteractable(),Is.True,name);
            b.onClick.Invoke();
            Assert.That(Get<bool>("_screenRecovery"),Is.False);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_host);
            yield return null;
            foreach(string suffix in new[]{"",".bak",".tmp"}) File.Delete(_path+suffix);
        }

        private void Start()
        {
            Tap("게임 시작");
            Call("StartDifficulty",0);
            Assert.That(Run.Phase,Is.EqualTo("offer"));
            Call("ChooseOffer",Run.Offer[0]);
        }

        private void SaveTitle()
        {
            Tap("설정");
            Tap("저장하고 타이틀로");
            Assert.That(Run,Is.Null);
            Assert.That(File.Exists(_path),Is.True);
            Assert.That(Find("이어하기"),Is.Not.Null);
        }

        [Test]
        public void PartlyRevealedCardsSurvivePracticeAndCancelledReplacement()
        {
            Start();
            Call("Reveal",2);
            Call("Reveal",4);
            var bytes=Run.CaptureProgress();
            SaveTitle();
            Capture("Title");
            Tap("연습 전투");
            Assert.That(Run.IsPractice,Is.True);
            Call("OnApplicationPause",true);
            Call("ReturnToTitle");
            Tap("새 게임");
            Call("StartDifficulty",0);
            Assert.That(Run,Is.Null);
            Capture("Replace");
            Tap("취소");
            Call("CloseArchive");
            Tap("이어하기");
            Assert.That(Run.CaptureProgress(),Is.EqualTo(bytes));
            Assert.That(Run.Cards.Count(c=>c!=null),Is.EqualTo(2));
            Capture("Cards");
            SaveTitle();
            Tap("새 게임");
            Call("StartDifficulty",0);
            Tap("새로 시작");
            Assert.That(Run.Phase,Is.EqualTo("offer"));
            Assert.That(Get<SiegeHistory>("_history").Records,Is.Empty);
        }

        [UnityTest]
        public IEnumerator RelaunchRestoresUpgradeAndReservedBottleWithoutExtraDraw()
        {
            Start();
            Call("Reveal",-1);
            Call("EndSummon");
            Run.Upgrade(0);
            Call("PressBottle",0);
            Assert.That(Run.IsPotionReserved(0),Is.True);
            var bytes=Run.CaptureProgress();
            Call("OnApplicationPause",true);
            Assert.That(File.Exists(_path),Is.True);
            Object.Destroy(_host);
            yield return null;
            Create();
            Tap("이어하기");
            Assert.That(Run.CaptureProgress(),Is.EqualTo(bytes));
            Tap("설정");
            Capture("Settings");
            Tap("닫기");
            Call("BeginBattle");
            Assert.That(Run.PotionAt(0),Is.EqualTo(SiegePotion.None));
            Assert.That(Run.OpeningPotionAt(0),Is.EqualTo(SiegePotion.Guard));
            Assert.That(Run.EffectSecondsLeft(SiegePotion.Guard),Is.GreaterThan(0));
        }

        [Test]
        public void SavedCombatResumesPausedAtSameTickAndPotionCannotBeUsedTwice()
        {
            Start();
            Call("Reveal",-1);
            Call("EndSummon");
            Call("BeginBattle");
            Run.Tick(.47f);
            Call("PressBottle",0);
            Run.Tick(.91f);
            var before=Run;
            var remaining=Run.EffectSecondsLeft(SiegePotion.Guard);
            Assert.That(remaining,Is.GreaterThan(0));
            int[] counts=(int[])Get<int[]>("_honorRelics").Clone();
            SaveTitle();
            Tap("이어하기");
            Assert.That(Get<bool>("_paused"),Is.True);
            Assert.That(Run.BattleSteps,Is.EqualTo(before.BattleSteps));
            Assert.That(Run.BattleRemainder,Is.EqualTo(before.BattleRemainder));
            Assert.That(Run.EffectSecondsLeft(SiegePotion.Guard),Is.EqualTo(remaining));
            Assert.That(Run.PotionAt(0),Is.EqualTo(SiegePotion.None));
            Assert.That(Get<int[]>("_honorRelics"),Is.EqualTo(counts));
            Assert.That(Run.Units.Select(u=>(u.Id,u.Hp,u.X,u.Y)),Is.EqualTo(before.Units.Select(u=>(u.Id,u.Hp,u.X,u.Y))));
            Capture("Paused");
            SaveTitle();
            Tap("이어하기");
            Tap("전투 재개");
            Assert.That(Get<bool>("_paused"),Is.False);
            for (int i=0;i<500 && before.Phase=="battle";i++) { before.Tick(.1f); Run.Tick(.1f); }
            Assert.That(Run.Phase,Is.EqualTo(before.Phase).And.Not.EqualTo("battle"));
            Assert.That(Run.CaptureProgress(),Is.EqualTo(before.CaptureProgress()));
        }

        [Test]
        public void MobileForegroundReturnDoesNotChargeElapsedTimeOrReplayADrink()
        {
            Set("_desktop",false);
            Start();
            Call("Reveal",-1);
            Call("EndSummon");
            Call("BeginBattle");
            Call("PressBottle",0);
            Run.Tick(.23f);
            int step=Run.BattleSteps;
            double left=Run.EffectSecondsLeft(SiegePotion.Guard);
            Assert.That(left,Is.Positive);
            Call("OnApplicationPause",true);
            Call("OnApplicationPause",false);
            Call("Update");
            Assert.That(Get<bool>("_paused"),Is.True);
            Assert.That(Run.BattleSteps,Is.EqualTo(step));
            Assert.That(Run.EffectSecondsLeft(SiegePotion.Guard),Is.EqualTo(left));
            Tap("전투 재개");
            Assert.That(Get<bool>("_paused"),Is.False);
        }

        [Test]
        public void FinishedRunClearsPrimaryAndBackupEvenIfACardSaveWasQueued()
        {
            Start();
            Call("Reveal",-1);
            Call("EndSummon");
            Call("BeginBattle");
            typeof(SiegeRun).GetProperty("Phase").SetValue(Run,"lost");
            Call("Redraw");
            Call("Redraw");
            Assert.That(Get<SiegeHistory>("_history").Records,Has.Count.EqualTo(1));
            Call("ReturnToTitle");
            Assert.That(Find("이어하기"),Is.Null);
            Assert.That(File.Exists(_path),Is.False);
            Assert.That(File.Exists(_path+".bak"),Is.False);
        }

        [Test]
        public void OverlappingProfileTriggersDoNotDoubleWhenRestoredFromAnOlderSlot()
        {
            Start();
            Call("Reveal",-1);
            Call("EndSummon");
            int[] traits=(int[])typeof(SiegeRun).GetField("_traitCounts",Private).GetValue(Run);
            traits[0]=12;
            Call("CaptureCombatProgress");
            SaveTitle();
            var codex=Get<SiegeCodex>("_codex");
            Assert.That(codex.TraitTotal(0),Is.EqualTo(12));
            codex.AddTraits(0,2);
            Tap("이어하기");
            traits=(int[])typeof(SiegeRun).GetField("_traitCounts",Private).GetValue(Run);
            traits[0]=13;
            Call("CaptureCombatProgress");
            Assert.That(codex.TraitTotal(0),Is.EqualTo(14));
            traits[0]=15;
            Call("CaptureCombatProgress");
            Assert.That(codex.TraitTotal(0),Is.EqualTo(15));
        }

        private void Capture(string name)
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            int w=Touch ? 844 : 1920,h=Touch ? 390 : 1080;
            var camera=new GameObject("Resume preview").AddComponent<Camera>();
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
                File.WriteAllBytes(Path.Combine(UnityEngine.Application.dataPath,"../Logs",
                    (Touch ? "TouchResume-" : "Resume-")+name+".png"),frame.EncodeToPNG());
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
