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
    public sealed class SiegeMarketLayoutTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private const string Free="무료 다시 뽑기", Paid="다시 뽑기";
        private SiegeScreen _screen;
        private SiegeRun _run;
        private bool _touch;
        private void Set(string key,object value) => typeof(SiegeScreen).GetField(key,Private).SetValue(_screen,value);
        private void Call(string key,params object[] args) => typeof(SiegeScreen).GetMethod(key,Private).Invoke(_screen,args);
        private Button Find(string name) => _screen.GetComponentsInChildren<Button>().SingleOrDefault(b=>b.name==name);
        private static TMP_Text Cost(Component scope) => scope.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="ManaCost");
        private void Mana(int amount) => typeof(SiegeRun).GetProperty("Mana").SetValue(_run,amount);

        [SetUp]
        public void SetUp()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Batch fixtures only.");
            var root=new GameObject("Market layout");
            if (!Object.FindAnyObjectByType<AudioListener>()) root.AddComponent<AudioListener>();
            _screen=root.AddComponent<SiegeScreen>();
            _screen.enabled=false;
            _touch=UnityEngine.Application.isMobilePlatform ||
                System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
            Set("_desktop",!_touch);
            Set("_sound",false);
            Set("_music",false);
            Set("_coach",false);
            Call("Fit");
            _run=SiegeRun.Create(26,Resources.Load<TextAsset>("SiegeBalance").text).EnableAdventures().EnableVeterans();
            _run.Choose(_run.Offer[0]);
            for(int i=1;i<5;i++) { _run.Reveal(-1); _run.Fight(); _run.Tick(120); }
            Assert.That(_run.IsMarket,Is.True);
            if (_touch) _run.EnableMobileRewards();
            Set("_run",_run);
            Mana(240);
            typeof(SiegeRun).GetProperty("SaleSlot").SetValue(_run,3);
            Call("Redraw");
        }

        [TearDown]
        public void TearDown()
        {
            if (_screen) Object.DestroyImmediate(_screen.gameObject);
        }

        private void Row()
        {
            var names=_touch ? new[]{"물약 1병 받기",Free,Paid,"지나가기"} : new[]{"지나가기",Paid};
            if (!_touch) Assert.That(Find(Free),Is.Null);
            float edge=0;
            foreach (var name in names)
            {
                var button=Find(name);
                Assert.That(button,Is.Not.Null,name);
                var rect=(RectTransform)button.transform;
                Assert.That(rect.anchoredPosition.y,Is.EqualTo(450-816).Within(.1f),name);
                float x=800+rect.anchoredPosition.x;
                Assert.That(x-rect.rect.width*.5f,Is.GreaterThan(edge+12),name);
                edge=x+rect.rect.width*.5f;
                Assert.That(edge,Is.LessThan(1600),name);
                Assert.That(rect.rect.height,Is.GreaterThanOrEqualTo(94f));
                foreach(var text in button.GetComponentsInChildren<TMP_Text>())
                {
                    text.ForceMeshUpdate();
                    Assert.That(text.isTextOverflowing || text.isTextTruncated,Is.False,text.text);
                }
            }
        }

        [Test]
        public void SharedVisitSpendsOnceAndPreservesStock()
        {
            var paid=Find(Paid);
            var free=Find(Free);
            int mana=_run.Mana, allowance=_run.FreeMarketLeft, price=_run.PotionPriceAt(0);
            Assert.That(Cost(paid).text,Is.EqualTo(_run.RerollCost.ToString()));
            Row();
            Capture("Stock");
            if (_touch) free.onClick.Invoke();
            paid.onClick.Invoke();
            paid.onClick.Invoke();
            if (_touch) free.onClick.Invoke();
            Assert.That(_run.Rerolled,Is.True);
            Assert.That(_run.Mana,Is.EqualTo(mana-(_touch ? 0 : _run.RerollCost)));
            Assert.That(_run.FreeMarketLeft,Is.EqualTo(allowance-(_touch ? 1 : 0)));
            Assert.That(Find(Paid).IsInteractable(),Is.False);
            if (_touch) Assert.That(Find(Free).IsInteractable(),Is.False);
            Assert.That(Cost(Find("물약 구매")).text,Is.EqualTo(price.ToString()));
            Row();
            Capture("Spent");
        }

        [Test]
        public void SpentMobileAllowanceLeavesPaidRerollAvailable()
        {
            // The PC fixture must stay free of mobile controls even if a run has the capability.
            _run.EnableMobileRewards();
            typeof(SiegeRun).GetField("_freeMarketUsed",Private).SetValue(_run,_run.FreeMarketLeft);
            Call("Redraw");
            Row();
            Assert.That(Find(Paid).IsInteractable(),Is.True);
            if (!_touch) return;
            var free=Find(Free);
            Assert.That(free.IsInteractable(),Is.False);
            Assert.That(free.transform.Find("FreeRerollTag/FreeRerollsSpent"),Is.Not.Null);
            free.onClick.Invoke();
            Assert.That(_run.Rerolled,Is.False);
            Assert.That(_run.Mana,Is.EqualTo(240));
            Capture("PaidOnly");
        }

        [Test]
        public void SaleRestoresExactPriceAndOldButtonsCannotSpendAgain()
        {
            int price=_run.PotionPriceAt(0),refund=_run.PotionSellPriceAt(0);
            Assert.That(price,Is.GreaterThan(refund));
            Mana(price-refund);
            Call("Redraw");
            var blocked=Find("물약 구매");
            Assert.That(blocked.IsInteractable(),Is.False);
            blocked.onClick.Invoke();
            Assert.That(_run.Mana,Is.EqualTo(price-refund));
            Find("물약 판매 1").onClick.Invoke();
            var sale=Find("판매 확정");
            sale.onClick.Invoke();
            sale.onClick.Invoke();
            Assert.That(_run.Mana,Is.EqualTo(price));
            var stock=Find("물약 구매");
            Assert.That(stock.IsInteractable(),Is.True);
            Assert.That(stock.transform.Find("OldPriceStrike"),Is.Not.Null);
            Assert.That(stock.GetComponentsInChildren<TMP_Text>().Count(t=>t.text==price.ToString()),Is.EqualTo(1));
            Assert.That(Cost(stock).text,Is.EqualTo(price.ToString()));
            var target=(RectTransform)stock.transform.Find("CardAction");
            Assert.That(target.rect.size,Is.EqualTo(new Vector2(112,98)));
            Assert.That(((RectTransform)target.Find("ActionFace")).rect.height,Is.LessThan(target.rect.height));
            Capture("Restored");
            stock.onClick.Invoke();
            stock.onClick.Invoke();
            Assert.That(_run.Mana,Is.Zero);
            Assert.That(_run.Potions,Is.EqualTo(1));
            Assert.That(Find("물약 구매").IsInteractable(),Is.False);
            Assert.That(Find("물약 구매").transform.Find("OldPriceStrike"),Is.Null);
        }

        [UnityTest]
        public IEnumerator OnlyInspectedRelicLightsUpAndInspectionNeverSpends()
        {
            var first=Find("Relic0");
            var second=Find("Relic1");
            var rest=second.targetGraphic.color;
            Assert.That(ColorUtility.ToHtmlStringRGB(rest),Is.EqualTo("E0D3FF"));
            var buy=first.transform.Find("BuyStatus").GetComponent<TMP_Text>();
            buy.ForceMeshUpdate();
            Assert.That(ColorUtility.ToHtmlStringRGB(buy.color),Is.EqualTo("1E0E36"));
            Assert.That(buy.isTextOverflowing || buy.isTextTruncated,Is.False);
            Assert.That(buy.fontSize,Is.GreaterThanOrEqualTo(27f));
            var snapshot=_run.CaptureProgress();
            var pointer=new PointerEventData(EventSystem.current){position=first.transform.position};
            if (_touch) first.GetComponent<SiegePointer>().OnPointerClick(pointer);
            else first.OnPointerEnter(pointer);
            float until=Time.unscaledTime+.2f;
            do { yield return null; Call("AnimateChoiceFocus"); } while(Time.unscaledTime<until);
            Assert.That(ColorUtility.ToHtmlStringRGB(first.targetGraphic.color),Is.EqualTo("98FFD8"));
            Assert.That(second.targetGraphic.color,Is.EqualTo(rest));
            Assert.That(_run.CaptureProgress(),Is.EqualTo(snapshot));
            if (_touch)
            {
                Assert.That(first.transform.localScale,Is.EqualTo(second.transform.localScale));
                Call("HideTip");
            }
            else first.OnPointerExit(pointer);
            Capture("Focus");
            until=Time.unscaledTime+.2f;
            do { yield return null; Call("AnimateChoiceFocus"); } while(Time.unscaledTime<until);
            Assert.That(first.targetGraphic.color,Is.EqualTo(rest));
            int id=_run.Offer[0],mana=_run.Mana,price=_run.RelicPrice(id);
            first.onClick.Invoke();
            second.onClick.Invoke();
            Assert.That(_run.BoughtRelic,Is.True);
            Assert.That(_run.Mana,Is.EqualTo(mana-price));
            Assert.That(_run.Relics.Last(),Is.EqualTo(id));
            Assert.That(Find(Paid),Is.Null);
            if (_touch) Assert.That(Find(Free).IsInteractable(),Is.False);
        }
        private void Capture(string stage)
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            int w=_touch ? 800 : 1600, h=_touch ? 360 : 900;
            var canvas=_screen.GetComponentInChildren<Canvas>();
            var previous=RenderTexture.active;
            var camera=new GameObject("Market capture").AddComponent<Camera>();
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
                var safe=new Rect(_touch ? 32 : 0,0,_touch ? w-64 : w,h);
                Call("FitViewport",safe,new Vector2(w,h));
                Canvas.ForceUpdateCanvases();
                var corners=new Vector3[4];
                foreach(var button in _screen.GetComponentsInChildren<Button>())
                {
                    if (button.name is not (Free or Paid or "지나가기" or "물약 1병 받기" or
                        "물약 구매" or "물약 구매 2" or "물약 구매 3")) continue;
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    foreach(var point in corners)
                        Assert.That(safe.Contains(RectTransformUtility.WorldToScreenPoint(camera,point)),Is.True,button.name);
                }
                camera.Render();
                RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,w,h),0,0);
                image.Apply();
                string file="V32-04-"+(_touch ? "Touch-" : "PC-")+stage+".png";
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
