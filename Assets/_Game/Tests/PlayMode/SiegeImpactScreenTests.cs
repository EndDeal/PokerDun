using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeImpactScreenTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private GameObject _host;
        private SiegeScreen _screen;
        private Transform _safe;

        private void Set(string key,object value) => typeof(SiegeScreen).GetField(key,Private).SetValue(_screen,value);
        private void Invoke(string key,params object[] values) =>
            typeof(SiegeScreen).GetMethod(key,Private).Invoke(_screen,values);

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Isolate the player profile in batch mode.");
            _host=new GameObject("Impact display test");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen=_host.AddComponent<SiegeScreen>();
            Set("_desktop",!UnityEngine.Application.isMobilePlatform &&
                !System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA"));
            Set("_coach",false);
            _safe=_host.GetComponentInChildren<Canvas>().transform.Find("SafeArea");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_host) Object.Destroy(_host);
            yield return null;
        }

        private SiegeRun Bind(int wave,bool battle)
        {
            var run=SiegeRun.Create(678,Resources.Load<TextAsset>("SiegeBalance").text);
            run.Choose(run.Offer[0]);
            if (wave!=1)
            {
                typeof(SiegeRun).GetProperty(nameof(SiegeRun.Wave)).SetValue(run,wave);
                typeof(SiegeRun).GetMethod("BeginWave",Private).Invoke(run,null);
                run.Choose(-1);
            }
            run.Reveal(-1);
            if (battle) run.Fight();
            Set("_run",run);
            Invoke("Redraw");
            return run;
        }

        [UnityTest]
        public IEnumerator KingSpeaksOverHisCrownWithoutCoveringTheRiskCounter()
        {
            foreach (int wave in new[] { 10,20,40 })
            {
                var run=Bind(wave,false);
                Canvas.ForceUpdateCanvases();
                var floor=_safe.Find("EliteNotice");
                Assert.That(floor.GetSiblingIndex(),Is.GreaterThan(_safe.Find("Field").GetSiblingIndex()));
                var speech=(RectTransform)floor.Find("EliteSpeech");
                var tail=(RectTransform)speech.Find("EliteSpeechTail");
                var line=speech.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="EliteTaunt");
                Assert.That(line.text,Does.Contain(wave==10 ? "중앙" : wave==20 ? "날개" : "십자"));
                Assert.That(line.isTextTruncated,Is.False);
                Assert.That(speech.GetComponentsInChildren<Graphic>().All(g=>!g.raycastTarget),Is.True);
                var risk=floor.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="EliteRisk");
                var warning=(RectTransform)risk.transform.parent;
                Assert.That(speech.anchoredPosition.y+speech.rect.yMax,
                    Is.LessThan(warning.anchoredPosition.y+warning.rect.yMin));
                var king=_safe.Find("Field").GetComponentsInChildren<RectTransform>().Single(t=>t.name=="king");
                Assert.That(tail.position.x,Is.EqualTo(king.position.x).Within(1));
                Assert.That(tail.position.y,Is.GreaterThan(king.position.y));
                run.Fight();
                Invoke("Redraw");
                Assert.That(speech.gameObject.activeInHierarchy,Is.False);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator WalkingSurvivesPauseAndSwingLeavesTheAnchorFixed()
        {
            var run=Bind(1,true);
            var unit=run.Units.First(u=>!u.Ally);
            var actors=(IDictionary)typeof(SiegeScreen).GetField("_actorById",Private).GetValue(_screen);
            Image Body() => (Image)actors[unit.Id].GetType().GetField("Figure").GetValue(actors[unit.Id]);
            var poses=(Sprite[])actors[unit.Id].GetType().GetField("Frames").GetValue(actors[unit.Id]);
            var x=typeof(SiegeUnit).GetProperty("PosX",Private);
            var swing=typeof(SiegeUnit).GetProperty("Swing",Private);
            float start=unit.X;
            bool left=false,right=false;
            for(int step=1;step<=12;step++)
            {
                x.SetValue(unit,(double)start-step*2);
                Set("_clock",step*.05f);
                Invoke("Animate");
                left|=Body().sprite==poses[0];
                right|=Body().sprite==poses[1];
            }
            Assert.That(left && right,Is.True);
            var walking=Body().sprite;
            var offset=Body().rectTransform.anchoredPosition;
            Set("_paused",true);
            Invoke("Redraw");
            Invoke("Animate");
            Assert.That(Body().sprite,Is.SameAs(walking));
            Assert.That(Body().rectTransform.anchoredPosition,Is.EqualTo(offset));
            Set("_paused",false);
            Invoke("Redraw");
            var anchor=Body().rectTransform.parent.position;
            swing.SetValue(unit,.2d);
            Invoke("Animate");
            Assert.That(Body().sprite,Is.SameAs(poses[2]));
            Assert.That(Body().rectTransform.anchoredPosition.x,Is.GreaterThan(0f));
            swing.SetValue(unit,.11d);
            Invoke("Animate");
            Assert.That(Body().sprite,Is.SameAs(poses[3]));
            Assert.That(Body().rectTransform.anchoredPosition.x,Is.LessThan(0f));
            Assert.That(Body().rectTransform.parent.position,Is.EqualTo(anchor));
            Assert.That(unit.X,Is.EqualTo(start-24).Within(.001f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator DamageTrailNeverChangesHealthAndStopsAtOneHp()
        {
            var run=Bind(1,true);
            _screen.enabled=false;
            var unit=run.Units.First(u=>u.Ally);
            var actors=(IDictionary)typeof(SiegeScreen).GetField("_actorById",Private).GetValue(_screen);
            var bar=(SiegeLifeBar)actors[unit.Id].GetType().GetField("Bar").GetValue(actors[unit.Id]);
            Assert.That(bar.raycastTarget,Is.False);
            using var mesh=new VertexHelper();
            float Width()
            {
                typeof(SiegeLifeBar).GetMethod("OnPopulateMesh",Private,null,new[]{typeof(VertexHelper)},null)
                    .Invoke(bar,new object[]{mesh});
                var left=UIVertex.simpleVert;
                var right=UIVertex.simpleVert;
                mesh.PopulateUIVertex(ref left,mesh.currentVertCount-4);
                mesh.PopulateUIVertex(ref right,mesh.currentVertCount-1);
                return right.position.x-left.position.x;
            }
            Set("_fxTime",1f);
            typeof(SiegeUnit).GetProperty(nameof(SiegeUnit.Hp)).SetValue(unit,1);
            Invoke("Animate");
            Assert.That(Width(),Is.EqualTo(Mathf.Max(2f,40f/unit.MaxHp)).Within(.001f));
            Assert.That(mesh.currentVertCount,Is.EqualTo(12));
            Set("_fxTime",1.4f);
            Invoke("Animate");
            Assert.That(Width(),Is.GreaterThanOrEqualTo(2f));
            Assert.That(mesh.currentVertCount,Is.EqualTo(8));
            Assert.That(unit.Hp,Is.EqualTo(1));
            typeof(SiegeUnit).GetProperty(nameof(SiegeUnit.Hp)).SetValue(unit,2);
            Invoke("Animate");
            Width();
            Assert.That(mesh.currentVertCount,Is.EqualTo(24),"healing cross");
            Set("_fxTime",1.9f);
            Invoke("Animate");
            Width();
            Assert.That(mesh.currentVertCount,Is.EqualTo(8),"healing cross cleared");
            yield return null;
        }

        [UnityTest]
        public IEnumerator RecoilKeepsFeetFixedAndDamageUsesTwoSharedInks()
        {
            var run=Bind(1,true);
            Set("_speed",2);
            var targets=new[] { run.Units.First(u=>u.Ally), run.Units.First(u=>!u.Ally) };
            var actors=(IDictionary)typeof(SiegeScreen).GetField("_actorById",Private).GetValue(_screen);
            Image Figure(SiegeUnit u) => (Image)actors[u.Id].GetType().GetField("Figure").GetValue(actors[u.Id]);
            var feet=targets.Select(u=>Figure(u).transform.parent.position).ToArray();
            foreach (var unit in targets)
                typeof(SiegeUnit).GetProperty(nameof(SiegeUnit.Hp)).SetValue(unit,unit.Hp-2);
            Invoke("Animate");
            var mesh=_safe.Find("HitSparks").GetComponent<SiegeHitSparks>();
            Assert.That(mesh.isActiveAndEnabled && !mesh.raycastTarget,Is.True);
            for (int i=0;i<targets.Length;i++)
            {
                var image=Figure(targets[i]);
                Assert.That(image.transform.parent.position,Is.EqualTo(feet[i]));
                Assert.That(image.rectTransform.anchoredPosition.x*(i==0 ? -1 : 1),Is.GreaterThan(0));
            }
            var effects=_safe.Find("Effects");
            var normal=effects.GetComponentsInChildren<TMP_Text>().Where(t=>t.name=="Damage").ToArray();
            Assert.That(normal.Length,Is.EqualTo(2));
            Assert.That(normal[0].fontSharedMaterial,Is.SameAs(normal[1].fontSharedMaterial));
            Assert.That(normal[0].fontSharedMaterial,Is.Not.SameAs(normal[0].font.material));
            Assert.That(normal[0].enableVertexGradient && !normal[0].raycastTarget,Is.True);
            Invoke("DamageNumber",targets[1],800f,440f,-1288,true);
            var critical=effects.Find("CriticalDamage").GetComponent<TMP_Text>();
            Assert.That(critical.text,Is.EqualTo("-1288!"));
            Assert.That(critical.fontSharedMaterial,Is.Not.SameAs(normal[0].fontSharedMaterial));
            Assert.That(critical.preferredWidth,Is.LessThanOrEqualTo(critical.rectTransform.sizeDelta.x));
            critical.ForceMeshUpdate();
            var trim=critical.GetComponentInChildren<SiegeCombatTrim>();
            Assert.That(trim && !trim.raycastTarget,Is.True);
            Assert.That(critical.isTextOverflowing,Is.False);
            var digit=critical.textInfo.characterInfo[1];
            var points=critical.textInfo.meshInfo[digit.materialReferenceIndex].vertices;
            Assert.That(points[digit.vertexIndex+1].x,Is.GreaterThan(points[digit.vertexIndex].x));
            Invoke("ClearEffects");
            Invoke("DamageNumber",targets[1],800f,440f,-8,true);
            Assert.That(effects.GetComponentInChildren<SiegeCombatTrim>(),Is.SameAs(trim));
            Invoke("ClearEffects");
            Assert.That(mesh.gameObject.activeSelf,Is.False);
            Assert.That(effects.GetComponentsInChildren<TMP_Text>(),Is.Empty);
            yield return null;
        }
    }
}
