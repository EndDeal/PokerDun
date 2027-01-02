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

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeVeteranBossScreenTests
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
            var host=new GameObject("Veteran boss tests");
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

        [UnityTest] public IEnumerator Fan() => Check(20,"부채꼴");
        [UnityTest] public IEnumerator Ambush() => Check(30,"후열 기습");
        [UnityTest] public IEnumerator Storm() => Check(40,"낙뢰");

        private void Refresh()
        {
            Call("Animate");
            Call("UpdateBossSign");
            Canvas.ForceUpdateCanvases();
        }

        [UnityTest] public IEnumerator LineDodge() => CheckDodge(10,40);
        [UnityTest] public IEnumerator FanDodge() => CheckDodge(20,70);
        [UnityTest] public IEnumerator RearDodge() => CheckDodge(30,75);
        [UnityTest] public IEnumerator StormDodge() => CheckDodge(40,80);

        private IEnumerator CheckDodge(int wave,int percent)
        {
            var run=SiegeRun.Create(678,Resources.Load<TextAsset>("SiegeBalance").text)
                .EnableAdventures().EnableVeterans().EnableTactics().EnablePercentOpenings();
            run.Choose(run.Offer[0]);
            typeof(SiegeRun).GetProperty("Wave").SetValue(run,wave);
            typeof(SiegeRun).GetMethod("BeginWave",Private).Invoke(run,null);
            run.Choose(-1);
            run.Reveal(-1);
            var first=run.Units.First(u=>u.Ally);
            // Use a free cell at the rear edge of the first storm circle.
            Assert.That(run.PlaceUnit(first.Id,70,68),Is.True);
            Assert.That(run.InOpeningAttack(first.X,first.Y),Is.True);
            Set("_run",run);
            Call("Redraw");
            Refresh();
            yield return null;
            var root=_canvas.transform.Find("SafeArea");
            var notice=root.Find("EliteNotice");
            var hint=notice.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="EliteDamageHint");
            var risk=notice.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="EliteRisk");
            Assert.That(hint.text,Does.Contain($"최대 체력의 {percent}%"));
            Assert.That(hint.isTextOverflowing,Is.False);
            Assert.That(risk.text,Does.Not.Contain("안전"));
            Capture($"Dodge35-{wave}-Risk");
            foreach (var u in run.Units.Where(u=>u.Ally && run.InOpeningAttack(u.X,u.Y)).ToArray())
            {
                bool placed=false;
                for (int x=48;x<=232 && !placed;x+=16)
                    if (!run.InOpeningAttack(x,14)) placed=run.PlaceUnit(u.Id,x,14);
                Assert.That(placed,Is.True);
            }
            Set("_formationDirty",true);
            Refresh();
            Assert.That(risk.text,Does.Contain("안전"));
            Set("_speed",wave is 30 or 40 ? 4 : 1);
            Set("_battleStart",run.Mana);
            run.Fight();
            Call("Redraw");
            run.Tick(.06f);
            Refresh();
            if (wave==30)
            {
                Assert.That(run.OpeningMissed,Is.False);
                Assert.That(root.Find("EliteImpact/OpeningDodge"),Is.Null);
                run.Tick(.96f);
                Refresh();
            }
            Assert.That(run.OpeningMissed,Is.True);
            Set("_fxTime",.24f);
            Refresh();
            var badge=root.Find("EliteImpact/OpeningDodge");
            Assert.That(badge.gameObject.activeInHierarchy,Is.True);
            Assert.That(badge.GetComponentsInChildren<TMP_Text>().Single(t=>t.text=="전원 회피!").isTextOverflowing,Is.False);
            Assert.That(badge.GetComponentsInChildren<Graphic>().Any(g=>g.raycastTarget),Is.False);
            Assert.That(root.Find("EliteStrike").gameObject.activeInHierarchy,Is.True);
            Capture($"Dodge35-{wave}-Clear");
            Set("_fxTime",1.1f);
            Refresh();
            Assert.That(badge.gameObject.activeInHierarchy,Is.False);
            Assert.That(root.Find("EliteStrike").gameObject.activeSelf,Is.False);
            Set("_openingSeenOnResume",true);
            Call("ResetEliteFloor");
            Refresh();
            Assert.That(root.Find("EliteImpact").gameObject.activeSelf,Is.False);
        }

        private IEnumerator Check(int wave,string title)
        {
            var run=SiegeRun.Create(678,Resources.Load<TextAsset>("SiegeBalance").text)
                .EnableAdventures().EnableVeterans();
            run.Choose(run.Offer[0]);
            // Isolate the display from campaign balance, retaining the actual layout and boss.
            typeof(SiegeRun).GetProperty("Wave").SetValue(run,wave);
            typeof(SiegeRun).GetMethod("BeginWave",Private).Invoke(run,null);
            run.Choose(-1);
            run.Reveal(-1);
            Assert.That(run.Phase,Is.EqualTo("prepare"));
            var first=run.Units.First(u=>u.Ally);
            Assert.That(run.PlaceUnit(first.Id,70,68),Is.True);
            Assert.That(run.InOpeningAttack(first.X,first.Y),Is.True);
            Set("_run",run);
            Call("Redraw");
            Refresh();
            yield return null;
            var safe=_canvas.transform.Find("SafeArea");
            var floor=safe.Find("EliteWarning");
            var notice=safe.Find("EliteNotice");
            Assert.That(floor.gameObject.activeInHierarchy,Is.True);
            Assert.That(floor.GetSiblingIndex(),Is.LessThan(safe.Find("Field").GetSiblingIndex()));
            Assert.That(floor.GetComponentsInChildren<Graphic>().Any(g=>g.raycastTarget),Is.False);
            var danger=notice.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="EliteRisk");
            int count=run.Units.Count(u=>u.Ally && run.InOpeningAttack(u.X,u.Y));
            string risk=wave==30 ? "표적" : "위험";
            Assert.That(danger.text,Does.Contain(title).And.Contain($"{risk} {count}마리"));
            if (wave==30)
                Assert.That(notice.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="EliteDamageHint").text,
                    Does.Contain("1.2초 뒤").And.Contain("시작 때"));
            var shape=floor.Find(wave==30 ? "EliteLane0" : "VeteranZone");
            Assert.That(shape.gameObject.activeInHierarchy,Is.True);
            Assert.That(floor.Find("EliteLane1").gameObject.activeSelf,Is.False);
            Capture(wave+"-Prepare");

            run.Fight();
            Call("Redraw");
            run.Tick(.14f);
            Set("_clock",.14f);
            Refresh();
            Set("_fxTime",.18f);
            Refresh();
            Assert.That(floor.gameObject.activeSelf,Is.False);
            Assert.That(notice.gameObject.activeSelf,Is.False);
            if (wave==30)
            {
                Assert.That(run.RearAmbush,Is.True);
                Assert.That(run.EliteStrikeState,Is.Zero);
                Assert.That(safe.Find("BossFloor").gameObject.activeInHierarchy,Is.True);
                var status=_canvas.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="CastState");
                Assert.That(status.text,Does.Contain(title).And.Contain($"{count}마리"));
                var floorMesh=safe.Find("BossFloor").GetComponent<SiegeDanger>();
                var marks=(System.Collections.Generic.List<Vector2>)typeof(SiegeDanger)
                    .GetField("_marks",Private).GetValue(floorMesh);
                Assert.That(marks.Count,Is.EqualTo(count));
                Assert.That(run.IsAmbushTarget(first),Is.True);
                var previous=marks.ToArray();
                run.Tick(.17f);
                Set("_clock",.31f);
                Refresh();
                Assert.That(marks.Count,Is.EqualTo(count));
                Assert.That(marks,Is.Not.EqualTo(previous));
            }
            else
            {
                Assert.That(run.LastBattle.DangerHits,Is.EqualTo(count));
                var hit=safe.Find("EliteStrike/VeteranZone");
                Assert.That(hit.gameObject.activeInHierarchy,Is.True);
                Assert.That(hit.GetComponent<Graphic>().raycastTarget,Is.False);
            }
            Capture(wave+"-Attack");
            float progress=run.BossProgress;
            int steps=run.BattleSteps;
            Set("_paused",true);
            _screen.enabled=true;
            yield return null;
            yield return null;
            _screen.enabled=false;
            Assert.That(run.BattleSteps,Is.EqualTo(steps));
            Assert.That(run.BossProgress,Is.EqualTo(progress));
            if (wave==30)
            {
                Set("_paused",false);
                run.Tick(.75f);
                Refresh();
                Assert.That(run.RearAmbush,Is.False);
                Assert.That(safe.Find("BossFloor").gameObject.activeSelf,Is.False);
            }
        }

        private void Capture(string stage)
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            int w=Touch ? 800 : 1920,h=Touch ? 360 : 1080;
            var camera=new GameObject("Veteran boss capture").AddComponent<Camera>();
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
                string folder=Path.Combine(UnityEngine.Application.dataPath,"../Logs/QA-20270101-Release28/02");
                Directory.CreateDirectory(folder);
                string device=Touch ? "Touch" : "PC";
                string path=stage.StartsWith("Dodge35-")
                    ? Path.Combine(UnityEngine.Application.dataPath,"../Logs",device+stage+".png")
                    : Path.Combine(folder,$"VeteranBoss-{device}-{stage}.png");
                File.WriteAllBytes(path,frame.EncodeToPNG());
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
