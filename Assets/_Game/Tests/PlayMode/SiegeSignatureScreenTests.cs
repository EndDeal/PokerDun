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
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeSignatureScreenTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static bool Touch => UnityEngine.Application.isMobilePlatform ||
            System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private GameObject _host;
        private SiegeScreen _screen;
        private Canvas _canvas;

        private void Set(string field,object value) => typeof(SiegeScreen).GetField(field,Private).SetValue(_screen,value);
        private void Invoke(string name,params object[] args) =>
            typeof(SiegeScreen).GetMethod(name,Private).Invoke(_screen,args);
        private static void Stat(SiegeUnit unit,string field,object value) =>
            typeof(SiegeUnit).GetProperty(field,Private|BindingFlags.Public).SetValue(unit,value);
        private static T Read<T>(SiegeFlash flash,string field) =>
            (T)typeof(SiegeFlash).GetField(field,Private).GetValue(flash);

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Keep test battles outside player profiles.");
            _host=new GameObject("Signature display test");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen=_host.AddComponent<SiegeScreen>();
            _canvas=_host.GetComponentInChildren<Canvas>();
            Set("_desktop",!Touch);
            Set("_coach",false);
            Set("_speed",2);
            Invoke("Fit");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_host) Object.Destroy(_host);
            yield return null;
        }

        private SiegeRun Fixture()
        {
            Invoke("ClearEffects");
            var run=SiegeRun.Create(678,Resources.Load<TextAsset>("SiegeBalance").text);
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            run.Fight();
            // Preserve the real attack and cue path, but place a durable pair in splash range.
            ((List<SiegeUnit>)run.Units).Clear();
            Set("_run",run);
            // Match StartSession. Otherwise the previous fixture's splash is still rate-limited
            // at 2.34 s when the new fixture rewinds its presentation clock to zero.
            Set("_clock",0f);
            Set("_nextLabel",0f);
            ((IDictionary)typeof(SiegeScreen).GetField("_nextCue",Private).GetValue(_screen)).Clear();
            return run;
        }

        private static SiegeUnit Spawn(SiegeRun run,string key,double x,double y,int hp)
        {
            var actor=(SiegeUnit)typeof(SiegeRun).GetMethod("Spawn",Private).Invoke(run,new object[]{key,-1});
            Stat(actor,"PosX",x);
            Stat(actor,"PosY",y);
            Stat(actor,"MaxHp",5000);
            Stat(actor,"Hp",hp);
            return actor;
        }

        private static void Strike(SiegeRun run,SiegeUnit actor,SiegeUnit target) =>
            typeof(SiegeRun).GetMethod("Strike",Private).Invoke(run,new object[]{actor,target});

        private Vector2 Center(SiegeUnit unit)
        {
            var actors=(IDictionary)typeof(SiegeScreen).GetField("_actorById",Private).GetValue(_screen);
            var actor=actors[unit.Id];
            var root=(RectTransform)actor.GetType().GetField("Root").GetValue(actor);
            return root.anchoredPosition-Vector2.up*(root.sizeDelta.y*.09f);
        }

        [UnityTest]
        public IEnumerator FirstStrikesUseNamedEffectsOnActualTargetsAndNextAttackKeepsSplash()
        {
            string[] names={"지옥 송곳니","연쇄 번개","태고의 포효","서리 숨결","피의 수확","영혼 봉합",
                "지각 강타","용암 파편","대지의 축복","불지옥","심연 일섬","종말의 낙인"};
            for (int i=0;i<names.Length;i++)
            {
                string key="hcds"[i/3].ToString()+(7+i%3);
                var run=Fixture();
                var caster=Spawn(run,key,key is "s7" or "c7" ? 181 : 220,63,4000);
                var wounded=Spawn(run,"d0",196,104,1200);
                var first=Spawn(run,"guard",248,56,3600);
                var second=Spawn(run,"knight",252,76,key=="s8" ? 5000 : 2500);
                var beneficiary=key switch
                {
                    "s8" or "s9"=>second, "c8" or "d9"=>caster, "c9"=>wounded, _=>first
                };
                Invoke("Redraw");
                Strike(run,caster,first);
                Invoke("Animate");
                var flashes=_canvas.GetComponentsInChildren<SiegeFlash>();
                Assert.That(flashes.Length,Is.EqualTo(key=="h8" ? 2 : 1),key);
                var effect=flashes.Single(f=>Read<string>(f,"_kind")==key);
                Assert.That(Vector2.Distance(Read<Vector2>(effect,"_b"),Center(beneficiary)),Is.LessThan(.1f),key);
                if (key=="h8")
                {
                    var chain=flashes.Single(f=>Read<string>(f,"_kind")=="chain");
                    Assert.That(Vector2.Distance(Read<Vector2>(chain,"_a"),Center(first)),Is.LessThan(.1f));
                    Assert.That(Vector2.Distance(Read<Vector2>(chain,"_b"),Center(second)),Is.LessThan(.1f));
                }
                foreach (var flash in flashes)
                {
                    Assert.That(flash.raycastTarget,Is.False);
                    using var mesh=new VertexHelper();
                    var draw=typeof(SiegeFlash).GetMethod("OnPopulateMesh",Private,null,new[]{typeof(VertexHelper)},null);
                    foreach(float elapsed in new[]{.016f,.22f,.34f,.105f})
                    {
                        typeof(SiegeFlash).GetField("_time",Private).SetValue(flash,elapsed);
                        draw.Invoke(flash,new object[]{mesh});
                        Assert.That(mesh.currentVertCount,Is.InRange(12,600),key+" at "+elapsed);
                    }
                    flash.SetVerticesDirty();
                }
                var tag=_canvas.GetComponentsInChildren<TMP_Text>().Single(label=>label.name=="SignatureName");
                tag.ForceMeshUpdate();
                Assert.That(tag.text,Is.EqualTo(names[i]),key);
                Assert.That(tag.isTextOverflowing,Is.False,key);
                Assert.That(tag.transform.parent.GetComponent<SiegeCombatTrim>(),Is.Not.Null,key);
                Assert.That(tag.transform.parent.Find("AllyTag").GetComponentInChildren<TMP_Text>().text,Is.EqualTo("아군"),key);
                Assert.That(tag.transform.parent.GetComponentsInChildren<Graphic>().All(g=>!g.raycastTarget),Is.True);
                Assert.That(_canvas.GetComponentsInChildren<TMP_Text>().Any(label=>label.text=="화염 숨결"),Is.False);
                _screen.enabled=false;
                yield return Capture(key);
                _screen.enabled=true;
                Set("_clock",2f);
                string ordinary=key is "c7" or "s7" ? "breath" : "area";
                var followup=new List<SiegeCue>();
                run.Cue+=followup.Add;
                Strike(run,caster,first);
                run.Cue-=followup.Add;
                Assert.That(followup.Any(c=>c.Kind is "signature" or "chain"),Is.False,key);
                var hit=followup.Single(c=>c.Kind==ordinary);
                Assert.That(hit.ActorId,Is.EqualTo(caster.Id),key);
                Assert.That(hit.TargetId,Is.EqualTo(first.Id),key);
                var splash=_canvas.GetComponentsInChildren<SiegeFlash>().Single(f=>Read<string>(f,"_kind")==ordinary);
                Assert.That(splash.isActiveAndEnabled,Is.True,key);
                Assert.That(Vector2.Distance(Read<Vector2>(splash,"_b"),Center(first)),Is.LessThan(.1f),key);
                _screen.enabled=false;
                yield return null;
                _screen.enabled=true;
            }
        }

        [UnityTest]
        public IEnumerator InvaderProjectilesReadFromTheirActualCasterAndTarget()
        {
            foreach (string key in new[]{"mage","bomber"})
            {
                var run=Fixture();
                var ally=Spawn(run,"h8",171,77,3700);
                var caster=Spawn(run,key,243,78,3500);
                Invoke("Redraw");
                Strike(run,caster,ally);
                Invoke("Animate");
                var missile=_canvas.GetComponentsInChildren<SiegeFlash>().Single();
                string kind=key=="mage" ? "royalBolt" : "royalBomb";
                Assert.That(Read<string>(missile,"_kind"),Is.EqualTo(kind));
                Assert.That(Vector2.Distance(Read<Vector2>(missile,"_a"),Center(caster)),Is.LessThan(.1f));
                Assert.That(Vector2.Distance(Read<Vector2>(missile,"_b"),Center(ally)),Is.LessThan(.1f));
                Assert.That(missile.raycastTarget,Is.False);
                var cast=_canvas.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="EnemyCast");
                Assert.That(cast.parent.name,Is.EqualTo("Invader-"+key));
                Assert.That(cast.Find("EnemyTag").GetComponentInChildren<TMP_Text>().text,Is.EqualTo("적군"));
                // Reproduce a rising damage number under the first projectile caption.
                var effects=(RectTransform)typeof(SiegeScreen).GetField("_effects",Private).GetValue(_screen);
                Vector2 center=effects.InverseTransformPoint(cast.position);
                bool Blocked(Vector2 pos) => (bool)typeof(SiegeScreen).GetMethod("TextWouldOverlap",Private)
                    .Invoke(_screen,new object[]{800+pos.x,450-pos.y,86f,false});
                Assert.That(Blocked(center),Is.True,key);
                Assert.That(Blocked(center+Vector2.down*85),Is.True,key+" rising number");
                Assert.That(cast.GetComponentInChildren<TMP_Text>().text,Is.EqualTo(key=="mage" ? "마법탄" : "광역 폭발"));
                Assert.That(cast.GetComponentsInChildren<Graphic>().All(g=>!g.raycastTarget),Is.True);
                typeof(SiegeFlash).GetField("_time",Private).SetValue(missile,.08f);
                missile.SetVerticesDirty();
                _screen.enabled=false;
                yield return Capture(kind);
                _screen.enabled=true;
            }
        }

        [UnityTest]
        public IEnumerator CrowdedOpeningLimitsFlashesAndKeepsOneTitle()
        {
            var run=Fixture();
            var target=Spawn(run,"guard",245,61,5000);
            var allies=Enumerable.Range(0,21).Select(i=>Spawn(run,"h7",160+i*3,12+i*5,4000)).ToArray();
            Invoke("Redraw");
            for (int i=0;i<8;i++) Strike(run,allies[i],target);
            Assert.That(_canvas.GetComponentsInChildren<TMP_Text>().Count(t=>t.name=="SignatureName"),Is.EqualTo(1));
            Assert.That(_canvas.GetComponentsInChildren<SiegeFlash>().Length,Is.EqualTo(3));
            Invoke("ClearEffects");
            Assert.That(_canvas.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="SignatureName"),Is.False);
            yield return null;
        }

        [UnityTest]
        public IEnumerator AttackTipsShowOneAttackTypeAndFitEveryFirstStrike()
        {
            var run=Fixture();
            string[] keys={"h3","c6","h7","h8","h9","c7","c8","c9","d7","d8","d9","s7","s8","s9"};
            for (int i=0;i<keys.Length;i++) Spawn(run,keys[i],90+48*(i%4),24+26*(i/4),4000);
            Spawn(run,"guard",340,63,4000);
            Invoke("Redraw");
            _screen.enabled=false;
            yield return null;
            var hint=_canvas.transform.Find("SafeArea/Hint");
            foreach (string key in keys)
            {
                var hit=_canvas.GetComponentsInChildren<RectTransform>()
                    .Single(t=>t.name=="UnitInfo" && t.parent.name==key);
                var point=RectTransformUtility.WorldToScreenPoint(null,hit.position);
                var pointer=new PointerEventData(EventSystem.current){position=point,button=PointerEventData.InputButton.Left};
                if (Touch) Assert.That(ExecuteEvents.Execute(hit.gameObject,pointer,ExecuteEvents.pointerClickHandler),Is.True,key);
                else
                {
                    Assert.That(ExecuteEvents.Execute(hit.gameObject,pointer,ExecuteEvents.pointerEnterHandler),Is.True,key);
                    Invoke("ShowTip",point);
                }
                var label=hint.GetComponentInChildren<TMP_Text>();
                label.ForceMeshUpdate();
                Assert.That(label.text,Does.Not.Contain("특수 공격"),key);
                if (key[1]<'7') Assert.That(label.text,Does.Contain("광역 공격").And.Not.Contain("첫 공격"),key);
                else Assert.That(label.text,Does.Contain("첫 공격").And.Not.Contain("광역 공격"),key);
                Assert.That(label.isTextOverflowing,Is.False,key+" "+label.text);
                if (key=="s9") yield return Capture("Tip");
                Invoke("HideTip");
            }
        }

        private IEnumerator Capture(string stage)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            int w = Touch ? 844 : 1920, h = Touch ? 390 : 1080;
            var camera = new GameObject("Signature capture").AddComponent<Camera>();
            camera.enabled = false;
            var target = RenderTexture.GetTemporary(w, h, 24);
            var previous = RenderTexture.active;
            var mode = _canvas.renderMode;
            var oldCamera = _canvas.worldCamera;
            float distance = _canvas.planeDistance;
            Texture2D frame = null;
            try
            {
                camera.orthographic = true;
                camera.orthographicSize = h / 2f;
                camera.aspect = (float)w / h;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.targetTexture = target;
                _canvas.renderMode = RenderMode.ScreenSpaceCamera;
                _canvas.worldCamera = camera;
                _canvas.planeDistance = 1;
                Invoke("FitViewport", new Rect(0, 0, w, h), new Vector2(w, h));
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                frame = new Texture2D(w, h, TextureFormat.RGB24, false);
                frame.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                frame.Apply();
                var path = Path.Combine(UnityEngine.Application.dataPath, "../Logs",
                    (Touch ? "TouchSignature-" : "Signature-") + stage + ".png");
                File.WriteAllBytes(path, frame.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                _canvas.renderMode = mode;
                _canvas.worldCamera = oldCamera;
                _canvas.planeDistance = distance;
                RenderTexture.active = previous;
                if (frame) Object.Destroy(frame);
                Object.Destroy(camera.gameObject);
                RenderTexture.ReleaseTemporary(target);
                Invoke("Fit");
                Canvas.ForceUpdateCanvases();
            }
            yield return null;
        }
    }
}
