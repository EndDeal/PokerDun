using System.Collections;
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
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegePlacementArtTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private SiegeScreen _screen;
        private RectTransform _root;
        private Canvas _canvas;
        private bool _touch;

        private void Set(string name,object value) => typeof(SiegeScreen).GetField(name,Private).SetValue(_screen,value);
        private T Read<T>(string name) => (T)typeof(SiegeScreen).GetField(name,Private).GetValue(_screen);
        private object Call(string name,params object[] args) => typeof(SiegeScreen).GetMethod(name,Private).Invoke(_screen,args);

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Isolate automatic saves.");
            var host=new GameObject("Placement art");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            _screen=host.AddComponent<SiegeScreen>();
            _screen.enabled=false;
            _touch=UnityEngine.Application.isMobilePlatform || System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
            Set("_desktop",!_touch);
            Set("_coach",false);
            Call("Fit");
            _root=Read<RectTransform>("_root");
            _canvas=host.GetComponentInChildren<Canvas>();
            Set("_sound",false);
            Set("_music",false);
        }

        [TearDown]
        public void Cleanup()
        {
            if (_screen) Object.DestroyImmediate(_screen.gameObject);
        }

        // Recreate the original 96 allies without reading any local save.
        private SiegeRun Deployment()
        {
            const int target=45;
            var picks= new[]{20,13,4,0,15,35,1,38,21,43,31,23,57,17};
            const int seed=611786475;
            var run=SiegeRun.CreateForProfile(seed,Read<string>("_json"),null,new SiegeCodex(),difficulty:0);
            run.Choose(picks[0]);
            for (int wave=1;wave<=target;wave++)
            {
                if (run.EliteReward) run.Choose(picks[run.Relics.Count]);
                Assert.That(run.Wave,Is.EqualTo(wave));
                if (run.IsMarket)
                {
                    int id=picks[run.Relics.Count];
                    if (!run.Offer.Contains(id)) Assert.That(run.TryReroll(),Is.True);
                    Assert.That(run.BuyRelic(id),Is.True,"Shop "+wave);
                    run.Choose(-1);
                }
                run.Reveal(-1);
                var army=run.Units.Where(u=>u.Ally).ToArray();
                if (army.Sum(u=>u.MaxHp-u.Hp)>40 && run.Mana>=run.HealCost) run.Heal();
                int clan=army.GroupBy(u=>u.Clan).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key).First().Key;
                if (run.Mana>=run.UpgradeCost(clan)+(wave%5==4 ? 70 : 0)) run.Upgrade(clan);
                if (wave==target) break;
                run.Fight();
                run.Tick(120);
                if (run.Phase=="prepare") { run.Fight(); run.Tick(120); }
            }
            Assert.That(run.VolleyActive,Is.True);
            Set("_run",run);
            Call("CaptureUnlockBaseline");
            Call("Redraw");
            Canvas.ForceUpdateCanvases();
            return run;
        }

        private Vector2 ScreenPoint(float x,float y,float lift=0)
        {
            var p=(Vector2)Call("PreparationPoint",x,y);
            return RectTransformUtility.WorldToScreenPoint(null,_root.TransformPoint(new Vector3(p.x-800,450-p.y+lift)));
        }


        [UnityTest]
        public IEnumerator TwoMatchingImpsKeepDistinctOriginsAndThreeLandingStates()
        {
            var run=Deployment();
            yield return null;
            var floor=_root.Find("PlacementFloor");
            var pointer=new PointerEventData(EventSystem.current)
                { pointerId=_touch ? 0 : -1, button=PointerEventData.InputButton.Left };
            Assert.That(run.Units.Count(u=>u.Ally && u.Hp>0),Is.EqualTo(96));
            Assert.That(Read<int>("_eliteCount"),Is.EqualTo(19));
            GameObject target=null;
            Vector2 original=default;
            void Begin(int id,string key="s1")
            {
                var unit=run.Units.Single(u=>u.Id==id);
                Assert.That(unit.Key,Is.EqualTo(key));
                var actor=Read<IDictionary>("_actorById")[id];
                target=((Image)actor.GetType().GetField("HitArea").GetValue(actor)).gameObject;
                pointer.position=pointer.pressPosition=ScreenPoint(unit.X,unit.Y,20);
                ExecuteEvents.Execute(target,pointer,ExecuteEvents.beginDragHandler);
                Assert.That(Read<int>("_picked"),Is.EqualTo(id));
                var foot=(Vector2)Call("PreparationPoint",unit.X,unit.Y);
                original=new Vector2(foot.x-800,450-foot.y);
            }
            void Preview(float x,float y,string word,int risk)
            {
                pointer.position=ScreenPoint(x,y);
                ExecuteEvents.Execute(target,pointer,ExecuteEvents.dragHandler);
                Assert.That(Read<int>("_eliteCount"),Is.EqualTo(risk));
                var origin=(RectTransform)floor.Find("PlacementOrigin");
                var hint=(RectTransform)floor.Find("PlacementHint");
                Assert.That(origin.gameObject.activeInHierarchy && hint.gameObject.activeInHierarchy,Is.True);
                Assert.That(Vector2.Distance(original,origin.anchoredPosition),Is.LessThan(.1f));
                var gap=hint.anchoredPosition-original;
                Assert.That(Mathf.Abs(gap.x)>=139 || Mathf.Abs(gap.y)>=70,Is.True,"Origin under landing label");
                Assert.That(hint.Find("LandingState").GetComponent<TMP_Text>().text,Is.EqualTo(word));
                Assert.That(hint.GetComponentsInChildren<Graphic>().Any(g=>g.raycastTarget),Is.False);
                Assert.That(origin.GetComponent<Graphic>().raycastTarget,Is.False);
                Assert.That(450-hint.anchoredPosition.y,Is.InRange(230f,_touch ? 596f : 668f));
                Assert.That(Read<TextMeshProUGUI>("_eliteDamageHint").gameObject.activeInHierarchy,Is.True);
            }

            Begin(84);
            Preview(170,49,"첫 사격 회피",18);
            var pooled=floor.Find("PlacementHint");
            yield return Capture("Safe");
            Preview(134,76,"피격 위험",19);
            yield return Capture("Risk");
            Preview(79,65,"배치 불가",19);
            yield return Capture("Blocked");
            ExecuteEvents.Execute(target,pointer,ExecuteEvents.endDragHandler);
            Assert.That(run.HasPlacements,Is.False);
            Assert.That(pooled.gameObject.activeSelf,Is.False);
            var prior=original;
            Begin(594);
            Assert.That(Vector2.Distance(prior,original),Is.GreaterThan(20));
            Preview(170,49,"첫 사격 회피",18);
            Assert.That(floor.Find("PlacementHint"),Is.SameAs(pooled));
            Call("CloseFormation");
            Assert.That(floor.Find("PlacementOrigin").gameObject.activeSelf,Is.False);
            Assert.That(pooled.gameObject.activeSelf,Is.False);
            Assert.That(Read<int>("_eliteCount"),Is.EqualTo(19));
            Assert.That(run.HasPlacements,Is.False);

            // Upper-left corner clamps a side label back towards the starting foot.
            Begin(35,"s3");
            Preview(45,11,"첫 사격 회피",19);
            Call("CloseFormation");
            Assert.That(run.HasPlacements,Is.False);
        }

        private void Present(SiegeRun run)
        {
            Set("_run",run);
            Call("Redraw");
            Call("Reveal",-1);
            Assert.That(run.Phase,Is.EqualTo("prepare"));
            Set("_summonAt",Time.unscaledTime-.64f);
            Call("AdvanceSummon");
        }

        [UnityTest]
        public IEnumerator RoyalCaptionSharesTheSealAndExpiresWithIt()
        {
            var book=new SiegeCodex();
            book.DiscoverRelic(28);
            var run=SiegeRun.CreateForProfile(902,Read<string>("_json"),null,book,61);
            run.Choose(28);
            run.Reveal(-1);
            run.Fight();
            run.Tick(120);
            Present(run);
            Assert.That(run.Rank,Is.EqualTo(9));
            var seal=_root.Find("Arrival/Conjure");
            var title=seal.Find("RoyalSealTitle");
            Assert.That(title,Is.Not.Null);
            Assert.That(seal.GetComponent<CanvasGroup>().alpha,Is.GreaterThan(.9f));
            Assert.That(title.Find("RoyalSealRank").GetComponent<TMP_Text>().text,Is.EqualTo("로열 플러시"));
            Assert.That(title.GetComponentsInChildren<Graphic>().Any(g=>g.raycastTarget),Is.False);
            yield return Capture("Royal");
            Set("_summonAt",Time.unscaledTime-5);
            Call("AdvanceSummon");
            Assert.That(title.gameObject.activeInHierarchy,Is.False);
            Assert.That(run.Phase,Is.EqualTo("prepare"));
        }

        [UnityTest]
        public IEnumerator OrdinarySummonKeepsTheOriginalStage()
        {
            var run=SiegeRun.Create(5,Read<string>("_json"));
            run.Choose(13);
            Present(run);
            Assert.That(run.Rank,Is.Not.EqualTo(9));
            Assert.That(_root.Find("Arrival/Conjure/RoyalSealTitle"),Is.Null);
            yield return null;
        }

        private IEnumerator Capture(string stage)
        {
            int w=_touch ? 800 : 1920,h=_touch ? 360 : 1080,inset=_touch ? 32 : 0;
            var mode=_canvas.renderMode;
            var oldCamera=_canvas.worldCamera;
            var distance=_canvas.planeDistance;
            var active=RenderTexture.active;
            Camera camera=null;
            RenderTexture target=null;
            Texture2D frame=null;
            try
            {
                if (SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
                {
                    camera=new GameObject("Placement capture").AddComponent<Camera>();
                    camera.enabled=false;
                    camera.orthographic=true;
                    camera.orthographicSize=h*.5f;
                    camera.targetTexture=target=RenderTexture.GetTemporary(w,h,24);
                    _canvas.renderMode=RenderMode.ScreenSpaceCamera;
                    _canvas.worldCamera=camera;
                    _canvas.planeDistance=1;
                }
                Call("FitViewport",new Rect(inset,0,w-2*inset,h),new Vector2(w,h));
                Canvas.ForceUpdateCanvases();
                foreach (var label in _canvas.GetComponentsInChildren<TMP_Text>())
                {
                    if (label.name is not ("LandingState" or "RoyalSealRank" or "EliteRisk" or "EliteDamageHint")) continue;
                    label.ForceMeshUpdate();
                    Assert.That(label.isTextOverflowing || label.isTextTruncated,Is.False,label.text);
                }
                if (camera)
                {
                    camera.Render();
                    RenderTexture.active=target;
                    frame=new Texture2D(w,h,TextureFormat.RGB24,false);
                    frame.ReadPixels(new Rect(0,0,w,h),0,0);
                    frame.Apply();
                    string name=(_touch ? "TouchPlacementArt-" : "PlacementArt-")+stage+".png";
                    File.WriteAllBytes(Path.Combine(UnityEngine.Application.dataPath,"../Logs",name),frame.EncodeToPNG());
                }
            }
            finally
            {
                if (camera) camera.targetTexture=null;
                _canvas.renderMode=mode;
                _canvas.worldCamera=oldCamera;
                _canvas.planeDistance=distance;
                RenderTexture.active=active;
                if (target) RenderTexture.ReleaseTemporary(target);
                if (frame) Object.Destroy(frame);
                if (camera) Object.Destroy(camera.gameObject);
                Call("Fit");
                Canvas.ForceUpdateCanvases();
            }
            yield return null;
        }
    }
}
