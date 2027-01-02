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
    public sealed class SiegeOfferLinksTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private SiegeScreen _screen;
        private SiegeRun _run;
        private bool _touch;
        private static readonly int[] DemonRelics={1,20,24,25,28,37};
        private T Read<T>(string key) => (T)typeof(SiegeScreen).GetField(key,Private).GetValue(_screen);
        private void Set(string key,object value) => typeof(SiegeScreen).GetField(key,Private).SetValue(_screen,value);
        private void Call(string key,params object[] args) => typeof(SiegeScreen).GetMethod(key,Private).Invoke(_screen,args);
        private Button ButtonNamed(string name) => _screen.GetComponentsInChildren<Button>().Single(b=>b.name==name);
        private Transform Card(int index) => ButtonNamed("Relic"+index).transform;

        [SetUp]
        public void SetUp()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Isolate local save data.");
            var root=new GameObject("Offer links QA");
            if (!Object.FindAnyObjectByType<AudioListener>()) root.AddComponent<AudioListener>();
            _screen=root.AddComponent<SiegeScreen>();
            _screen.enabled=false;
            _touch=UnityEngine.Application.isMobilePlatform ||
                System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
            Set("_desktop",!_touch);
            Set("_coach",false);
            Set("_sound",false);
            Set("_music",false);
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

        private void Arrange(IEnumerable<int> owned,params int[] stock)
        {
            void Replace(string key,IEnumerable<int> ids)
            {
                var list=(List<int>)typeof(SiegeRun).GetField(key,Private).GetValue(_run);
                list.Clear();
                list.AddRange(ids);
            }
            Replace("_relics",owned);
            Replace("_offer",stock);
            Call("Redraw");
            Canvas.ForceUpdateCanvases();
        }

        private static PointerEventData Point(Transform target) => new PointerEventData(EventSystem.current)
        {
            position=RectTransformUtility.WorldToScreenPoint(null,target.position),
            eligibleForClick=true, pointerId=1
        };

        private string Inspect(int slot)
        {
            Call("HideTip");
            var card=Card(slot);
            var e=Point(card);
            ExecuteEvents.Execute(card.gameObject,e,ExecuteEvents.pointerEnterHandler);
            if (_touch)
            {
                ExecuteEvents.Execute(card.gameObject,e,ExecuteEvents.pointerDownHandler);
                Assert.That(Read<RectTransform>("_inspecting"),Is.EqualTo(card));
                ExecuteEvents.Execute(card.gameObject,e,ExecuteEvents.pointerUpHandler);
                if (e.eligibleForClick) ExecuteEvents.Execute(card.gameObject,e,ExecuteEvents.pointerClickHandler);
            }
            Call("AnimateChoiceFocus");
            Canvas.ForceUpdateCanvases();
            Assert.That(Read<RectTransform>("_inspecting"),Is.EqualTo(card));
            var box=Read<RectTransform>("_tipBox");
            Assert.That(box.gameObject.activeInHierarchy,Is.True);
            Assert.That(box.GetComponent<Image>().raycastTarget,Is.EqualTo(_touch));
            var action=(RectTransform)card.Find("CardAction");
            float bottom=box.TransformPoint(box.rect.min).y;
            Assert.That(bottom,Is.GreaterThan(action.TransformPoint(action.rect.max).y));
            var hint=Read<TMP_Text>("_hint");
            hint.ForceMeshUpdate();
            Assert.That(hint.isTextOverflowing || hint.isTextTruncated,Is.False,hint.text);
            Assert.That(hint.textInfo.lineCount,Is.InRange(3,4),hint.text);
            return hint.text;
        }

        private string Clan(int clan,string name)
        {
            int count=_run.Units.Count(u=>u.Ally && u.Hp>0 && u.Clan==clan);
            return name+(count>0 ? $" {count}마리" : " 없음");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InspectingEitherOfferShowsActualClanAndKeepsPriceAndBadgesIndependent(bool reward)
        {
            if (reward)
            {
                typeof(SiegeRun).GetProperty("Wave").SetValue(_run,10);
                typeof(SiegeRun).GetProperty("EliteReward").SetValue(_run,true);
            }
            typeof(SiegeRun).GetProperty("Mana").SetValue(_run,500);
            Arrange(new[]{7},33,35,36);
            var snapshot=_run.CaptureProgress();
            Assert.That(Inspect(1),Does.Contain(Clan(3,"악마")).And.Contain("치명타"));
            Assert.That(Inspect(2),Does.Contain(Clan(2,"골렘")).And.Contain("피격"));
            var text=Inspect(0);
            Assert.That(text,Does.Contain(Clan(0,"야수")).And.Contain("2세트").And.Contain("공격력 +10%"));
            Capture(reward ? "Reward" : "Market");
            Call("HideTip");
            var card=Card(0);
            var badge=card.Find("SynergyTag0");
            badge.GetComponent<SiegePointer>().OnPointerClick(Point(badge));
            Assert.That(Read<TMP_Text>("_hint").text,Does.Contain("2세트 발동").And.Contain("4세트").And.Contain("6세트"));
            Call("HideTip");
            card.GetComponent<SiegePointer>().OnPointerClick(Point(card.Find("CardAction")));
            Assert.That(Read<RectTransform>("_inspecting"),Is.Null);
            Assert.That(_run.CaptureProgress(),Is.EqualTo(snapshot));
            int mana=_run.Mana, cost=_run.RelicPrice(33);
            card.GetComponent<Button>().onClick.Invoke();
            Assert.That(_run.Relics.Last(),Is.EqualTo(33));
            if (reward) return;
            Assert.That(_run.Mana,Is.EqualTo(mana-cost));
            Assert.That(Card(0).GetComponent<SiegePointer>(),Is.Null);
            Assert.That(Card(1).GetComponentsInChildren<SiegePointer>(),Is.Empty);
        }

        [Test]
        public void EmptyOpeningAndSummonOnlyCardsNeverPromiseATroopBuff()
        {
            _run=SiegeRun.Create(26,Read<string>("_json")).EnableAdventures();
            Set("_run",_run);
            Arrange(System.Array.Empty<int>(),33,11,16);
            Assert.That(Inspect(0),Does.Contain("야수 없음").And.Contain("1/2 · 다음"));
            Assert.That(Inspect(1),Does.Contain("언데드 없음").And.Contain("추가 소환"));
            Assert.That(Inspect(2),Does.Contain("마력 획득"));
            Capture("Opening");
        }

        [Test]
        public void EqualMoonsCancelOnlyColorAndShortfallStillBlocksPurchase()
        {
            typeof(SiegeRun).GetProperty("Mana").SetValue(_run,0);
            Arrange(new[]{30},6,24,34);
            var before=_run.CaptureProgress();
            Assert.That(Inspect(1),Does.Contain($"절반 이하 {_run.Units.Count(u=>u.Ally && u.Hp>0 && u.Hp*2<=u.MaxHp)}마리"));
            Assert.That(Inspect(2),Does.Contain(Clan(1,"언데드")));
            Assert.That(Inspect(0),Does.Contain("♥♦ 색 가중치 상쇄").And.Contain("♣♠ 색 가중치 상쇄").And.Contain("공격력 +10%"));
            Capture("Moons");
            var buy=ButtonNamed("Relic0");
            Assert.That(buy.IsInteractable(),Is.False);
            buy.onClick.Invoke();
            Assert.That(_run.CaptureProgress(),Is.EqualTo(before));
        }

        [Test]
        public void RerollClearsTheDisplayedTargetAndBuildsFreshHints()
        {
            Arrange(new[]{7},33,35,36);
            var old=Card(0);
            Inspect(0);
            ButtonNamed(_touch ? "무료 다시 뽑기" : "다시 뽑기").onClick.Invoke();
            Canvas.ForceUpdateCanvases();
            Assert.That(_run.Rerolled,Is.True);
            Assert.That(old.gameObject.activeInHierarchy,Is.False);
            Assert.That(Read<RectTransform>("_inspecting"),Is.Null);
            var snapshot=_run.CaptureProgress();
            for (int slot=0;slot<3;slot++)
            {
                var card=Card(slot);
                string text=Inspect(slot);
                for (int tag=0;tag<2;tag++)
                    Assert.That(text,Does.Contain(card.Find($"SynergyTag{tag}/SynergyName").GetComponent<TMP_Text>().text));
            }
            Assert.That(_run.CaptureProgress(),Is.EqualTo(snapshot));
        }

        [TestCase(2,"3/4 · 다음",4)]
        [TestCase(3,"4세트",4)]
        [TestCase(4,"5/6 · 다음",6)]
        [TestCase(6,"6세트 유지",6)]
        public void NextTierUsesTheProjectedCountAndStopsAtSix(int owned,string progress,int tier)
        {
            Arrange(DemonRelics.Take(owned),13,2,3);
            var text=Inspect(0);
            var data=Read<object>("_data");
            var weights=(double[])data.GetType().GetProperty("ClanWeight").GetValue(data);
            Assert.That(text,Does.Contain(progress).And.Contain($"가중치 {weights[tier/2-1]:0.##}배"));
            Assert.That(_run.SynergyCount(3),Is.EqualTo(owned));
            if (owned==2) Capture("Next");
        }

        private void Capture(string stage)
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            int w=_touch ? 800 : 1600, h=_touch ? 360 : 900;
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
                Call("FitViewport",new Rect(_touch ? 32 : 0,0,_touch ? w-64 : w,h),new Vector2(w,h));
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,w,h),0,0);
                image.Apply();
                string file="V33-04-"+(_touch ? "Touch-" : "PC-")+stage+".png";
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
