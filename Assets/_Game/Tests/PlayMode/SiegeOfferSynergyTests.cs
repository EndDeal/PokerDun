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
    public sealed class SiegeOfferSynergyTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private SiegeScreen _screen;
        private SiegeRun _run;
        private bool _touch;
        private static readonly int[] DemonRelics={1,20,24,25,28,37};
        private static readonly string[] Tags={"야수","언데드","골렘","악마","적월","흑월","시간","탐욕"};
        private T Read<T>(string key) => (T)typeof(SiegeScreen).GetField(key,Private).GetValue(_screen);
        private void Set(string key,object value) => typeof(SiegeScreen).GetField(key,Private).SetValue(_screen,value);
        private void Call(string key,params object[] args) => typeof(SiegeScreen).GetMethod(key,Private).Invoke(_screen,args);
        private Button ButtonNamed(string name) => _screen.GetComponentsInChildren<Button>().Single(b=>b.name==name);
        private Transform Card(int index) => ButtonNamed("Relic"+index).transform;

        [SetUp]
        public void SetUp()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Isolate local save data.");
            var root=new GameObject("Offer synergy QA");
            if (!Object.FindAnyObjectByType<AudioListener>()) root.AddComponent<AudioListener>();
            _screen=root.AddComponent<SiegeScreen>();
            _screen.enabled=false;
            _touch=UnityEngine.Application.isMobilePlatform ||
                System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
            Set("_desktop",!_touch);
            Set("_coach",false);
            Set("_sound",false);
            Call("Fit");
            _run=SiegeRun.Create(26,Read<string>("_json")).EnableAdventures().EnableVeterans();
            _run.Choose(_run.Offer[0]);
            for (int i=1;i<5;i++) { _run.Reveal(-1); _run.Fight(); _run.Tick(120); }
            Assert.That(_run.IsMarket,Is.True);
            if (_touch) _run.EnableMobileRewards();
            Set("_run",_run);
        }

        [TearDown]
        public void TearDown()
        {
            if (_screen) Object.DestroyImmediate(_screen.gameObject);
        }

        private void Arrange(IEnumerable<int> owned)
        {
            void Replace(string key,IEnumerable<int> ids)
            {
                var list=(List<int>)typeof(SiegeRun).GetField(key,Private).GetValue(_run);
                list.Clear();
                list.AddRange(ids);
            }
            Replace("_relics",owned);
            Replace("_offer",new[]{13,19,3});
            Call("Redraw");
            Canvas.ForceUpdateCanvases();
        }

        private static void CheckTag(Transform card,int index,string tag,int next)
        {
            var badge=card.Find("SynergyTag"+index);
            Assert.That(badge.Find("SynergyName").GetComponent<TMP_Text>().text,Is.EqualTo(tag));
            Assert.That(badge.GetComponent<SiegePointer>(),Is.Not.Null);
            Assert.That(badge.GetComponent<Image>().raycastTarget,Is.True);
            var seal=card.Find("OfferSeal"+index);
            Assert.That(seal!=null,Is.EqualTo(next>0),card.name+" "+tag);
            Assert.That(badge.Cast<Transform>().Any(t=>t.name.StartsWith("NextTier")),Is.EqualTo(next>0));
            if (next==0) return;
            Assert.That(badge.Find("NextTier"+next),Is.Not.Null);
            Assert.That(badge.Find("SynergyProgress").GetComponent<TMP_Text>().text,Is.EqualTo(next+"세트"));
            Assert.That(seal.GetComponentsInChildren<Graphic>().Any(g=>g.raycastTarget),Is.False);
            int id=System.Array.IndexOf(Tags,tag);
            var icon=seal.GetComponentInChildren<Image>();
            Assert.That(icon.name,Is.EqualTo(id<4 ? "Relics/Suit"+id : "Synergy"+id));
            Assert.That(icon.sprite,Is.Not.Null);
            var art=card.GetComponentsInChildren<Image>().Single(i=>i.name.StartsWith("Relics/") && i.transform.parent==card);
            var ribbon=(RectTransform)seal;
            Assert.That(Mathf.Abs(ribbon.anchoredPosition.x-art.rectTransform.anchoredPosition.x),
                Is.GreaterThan((ribbon.rect.width+art.rectTransform.rect.width)/2));
            var mesh=seal.GetComponent<CanvasRenderer>();
            Assert.That(mesh,Is.Not.Null);
            if (SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
                Assert.That(mesh.GetMesh()?.vertexCount ?? 0,Is.GreaterThan(4));
        }

        [TestCase(0,0)]
        [TestCase(1,2)]
        [TestCase(2,0)]
        [TestCase(3,4)]
        [TestCase(4,0)]
        [TestCase(5,6)]
        [TestCase(6,0)]
        public void OnlyANewThresholdGetsACrest(int count,int tier)
        {
            Arrange(DemonRelics.Take(count));
            CheckTag(Card(0),0,"악마",tier);
            CheckTag(Card(0),1,"흑월",0);
            Assert.That(_run.SynergyCount(3),Is.EqualTo(count));
            if (tier==4) Capture("Four");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SimultaneousTiersStayOnTheirOwnCardsWhenInspected(bool elite)
        {
            if (elite)
            {
                typeof(SiegeRun).GetProperty("Wave").SetValue(_run,10);
                typeof(SiegeRun).GetProperty("EliteReward").SetValue(_run,true);
            }
            Arrange(DemonRelics.Take(5).Append(2));
            CheckTag(Card(0),0,"악마",6);
            CheckTag(Card(0),1,"흑월",2);
            CheckTag(Card(1),0,"야수",2);
            Assert.That(Card(2).GetComponentsInChildren<SiegeOfferSeal>(),Is.Empty);
            var before=_run.CaptureProgress();
            var badge=Card(0).Find("SynergyTag1");
            var point=RectTransformUtility.WorldToScreenPoint(null,badge.position);
            var pointer=new PointerEventData(EventSystem.current){position=point};
            Capture(elite ? "Reward" : "Market");
            if (!_touch)
            {
                ButtonNamed("Relic0").OnPointerEnter(pointer);
                Call("AnimateChoiceFocus");
                Assert.That(Read<int>("_hoveredChoice"),Is.Zero);
                CheckTag(Card(0),0,"악마",6);
                ButtonNamed("Relic0").OnPointerExit(pointer);
                Assert.That(Read<int>("_hoveredChoice"),Is.EqualTo(-1));
            }
            badge.GetComponent<SiegePointer>().OnPointerClick(pointer);
            Assert.That(Read<TMP_Text>("_hint").text,Does.Contain("흑월").And.Contain("2세트 발동"));
            Assert.That(_run.CaptureProgress(),Is.EqualTo(before));
            Assert.That(_run.BoughtRelic,Is.False);
            Call("HideTip");
            ButtonNamed("Relic0").onClick.Invoke();
            Assert.That(_run.SynergyCount(3),Is.EqualTo(6));
            Assert.That(_run.SynergyCount(5),Is.EqualTo(2));
            Assert.That(_screen.GetComponentsInChildren<SiegeOfferSeal>(),Is.Empty);
            if (elite) return;
            CheckTag(Card(0),0,"악마",0);
            CheckTag(Card(0),1,"흑월",0);
            for (int i=1;i<=2;i++)
                Assert.That(Card(i).GetComponentsInChildren<SiegePointer>(),Is.Empty);
        }

        [Test]
        public void RerollRebuildsBothTagsAndDropsTheOldFocus()
        {
            Arrange(DemonRelics.Take(5).Append(2));
            var old=Card(0);
            var previous=_run.Offer.ToArray();
            if (!_touch) old.GetComponent<Button>().OnPointerEnter(new PointerEventData(EventSystem.current));
            ButtonNamed(_touch ? "무료 다시 뽑기" : "다시 뽑기").onClick.Invoke();
            Canvas.ForceUpdateCanvases();
            Assert.That(_run.Rerolled,Is.True);
            Assert.That(_run.Offer.Intersect(previous),Is.Empty);
            Assert.That(old.gameObject.activeInHierarchy,Is.False);
            Assert.That(Read<int>("_hoveredChoice"),Is.EqualTo(-1));
            var data=Read<object>("_data");
            var tags=(int[][])data.GetType().GetProperty("RelicSynergies").GetValue(data);
            for (int i=0;i<3;i++)
                for (int j=0;j<2;j++)
                {
                    int tag=tags[_run.Offer[i]][j];
                    int count=_run.SynergyCount(tag);
                    CheckTag(Card(i),j,Tags[tag],count is 1 or 3 or 5 ? count+1 : 0);
                }
            Capture("Reroll");
        }

        [Test]
        public void PreviewCannotEnableUnaffordableRelics()
        {
            typeof(SiegeRun).GetProperty("Mana").SetValue(_run,0);
            Arrange(DemonRelics.Take(3));
            CheckTag(Card(0),0,"악마",4);
            var buy=ButtonNamed("Relic0");
            Assert.That(buy.IsInteractable(),Is.False);
            buy.onClick.Invoke();
            Assert.That(_run.BoughtRelic,Is.False);
            Assert.That(_run.SynergyCount(3),Is.EqualTo(3));
            Assert.That(buy.GetComponentsInChildren<TMP_Text>().Any(t=>t.text=="부족"),Is.True);
            Capture("Shortfall");
        }

        private void Capture(string stage)
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            int w=_touch ? 844 : 1600, h=_touch ? 390 : 900;
            var canvas=_screen.GetComponentInChildren<Canvas>();
            var previous=RenderTexture.active;
            var camera=new GameObject("Offer capture").AddComponent<Camera>();
            var target=RenderTexture.GetTemporary(w,h,24);
            var image=new Texture2D(w,h,TextureFormat.RGB24,false);
            try
            {
                camera.enabled=false;
                camera.orthographic=true;
                camera.orthographicSize=h*.5f;
                camera.aspect=(float)w/h;
                camera.targetTexture=target;
                canvas.renderMode=RenderMode.ScreenSpaceCamera;
                canvas.worldCamera=camera;
                canvas.planeDistance=1;
                Call("FitViewport",new Rect(0,0,w,h),new Vector2(w,h));
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,w,h),0,0);
                image.Apply();
                string file="V29-04-"+(_touch ? "Touch-" : "PC-")+stage+".png";
                File.WriteAllBytes(Path.Combine(UnityEngine.Application.dataPath,"../Logs",file),image.EncodeToPNG());
            }
            finally
            {
                canvas.worldCamera=null;
                canvas.renderMode=RenderMode.ScreenSpaceOverlay;
                camera.targetTexture=null;
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(image);
                Call("Fit");
            }
        }
    }
}
