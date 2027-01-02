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
    public sealed class SiegeMarketArtTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private SiegeScreen _screen;
        private SiegeRun _run;
        private bool _touch;
        private string _json;
        private int Width => _touch ? 800 : 1600;
        private int Height => _touch ? 360 : 900;
        private T Read<T>(string key) => (T)typeof(SiegeScreen).GetField(key,Private).GetValue(_screen);
        private void Set(string key,object value) => typeof(SiegeScreen).GetField(key,Private).SetValue(_screen,value);
        private void Call(string key,params object[] args) => typeof(SiegeScreen).GetMethod(key,Private).Invoke(_screen,args);
        private Button Find(string name) => _screen.GetComponentsInChildren<Button>().Single(b=>b.name==name);
        private void Tap(string name) => Find(name).onClick.Invoke();

        [SetUp]
        public void Open()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Use isolated batch saves.");
            var root=new GameObject("Market art");
            if (!Object.FindAnyObjectByType<AudioListener>()) root.AddComponent<AudioListener>();
            _screen=root.AddComponent<SiegeScreen>();
            _screen.enabled=false;
            _touch=UnityEngine.Application.isMobilePlatform ||
                System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
            _json=Read<string>("_json");
            Set("_desktop",!_touch);
            Set("_coach",false);
            Set("_sound",false);
            Set("_music",false);
            Call("Fit");
        }

        [TearDown]
        public void Close()
        {
            if (_screen) Object.DestroyImmediate(_screen.gameObject);
        }

        private void Fit()
        {
            Call("FitViewport",new Rect(_touch ? 32 : 0,0,_touch ? Width-64 : Width,Height),new Vector2(Width,Height));
            Canvas.ForceUpdateCanvases();
        }

        private void Show()
        {
            Set("_run",_run);
            Call("Redraw");
            Fit();
        }

        private void Market()
        {
            _run=SiegeRun.Create(26,_json).EnableAdventures().EnableVeterans();
            _run.Choose(_run.Offer[0]);
            for(int i=1;i<5;i++) { _run.Reveal(-1); _run.Fight(); _run.Tick(120); }
            Assert.That(_run.IsMarket,Is.True);
            if (_touch) _run.EnableMobileRewards();
        }

        private static Rect Box(Transform target)
        {
            var corners=new Vector3[4];
            ((RectTransform)target).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners.Min(p=>p.x),corners.Min(p=>p.y),corners.Max(p=>p.x),corners.Max(p=>p.y));
        }

        private static PointerEventData Point(Transform target) => new(EventSystem.current)
        {
            position=RectTransformUtility.WorldToScreenPoint(null,target.position),eligibleForClick=true,pointerId=1
        };

        private void Inspect(Transform target)
        {
            var point=Point(target);
            ExecuteEvents.Execute(target.gameObject,point,ExecuteEvents.pointerEnterHandler);
            if (_touch)
            {
                ExecuteEvents.Execute(target.gameObject,point,ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(target.gameObject,point,ExecuteEvents.pointerUpHandler);
                if (point.eligibleForClick) ExecuteEvents.Execute(target.gameObject,point,ExecuteEvents.pointerClickHandler);
            }
            else Call("ShowTip",point.position);
            Assert.That(Read<RectTransform>("_inspecting"),Is.SameAs(target));
            Call("AnimateChoiceFocus");
            Canvas.ForceUpdateCanvases();
            var hint=Read<TMP_Text>("_hint");
            hint.ForceMeshUpdate();
            Assert.That(hint.isTextOverflowing || hint.isTextTruncated,Is.False,hint.text);
        }

        [TestCase("Opening")]
        [TestCase("Reward")]
        [TestCase("Shop")]
        public void InspectingEachDrawingAndTagLeavesEveryActionVisible(string page)
        {
            if (page=="Opening")
            {
                _run=SiegeRun.Create(26,_json).EnableAdventures();
                if (_touch) _run.EnableMobileRewards();
            }
            else Market();
            if (page=="Reward")
            {
                typeof(SiegeRun).GetProperty("Wave").SetValue(_run,10);
                typeof(SiegeRun).GetProperty("EliteReward").SetValue(_run,true);
            }
            var stock=(List<int>)typeof(SiegeRun).GetField("_offer",Private).GetValue(_run);
            stock.Clear();
            stock.AddRange(new[]{33,6,13});
            Show();
            var before=_run.CaptureProgress();
            for (int i=0;i<3;i++)
            {
                var card=Find("Relic"+i).transform;
                foreach (var target in new[]{card,card.Find("SynergyTag0"),card.Find("SynergyTag1")})
                {
                    Inspect(target);
                    var panel=Read<RectTransform>("_tipBox");
                    var tip=Box(panel);
                    Assert.That(panel.GetComponent<Image>().raycastTarget,Is.EqualTo(_touch));
                    foreach(var button in _screen.GetComponentsInChildren<Button>())
                        Assert.That(tip.Overlaps(Box(button.transform)),Is.False,button.name);
                    for (int j=0;j<3;j++)
                    {
                        var candidate=(RectTransform)Find("Relic"+j).transform;
                        var frame=Box(candidate);
                        // Include the maximum hover zoom even on the very first frame.
                        float zoom=_touch ? 1 : (_run.IsMarket ? .935f : 1)*1.05f/candidate.localScale.x;
                        Assert.That(frame.center.y+frame.height*zoom*.5f,Is.LessThan(tip.yMin),candidate.name);
                    }
                    if(i==1 && target==card) Capture(page);
                    if (_touch) panel.GetComponent<SiegePointer>().OnPointerClick(Point(panel));
                    else ExecuteEvents.Execute(target.gameObject,Point(target),ExecuteEvents.pointerExitHandler);
                    Assert.That(panel.gameObject.activeInHierarchy,Is.False);
                    Assert.That(_run.CaptureProgress(),Is.EqualTo(before));
                }
            }
        }

        [TestCase(0)]
        [TestCase(3)]
        public void DiscountAndAmountFollowTheStockAcrossSaleAndReroll(int slot)
        {
            Market();
            typeof(SiegeRun).GetProperty("SaleSlot").SetValue(_run,slot);
            int Cost() => slot==0 ? _run.RelicPrice(_run.Offer[0]) : _run.PotionPriceAt(0);
            var name=slot==0 ? "Relic0" : "물약 구매";
            void Check()
            {
                var buy=Find(name);
                var tag=buy.transform.Find("SaleBadge");
                var price=buy.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="ManaCost");
                price.ForceMeshUpdate();
                Assert.That(tag,Is.Not.Null);
                Assert.That(tag.GetComponentInChildren<TMP_Text>().text,Is.EqualTo("-25%"));
                Assert.That(Box(tag).yMin,Is.GreaterThan(Box(buy.transform.Find("CardAction")).yMax));
                Assert.That(price.text,Is.EqualTo(Cost().ToString()));
                Assert.That(price.fontSize,Is.GreaterThan(30));
                Assert.That(price.isTextOverflowing || price.isTextTruncated,Is.False);
                Assert.That(buy.IsInteractable(),Is.EqualTo(_run.Mana>=Cost()));
                Assert.That(Read<TMP_Text>("_mana").text,Is.EqualTo(_run.Mana.ToString()));
            }
            typeof(SiegeRun).GetProperty("Mana").SetValue(_run,Cost()-_run.PotionSellPriceAt(0));
            Show();
            Check();
            Tap("물약 판매 1");
            Tap("판매 확정");
            Fit();
            Assert.That(_run.Mana,Is.EqualTo(Cost()));
            Check();
            Capture(slot==0 ? "RelicSale" : "PotionSale");
            typeof(SiegeRun).GetProperty("Mana").SetValue(_run,240);
            Show();
            Tap(_touch ? "무료 다시 뽑기" : "다시 뽑기");
            Fit();
            Assert.That(_run.Rerolled,Is.True);
            Check();
            // This synchronous fixture stays in the redraw frame. Model the next deliberate
            // press after the new button's debounce interval, without bypassing its pointer path.
            var replacement=Find(name);
            typeof(SiegeButton).GetField("EarliestPress",Private).SetValue(replacement,Time.unscaledTime);
            Inspect(replacement.transform);
            Assert.That(Read<RectTransform>("_tipBox").gameObject.activeInHierarchy,Is.True);
            Assert.That(Read<TMP_Text>("_hint").text,Does.Contain("할인 전"));
            Call("HideTip");
            int expected=_run.Mana-Cost();
            Tap(name);
            Assert.That(_run.Mana,Is.EqualTo(expected));
        }

        [Test]
        public void AllJokerRanksRespectSuitBlockPreviewAndCancel()
        {
            _run=SiegeRun.Create(678,_json,null,3).EnableAdventures();
            _run.Choose(_run.Offer[0]);
            ((SiegePotion[])typeof(SiegeRun).GetField("_potions",Private).GetValue(_run))[1]=SiegePotion.Joker;
            typeof(SiegeRun).GetField("_hand",Private).SetValue(_run,new[]{"2h","3d","5c","8s","Ah"});
            Show();
            Tap("한 번에 공개");
            var before=_run.CaptureProgress();
            for(int suit=0;suit<4;suit++)
            {
                Tap("SpecialSlot1");
                Tap("SpecialTarget2");
                Tap("JokerSuit"+suit);
                Fit();
                var suitLabel=_screen.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="JokerChosenSuit");
                Assert.That(suitLabel.text,Is.EqualTo("♥♦♣♠"[suit].ToString()));
                var tiles=new List<Rect>();
                for(int i=0;i<13;i++)
                {
                    int choice=suit*13+i;
                    var button=Find("SpecialChoice"+choice);
                    var rank=button.GetComponentInChildren<TMP_Text>();
                    Assert.That(rank.text,Is.EqualTo(i==8 ? "10" : "23456789TJQKA"[i].ToString()));
                    Assert.That(rank.isTextOverflowing || rank.isTextTruncated,Is.False);
                    var tile=Box(button.transform);
                    Assert.That(tiles.Any(t=>t.Overlaps(tile)) || tile.Overlaps(Box(suitLabel.transform)),Is.False);
                    tiles.Add(tile);
                    bool allowed=_run.CanUseSpecial(1,2,choice);
                    Assert.That(button.IsInteractable(),Is.EqualTo(allowed));
                    button.OnPointerEnter(Point(button.transform));
                    if(!allowed) button.onClick.Invoke();
                    Assert.That(button.transform.Find("ForecastCursor")!=null,Is.EqualTo(allowed));
                }
                Assert.That(tiles.GroupBy(t=>Mathf.RoundToInt(t.center.y)).Select(g=>g.Count()),
                    Is.EqualTo(_touch ? new[]{7,6} : new[]{13}));
                Assert.That(_run.CaptureProgress(),Is.EqualTo(before));
                if(suit==3)
                {
                    Capture("Joker");
                    Tap("SpecialChoice51");
                    Fit();
                    Assert.That(Find("소환 확정").IsInteractable(),Is.True);
                    Assert.That(Find("SpecialChoice51").transform.Find("ForecastCursor"),Is.Not.Null);
                }
                Tap("선택 취소");
                Assert.That(_run.CaptureProgress(),Is.EqualTo(before));
            }
        }

        [Test]
        public void PracticeFingersStayInsideButtonsAtBothEndsOfTheBounce()
        {
            _run=SiegeRun.CreatePractice(_json).EnableAdventures();
            Show();
            CheckFingers(3);
            _run=SiegeRun.CreatePractice(_json).EnableAdventures();
            _run.Choose(_run.Offer[0]);
            _run.ResolveEvent(0);
            for(int card=0;card<5;card++) _run.Reveal(card);
            _run.UseSpecial(1,0,1);
            _run.ConfirmSummon();
            _run.Upgrade(3);
            _run.TogglePotionReservation(0);
            _run.Fight();
            _run.Tick(120);
            _run.Choose(_run.Offer[0]);
            Show();
            CheckFingers(3);
            Capture("BuyRelics");
            Tap("Relic1");
            Set("_fxTime",Read<float>("_fxTime")+1);
            Call("AnimateOffer");
            CheckFingers(3);
            Capture("BuyPotions");
            Tap("물약 구매 2");
            CheckFingers(1);
            Tap("물약 판매 1");
            CheckFingers(1);
        }

        private void CheckFingers(int count)
        {
            Fit();
            Set("_wordsAt",Time.unscaledTime-1);
            Set("_handsAt",Time.unscaledTime-1);
            Call("RefreshCoach");
            Call("AnimateLessonHint");
            var fingers=_screen.GetComponentsInChildren<SiegePracticeGlove>();
            Assert.That(fingers.Length,Is.EqualTo(count));
            foreach(var finger in fingers)
            {
                Assert.That(finger.raycastTarget,Is.False);
                var goal=(RectTransform)typeof(SiegePracticeGlove).GetField("_target",Private).GetValue(finger);
                var button=goal.GetComponentInParent<Button>();
                var action=button.transform.Find("CardAction") ?? button.transform;
                var face=action.Find("ActionFace") ?? action;
                foreach(float lift in new[]{0f,1f})
                {
                    typeof(SiegePracticeGlove).GetMethod("AlignAtLift",Private).Invoke(finger,new object[]{lift});
                    Assert.That(Box(face).Contains(finger.transform.position),Is.True,button.name);
                    var hand=Box(finger.transform);
                    foreach(var label in button.GetComponentsInChildren<TMP_Text>())
                    {
                        if (label.name is not ("BuyStatus" or "ManaCost") && label.text is not ("선택" or "판매 확정")) continue;
                        label.ForceMeshUpdate();
                        var min=label.transform.TransformPoint(label.textBounds.min);
                        var max=label.transform.TransformPoint(label.textBounds.max);
                        Assert.That(hand.Overlaps(Rect.MinMaxRect(min.x,min.y,max.x,max.y)),Is.False,label.text);
                    }
                }
            }
        }

        private void Capture(string stage)
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            var canvas=_screen.GetComponentInChildren<Canvas>();
            var camera=new GameObject("Market art capture").AddComponent<Camera>();
            var previous=RenderTexture.active;
            var target=RenderTexture.GetTemporary(Width,Height,24);
            var image=new Texture2D(Width,Height,TextureFormat.RGB24,false);
            try
            {
                camera.enabled=false;
                camera.orthographic=true;
                camera.orthographicSize=Height*.5f;
                camera.aspect=(float)Width/Height;
                camera.targetTexture=target;
                canvas.renderMode=RenderMode.ScreenSpaceCamera;
                canvas.worldCamera=camera;
                canvas.planeDistance=1;
                Fit();
                camera.Render();
                RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,Width,Height),0,0);
                image.Apply();
                string file=(_touch ? "Touch" : "")+"Market37-"+stage+".png";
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
                Fit();
            }
        }
    }
}
