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
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeRelicNoticeTests
    {
        private const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
        private static bool Touch => UnityEngine.Application.isMobilePlatform ||
            System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private GameObject _host;
        private SiegeScreen _screen;
        private Canvas _canvas;
        private SiegeRun _run;

        private void Set(string name,object value) =>
            typeof(SiegeScreen).GetField(name,Private).SetValue(_screen,value);
        private object Invoke(string name,params object[] args) =>
            typeof(SiegeScreen).GetMethod(name,Private).Invoke(_screen,args);
        private void Trigger(int id) =>
            typeof(SiegeRun).GetMethod("Trigger",Private).Invoke(_run,new object[]{id,null});

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Use the isolated batch profile.");
            _host=new GameObject("Relic notice tests");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen=_host.AddComponent<SiegeScreen>();
            _canvas=_host.GetComponentInChildren<Canvas>();
            Set("_desktop",!Touch);
            Set("_sound",false);
            Set("_music",false);
            Set("_coach",false);
            Invoke("Fit");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_host) Object.Destroy(_host);
            yield return null;
        }

        private void Bind(string phase,params int[] relics)
        {
            _run=SiegeRun.Create(678,Resources.Load<TextAsset>("SiegeBalance").text);
            _run.Choose(_run.Offer[0]);
            var owned=(List<int>)_run.Relics;
            owned.Clear();
            owned.AddRange(relics);
            if (phase!="draw") _run.Reveal(-1);
            if (phase=="battle") _run.Fight();
            Set("_run",_run);
            Invoke("Redraw");
            Assert.That(_run.Phase,Is.EqualTo(phase));
        }

        private void At(float now)
        {
            Set("_fxTime",now);
            Invoke("ShowRelicCues");
            Canvas.ForceUpdateCanvases();
        }

        private RectTransform[] Notices() => _canvas.GetComponentsInChildren<RectTransform>()
            .Where(r=>r.name=="RelicNotice").ToArray();

        private string[] Titles() => Notices().Select(r=>r.Find("NoticeName").GetComponent<TMP_Text>().text).ToArray();

        private void CheckRows(int count)
        {
            var rows=Notices();
            Assert.That(rows.Length,Is.EqualTo(count));
            for(int i=0;i<rows.Length;i++)
            {
                var row=rows[i];
                Assert.That(row.GetComponent<CanvasGroup>().blocksRaycasts,Is.False);
                Assert.That(row.GetComponent<CanvasGroup>().alpha,Is.GreaterThan(0));
                Assert.That(row.GetComponentsInChildren<Graphic>().All(g=>!g.raycastTarget),Is.True);
                Assert.That(row.Find("NoticeIcon").GetComponent<Image>().sprite,Is.Not.Null);
                foreach (var label in row.GetComponentsInChildren<TMP_Text>())
                {
                    label.ForceMeshUpdate();
                    Assert.That(label.text,Is.Not.Empty);
                    Assert.That(label.isTextOverflowing || label.isTextTruncated,Is.False,label.text);
                }
                Rect Bounds(RectTransform r) => new Rect(r.anchoredPosition-r.sizeDelta*.5f,r.sizeDelta);
                for (int j=0;j<i;j++) Assert.That(Bounds(row).Overlaps(Bounds(rows[j])),Is.False);
            }
        }

        [Test]
        public void HealsGroupPerRelicAndCombatNoticesSurvivePauseOnlyUntilExpiry()
        {
            Bind("battle",1,23,32,37,20);
            At(0);
            CheckRows(0);
            int wounded=0;
            foreach (var unit in _run.Units.Where(u=>u.Ally))
            {
                typeof(SiegeUnit).GetProperty("Hp").SetValue(unit,1);
                wounded++;
            }
            Assert.That(wounded,Is.GreaterThan(1));
            typeof(SiegeRun).GetMethod("TeamHeal",Private).Invoke(_run,new object[]{.25,23});
            Trigger(32);
            Trigger(37);
            At(0);
            At(.05f);
            CheckRows(3);
            Assert.That(Titles(),Is.EquivalentTo(new[]{"영혼의 촛불","흑철 닻","쌍날 도끼"}));
            Capture("Battle");

            Trigger(20);
            At(.12f);
            At(.2f);
            CheckRows(3);
            Set("_paused",true);
            Invoke("Redraw");
            Invoke("AdvanceEffects");
            Assert.That((float)typeof(SiegeScreen).GetField("_fxTime",Private).GetValue(_screen),Is.EqualTo(.2f));
            CheckRows(3);
            Set("_paused",false);
            Invoke("Redraw");
            At(1.93f);
            Assert.That(Titles(),Is.EquivalentTo(new[]{"흡혈귀의 반지"}));
            At(3.9f);
            CheckRows(0);
            // A new first strike by another unit still gets its normal HUD pulse.
            Trigger(37);
            At(4);
            At(4.1f);
            CheckRows(0);
            Assert.That(_canvas.GetComponentsInChildren<RectTransform>().Any(r=>r.name=="RelicPulse_37"),Is.True);
        }

        [Test]
        public void SummonNoticesWaitForArrivalAndNeverLeakIntoBattle()
        {
            Bind("draw",1,29);
            for (int i=0;i<4;i++)
            {
                _run.Reveal(i);
                At(0);
                CheckRows(0);
            }
            int firstNew=_run.Units.Count;
            _run.Reveal(4);
            Invoke("PresentSummon",firstNew);
            At(.15f);
            CheckRows(0);
            Invoke("DismissResult");
            At(.2f);
            CheckRows(0);
            Invoke("EndSummon");
            At(.25f);
            CheckRows(2);
            Assert.That(Titles(),Is.EquivalentTo(new[]{"도플갱어의 거울","구원의 나팔"}));
            Capture("Summon");
            _run.Fight();
            Invoke("Redraw");
            At(.35f);
            CheckRows(0);
        }

        [Test]
        public void OnlyAppliedDiscountsAndEffectiveHealingAreShown()
        {
            Bind("prepare",26,27,31);
            typeof(SiegeRun).GetProperty("Mana").SetValue(_run,500);
            _run.Heal();
            At(.05f);
            CheckRows(0);
            var unit=_run.Units.First(u=>u.Ally);
            typeof(SiegeUnit).GetProperty("Hp").SetValue(unit,1);
            _run.Heal();
            _run.Upgrade(unit.Clan);
            Invoke("Redraw");
            At(.1f);
            CheckRows(3);
            Assert.That(Titles(),Is.EquivalentTo(new[]{"샘물병","견습 대장장이","달빛 연고"}));
            var visibleBars=_canvas.GetComponentsInChildren<SiegeLifeBar>();
            Assert.That(visibleBars,Is.Not.Empty);
            foreach (var row in Notices())
            foreach (var bar in visibleBars)
                Assert.That(row.rect.Contains(row.InverseTransformPoint(bar.transform.position)),Is.False,
                    "A service notice covered a unit's health bar");
            Capture("Prepare");
            Invoke("ResetEffects");
            CheckRows(0);
        }

        [Test]
        public void EveryCaptionFitsAndOldBattleEventsCannotAppearDuringPreparation()
        {
            Bind("battle",3,4,32);
            Trigger(32);
            At(0);
            At(.04f);
            var label=Notices().Single().Find("NoticeEffect").GetComponent<TMP_Text>();
            for(int id=0;id<60;id++)
            {
                if (id==9) continue; // Dedicated flying crown and attack multiplier.
                label.text=(string)Invoke("NoticeEffect",id);
                label.ForceMeshUpdate();
                Assert.That(label.text,Is.Not.Empty,id.ToString());
                Assert.That(label.isTextOverflowing || label.isTextTruncated,Is.False,label.text);
            }
            Trigger(3);
            typeof(SiegeRun).GetProperty("Phase").SetValue(_run,"prepare");
            Invoke("Redraw");
            At(.2f);
            CheckRows(0);
        }

        private void Capture(string stage)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            int w = Touch ? 844 : 1920, h = Touch ? 390 : 1080;
            var camera = new GameObject("Relic notice capture").AddComponent<Camera>();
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
                Invoke("ShowRelicCues");
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                frame = new Texture2D(w, h, TextureFormat.RGB24, false);
                frame.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                frame.Apply();
                var path = Path.Combine(UnityEngine.Application.dataPath, "../Logs",
                    (Touch ? "TouchRelicNotice-" : "RelicNotice-") + stage + ".png");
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
        }
    }
}
