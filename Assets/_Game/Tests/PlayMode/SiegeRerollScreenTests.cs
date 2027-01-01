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
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeRerollScreenTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static bool Touch => UnityEngine.Application.isMobilePlatform ||
            System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private GameObject _host;
        private SiegeScreen _screen;
        private Canvas _canvas;
        private string _json;

        private T Read<T>(string field) => (T)typeof(SiegeScreen).GetField(field, Private).GetValue(_screen);
        private void Set(string field, object value) => typeof(SiegeScreen).GetField(field, Private).SetValue(_screen, value);
        private void Invoke(string name, params object[] args) => typeof(SiegeScreen).GetMethod(name, Private).Invoke(_screen, args);
        private Button Find(string name) => _canvas.GetComponentsInChildren<Button>().SingleOrDefault(b => b.name == name);
        private static string[] Texts(Component root) => root.GetComponentsInChildren<TMP_Text>()
            .Where(t => t.isActiveAndEnabled).Select(t => t.text).ToArray();
        private static string Amount(Component root, string id) =>
            root.GetComponentsInChildren<TMP_Text>().Single(t => t.name == id && t.isActiveAndEnabled).text;

        [UnitySetUp]
        public IEnumerator Create()
        {
            if (!UnityEngine.Application.isBatchMode)
                Assert.Ignore("Use batch mode so reroll tests do not touch the player's codex.");
            _host = new GameObject("Reroll test");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen = _host.AddComponent<SiegeScreen>();
            _canvas = _host.GetComponentInChildren<Canvas>();
            _json = Resources.Load<TextAsset>("SiegeBalance").text;
            Set("_desktop", !Touch);
            Set("_coach", false);
            Invoke("Fit");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_host) Object.Destroy(_host);
            yield return null;
        }

        private void Bind(SiegeRun run)
        {
            Set("_run", run);
            Invoke("Redraw");
            Canvas.ForceUpdateCanvases();
        }

        private SiegeRun Shop(int seed)
        {
            var run = SiegeRun.Create(seed, _json);
            run.Choose(run.Offer[0]);
            for (int wave = 1; wave < 5; wave++)
            {
                run.Reveal(-1);
                run.Fight();
                run.Tick(120);
            }
            Assert.That(run.Wave, Is.EqualTo(5));
            Assert.That(run.IsMarket, Is.True);
            Assert.That(run.Mana, Is.GreaterThanOrEqualTo(run.CurrentPotionPrice + run.RelicPrice(run.Offer[0])));
            return run;
        }

        private Button CheckButton(string name, bool enabled = true)
        {
            var b = Find(name);
            Assert.That(b, Is.Not.Null, name);
            Assert.That(b.IsInteractable(), Is.EqualTo(enabled), name);
            return b;
        }

        private PointerEventData Aim(Button button, bool body = false)
        {
            string name = button.name;
            Canvas.ForceUpdateCanvases();
            var area = (RectTransform)button.transform.Find("CardAction");
            var rect = !body && area ? area : (RectTransform)button.transform;
            var pointer = new PointerEventData(EventSystem.current)
            {
                pointerId = Touch ? 0 : -1,
                button = PointerEventData.InputButton.Left,
                eligibleForClick = true,
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            pointer.pressPosition = pointer.position;
            var hits = new List<RaycastResult>();
            _canvas.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null || hits.Count > 0)
            {
                Assert.That(hits, Is.Not.Empty, $"{name} at {pointer.position}, depth={button.targetGraphic.depth}");
                pointer.pointerPressRaycast = pointer.pointerCurrentRaycast = hits[0];
                Assert.That(hits[0].gameObject.GetComponentInParent<Button>(), Is.EqualTo(button),
                    name + " covered by " + hits[0].gameObject.name);
            }
            return pointer;
        }

        private void RejectBodyGestures(Button button)
        {
            var area = (RectTransform)button.transform.Find("CardAction");
            Assert.That(area, Is.Not.Null, button.name);
            var run = Read<SiegeRun>("_run");
            var state = run.CaptureProgress();
            var body = Aim(button, true);
            Assert.That(RectTransformUtility.RectangleContainsScreenPoint(area, body.position), Is.False);
            int commits = 0;
            void Committed() => commits++;
            button.onClick.AddListener(Committed);
            foreach (var path in new[] { (true, true), (true, false), (false, true) })
            {
                var pointer = Aim(button, path.Item1);
                var release = Aim(button, path.Item2);
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
                pointer.position = release.position;
                pointer.pointerCurrentRaycast = release.pointerCurrentRaycast;
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
                // A late click can still be dispatched after the release was cancelled.
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                Assert.That(commits, Is.Zero, button.name + " committed a body gesture " + path);
                Assert.That(run.CaptureProgress(), Is.EqualTo(state));
            }
            button.onClick.RemoveListener(Committed);
        }

        private IEnumerator Press(string name, bool enabled = true, bool repeat = false)
        {
            var button = CheckButton(name, enabled);
            float first = (float)typeof(SiegeButton).GetField("EarliestPress", Private).GetValue(button);
            Assert.That(first - Time.unscaledTime, Is.LessThan(3), name);
            while (Time.unscaledTime < first) yield return null;
            if (enabled && (name.StartsWith("Relic") || name.StartsWith("물약 구매") || name.StartsWith("무료 물약 선택")))
                RejectBodyGestures(button);
            var pointer = Aim(button);
            var staleCard = repeat ? CheckButton("Relic0") : null;
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            if (repeat)
            {
                // A second finger may release on a button retired in this frame.
                button.onClick.Invoke();
                staleCard.onClick.Invoke();
            }
            yield return null;
        }

        private const string Reroll="다시 뽑기";

        [UnityTest]
        public IEnumerator FreePotionRequiresPressAndReleaseOnItsOwnTakeButton()
        {
            var run = Shop(26);
            if (Touch) run.EnableMobileRewards();
            Bind(run);
            yield return null;
            if (!Touch)
            {
                Assert.That(Find("물약 1병 받기"), Is.Null);
                yield break;
            }
            int mana = run.Mana;
            var expected = run.ShopPotionAt(1);
            yield return Press("물약 1병 받기");
            for (int slot = 1; slot <= 3; slot++)
            {
                var card = CheckButton("무료 물약 선택 " + slot);
                var area = (RectTransform)card.transform.Find("CardAction");
                Assert.That(area.rect.size, Is.EqualTo(new Vector2(358,92)));
                Assert.That(Texts(area), Has.Member("받기"));
                Aim(card);
            }
            yield return Press("무료 물약 선택 2");
            Assert.That(run.FreePotionLeft, Is.Zero);
            Assert.That(run.Mana, Is.EqualTo(mana));
            Assert.That(run.PotionAt(1), Is.EqualTo(expected));
            Assert.That(Enumerable.Range(0,3).Select(run.BoughtPotionAt), Is.EqualTo(new[] { false, true, false }));
            Assert.That(Find("무료 물약 선택 2"), Is.Null);
            CheckButton("물약 1병 받기", false);
        }

        private void CheckRefresh(SiegeRun run, bool enabled)
        {
            Assert.That(run.IsMarket && !run.IsPractice && !run.BoughtRelic,Is.True);
            Assert.That(run.CanReroll,Is.EqualTo(enabled));
            var button=CheckButton(Reroll,enabled);
            if (run.Rerolled)
            {
                Assert.That(Texts(button),Has.Member("다시 뽑기 완료"));
                Assert.That(button.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="ManaCost"),Is.False);
            }
            else Assert.That(Amount(button,"ManaCost"),Is.EqualTo("20"));
            Assert.That(Amount(_canvas,"ManaBalance"),Is.EqualTo(run.Mana.ToString()));
            foreach (var text in button.GetComponentsInChildren<TMP_Text>())
            {
                text.ForceMeshUpdate();
                Assert.That(text.isTextOverflowing || text.isTextTruncated,Is.False,text.text);
            }
            for (int i=0;i<3;i++)
            {
                int id=run.Offer[i];
                var card=CheckButton("Relic"+i,run.Mana>=run.RelicPrice(id));
                string icon=id is >=40 and <=43 ? "Relics/Suit"+(id-40) : "Relics/"+id;
                Assert.That(card.GetComponentsInChildren<Image>().Any(img=>img.name==icon),Is.True);
                Assert.That(Amount(card,"ManaCost"),Is.EqualTo(run.RelicPrice(id).ToString()));
                Assert.That(Texts(card).Contains("-25%"),Is.EqualTo(run.SaleSlot==i));
            }
        }

        [UnityTest]
        public IEnumerator OneRerollReplacesOnlyRelicsAndKeepsDiscountAndPurchasedPotion()
        {
            foreach (int seed in new[] { 26,12 })
            {
                var run=Shop(seed);
                int sale=run.SaleSlot;
                Assert.That(sale,Is.EqualTo(seed==26 ? 3 : 0));
                Bind(run);
                yield return null;
                CheckRefresh(run,true);
                if (seed==26) yield return Capture("RerollBefore");
                yield return Press("물약 구매 2");
                Assert.That(run.BoughtPotionAt(1),Is.True);
                CheckRefresh(run,true);
                var potions=Enumerable.Range(0,3).Select(run.ShopPotionAt).ToArray();
                var prices=Enumerable.Range(0,3).Select(run.PotionPriceAt).ToArray();
                var old=run.Offer.ToArray();
                var owned=run.Relics.ToArray();
                int mana=run.Mana;
                yield return Press(Reroll,repeat:true);
                Assert.That(run.Rerolled,Is.True);
                Assert.That(run.Mana,Is.EqualTo(mana-20));
                Assert.That(run.Offer.Count,Is.EqualTo(3));
                Assert.That(run.Offer.Distinct().Count(),Is.EqualTo(3));
                Assert.That(run.Offer.Intersect(old),Is.Empty);
                var replacement=run.Offer.ToArray();
                CheckRefresh(run,false);
                if (seed==26) yield return Capture("RerollAfter");
                yield return Press(Reroll,false);
                Assert.That(run.Mana,Is.EqualTo(mana-20));
                Assert.That(run.Offer,Is.EqualTo(replacement));
                Assert.That(run.Relics,Is.EqualTo(owned));
                Assert.That(run.SaleSlot,Is.EqualTo(sale));
                Assert.That(Enumerable.Range(0,3).Select(run.ShopPotionAt),Is.EqualTo(potions));
                Assert.That(Enumerable.Range(0,3).Select(run.PotionPriceAt),Is.EqualTo(prices));
                Assert.That(run.PotionAt(1),Is.EqualTo(potions[1]));
                Assert.That(Texts(CheckButton("물약 구매 2",false)),Has.Member("품절"));
                Assert.That(Texts(CheckButton("물약 구매")).Contains("-25%"),Is.EqualTo(sale==3));
                int cost=run.RelicPrice(replacement[0]);
                yield return Press("Relic0");
                Assert.That(run.Relics.Last(),Is.EqualTo(replacement[0]));
                Assert.That(run.Mana,Is.EqualTo(mana-20-cost));
                Assert.That(Find(Reroll),Is.Null);
            }
        }

        [UnityTest]
        public IEnumerator RerollButtonRequiresTwentyManaAndDisappearsAfterPurchase()
        {
            var run=Shop(26);
            var old=run.Offer.ToArray();
            foreach (int mana in new[] {19,20})
            {
                typeof(SiegeRun).GetProperty("Mana").SetValue(run,mana);
                Bind(run);
                yield return null;
                CheckRefresh(run,mana==20);
                yield return Press(Reroll,mana==20);
                Assert.That(run.Mana,Is.EqualTo(mana==20 ? 0 : 19));
                if (mana==19) Assert.That(run.Offer,Is.EqualTo(old));
                else Assert.That(run.Offer.Intersect(old),Is.Empty);
                CheckRefresh(run,false);
            }
            run=Shop(12);
            Bind(run);
            // The replacement canvas needs a rendered frame to publish its new raycast depths.
            yield return null;
            yield return Press("Relic1");
            Assert.That(run.BoughtRelic && !run.Rerolled,Is.True);
            Assert.That(Find(Reroll),Is.Null);
        }

        private void CheckRelicPrices(SiegeRun run)
        {
            Assert.That(Amount(_canvas,"ManaBalance"),Is.EqualTo(run.Mana.ToString()));
            for (int i=0;i<3;i++)
            {
                int price=run.RelicPrice(run.Offer[i]);
                bool ready=run.Mana>=price;
                var card=CheckButton("Relic"+i,ready);
                var status=card.transform.Find("BuyStatus").GetComponent<TMP_Text>();
                var cost=card.transform.Find("Price/ManaCost").GetComponent<TMP_Text>();
                var gem=card.transform.Find("Price/Mana").GetComponent<Image>();
                var band=card.transform.Find("CardAction").GetComponent<Image>();
                Assert.That(band.rectTransform.rect.size,Is.EqualTo(new Vector2(354,88)));
                Assert.That(band.transform.Find("ActionFace")!=null,Is.EqualTo(ready));
                Assert.That(status.text,Is.EqualTo(ready ? "구매" : "부족"),card.name);
                Assert.That(cost.text,Is.EqualTo(price.ToString()),card.name);
                Assert.That(ColorUtility.ToHtmlStringRGB(status.color),Is.EqualTo(ready ? "401C23" : "FFACA9"));
                Assert.That(ColorUtility.ToHtmlStringRGB(cost.color),Is.EqualTo(ready ? "B3F3FF" : "FFACA9"));
                Assert.That(ColorUtility.ToHtmlStringRGB(gem.color),Is.EqualTo(ready ? "FFFFFF" : "AC95A0"));
                Assert.That(ColorUtility.ToHtmlStringRGB(band.color),Is.EqualTo(ready ? "FFFFFF" : "9E89AE"));
                Assert.That(Texts(card).Contains("-25%"),Is.EqualTo(i==run.SaleSlot));
                if (!Touch)
                {
                    int shade=card.transform.Find("OfferDim").GetSiblingIndex();
                    Assert.That(band.transform.GetSiblingIndex(),Is.GreaterThan(shade));
                    Assert.That(status.transform.GetSiblingIndex(),Is.GreaterThan(shade));
                    Assert.That(cost.transform.parent.GetSiblingIndex(),Is.GreaterThan(shade));
                }
            }
        }

        [UnityTest]
        public IEnumerator SellingAPotionEnablesTheSideCardWithoutHoverFromTheOldConfirmButton()
        {
            // Exercise both the discounted left card and a regular right card at exact affordability.
            foreach (int seed in new[] {12,26})
            {
                var run=Shop(seed);
                int slot=seed==12 ? 0 : 2;
                string selected="Relic"+slot;
                int id=run.Offer[slot], price=run.RelicPrice(id), refund=run.PotionSellPriceAt(0);
                Assert.That(refund,Is.Positive.And.LessThan(price));
                typeof(SiegeRun).GetProperty(nameof(SiegeRun.Mana)).SetValue(run,price-refund);
                Bind(run);
                yield return null;
                CheckRelicPrices(run);
                yield return Press(selected,false);
                Assert.That(run.BoughtRelic,Is.False);
                Assert.That(run.Mana,Is.EqualTo(price-refund));
                yield return Press("물약 판매 1");
                Vector2 position=Aim(CheckButton("판매 확정")).position;
                var mouse=Touch ? null : InputSystem.AddDevice<Mouse>();
                try
                {
                    while (Time.unscaledTime<Read<float>("_protectUntil")) yield return null;
                    if (!Touch) mouse.MakeCurrent();
                    yield return Press("판매 확정");
                    Assert.That(run.PotionAt(0),Is.EqualTo(SiegePotion.None));
                    Assert.That(run.Mana,Is.EqualTo(price));
                    var middle=Find("Relic1");
                    PointerEventData OverMiddle(Vector2 point)
                    {
                        Canvas.ForceUpdateCanvases();
                        var pointer=new PointerEventData(EventSystem.current) {position=point,pointerId=Touch ? 0 : -1};
                        var hits=new List<RaycastResult>();
                        _canvas.GetComponent<GraphicRaycaster>().Raycast(pointer,hits);
                        Assert.That(hits,Is.Not.Empty,$"Seed {seed} at {point}");
                        pointer.pointerCurrentRaycast=hits[0];
                        Assert.That(hits[0].gameObject.GetComponentInParent<Button>(),Is.SameAs(middle),
                            $"Seed {seed} hit {hits[0].gameObject.name} at {point}");
                        return pointer;
                    }
                    var pointer=OverMiddle(position);
                    ExecuteEvents.ExecuteHierarchy(pointer.pointerCurrentRaycast.gameObject,pointer,ExecuteEvents.pointerEnterHandler);
                    if (!Touch)
                    {
                        Assert.That(Read<int>("_hoveredChoice"),Is.EqualTo(1));
                        Assert.That(Read<Vector2?>("_salePointer"),Is.EqualTo(Mouse.current.position.ReadValue()));
                    }
                    yield return new WaitForSecondsRealtime(.16f);
                    CheckRelicPrices(run);
                    for (int i=0;i<3;i++)
                    {
                        var card=Find("Relic"+i);
                        Assert.That(card.transform.localScale.x,Is.EqualTo(.935f).Within(.003f),card.name);
                        var dim=card.transform.Find("OfferDim");
                        if (Touch) Assert.That(dim,Is.Null);
                        else Assert.That(dim.GetComponent<Image>().color.a,Is.EqualTo(0f).Within(.01f),card.name);
                    }
                    if (seed==12) yield return Capture("ResaleReady");
                    if (!Touch)
                    {
                        // The lock belongs to the old position only. Ordinary hover must resume on motion.
                        var moved=position+Vector2.right*8;
                        // The batch editor has no Game view cursor. Apply the same displacement
                        // to the captured origin while raycasting the actual two screen positions.
                        Set("_salePointer",Mouse.current.position.ReadValue()-(moved-position));
                        var next=OverMiddle(moved);
                        ExecuteEvents.ExecuteHierarchy(next.pointerCurrentRaycast.gameObject,next,ExecuteEvents.pointerEnterHandler);
                        Assert.That(Read<int>("_hoveredChoice"),Is.EqualTo(1),"Pointer left the middle card");
                        yield return new WaitForSecondsRealtime(.16f);
                        Assert.That(Read<Vector2?>("_salePointer"),Is.Null,"Movement should unlock ordinary hover");
                        Assert.That(Read<int>("_hoveredChoice"),Is.EqualTo(1));
                        Assert.That(middle.transform.localScale.x,Is.EqualTo(.935f*1.05f).Within(.003f),$"Seed {seed}");
                        foreach (var side in new[] {Find("Relic0"),Find("Relic2")})
                        {
                            Assert.That(side.transform.localScale.x,Is.EqualTo(.935f*.96f).Within(.003f));
                            Assert.That(side.transform.Find("OfferDim").GetComponent<Image>().color.a,
                                Is.EqualTo(.36f).Within(.01f));
                        }
                        CheckRelicPrices(run);
                    }
                    yield return Press(selected);
                    Assert.That(run.BoughtRelic,Is.True);
                    Assert.That(run.Relics.Last(),Is.EqualTo(id));
                    Assert.That(run.Mana,Is.Zero);
                    Assert.That(Amount(_canvas,"ManaBalance"),Is.EqualTo("0"));
                    Assert.That(Texts(CheckButton(selected,false)),Has.Member("구매 완료"));
                }
                finally
                {
                    if (mouse!=null) InputSystem.RemoveDevice(mouse);
                }
            }
        }

        [UnityTest]
        public IEnumerator PracticeOffersNeverIncludeReroll()
        {
            var run=SiegeRun.CreatePractice(_json);
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            run.Upgrade(3);
            run.Fight();
            run.UsePotion(0);
            run.Tick(120f);
            Assert.That(run.EliteReward,Is.True);
            run.Choose(run.Offer[0]);
            Assert.That(run.IsPractice && run.IsMarket,Is.True);
            Bind(run);
            yield return null;
            CheckButton("Relic0");
            Assert.That(Find(Reroll),Is.Null);
        }

        [UnityTest]
        public IEnumerator RelicFocusFollowsDesktopPointerAndTouchStillSelectsOnce()
        {
            var opening=SiegeRun.Create(26,_json);
            var market=Shop(26);
            var reward=SiegeRun.Create(32,_json,null,3);
            reward.Choose(43);
            for (int i=1;i<=10;i++)
            {
                if (reward.IsMarket) reward.Choose(reward.Offer[0]);
                reward.Reveal(-1);
                if (reward.Mana>=reward.UpgradeCost(3)+(i%5==4 ? 70 : 0)) reward.Upgrade(3);
                reward.Fight();
                reward.Tick(120f);
            }
            Assert.That(reward.EliteReward,Is.True);
            foreach (var run in new[] {opening,market,reward})
            {
                Bind(run);
                yield return null;
                if (run.IsMarket) CheckRefresh(run,true);
                else Assert.That(Find(Reroll),Is.Null);
                int before=run.Relics.Count, selected=run.Offer[0], mana=run.Mana, cost=run.RelicPrice(selected);
                var card=CheckButton("Relic0");
                if (!run.IsMarket)
                {
                    var select = (RectTransform)card.transform.Find("CardAction");
                    Assert.That(select.rect.size, Is.EqualTo(new Vector2(338,88)));
                    Assert.That(Texts(card), Has.Member("선택"));
                }
                float scale=run.IsMarket ? .935f : 1f;
                if (!Touch)
                {
                    var pointer=Aim(card, true);
                    ExecuteEvents.Execute(card.gameObject,pointer,ExecuteEvents.pointerEnterHandler);
                    yield return new WaitForSecondsRealtime(.16f);
                    CheckFocus(scale,true);
                    yield return Capture(run.IsMarket ? "HoverShop" : run.EliteReward ? "HoverElite" : "HoverOpening");
                    ExecuteEvents.Execute(card.gameObject,pointer,ExecuteEvents.pointerExitHandler);
                    yield return new WaitForSecondsRealtime(.16f);
                    CheckFocus(scale,false);
                }
                else
                {
                    Assert.That(card.transform.localScale.x,Is.EqualTo(scale).Within(.001f));
                    Assert.That(card.transform.Find("OfferDim"),Is.Null);
                }
                Assert.That(run.Relics.Count,Is.EqualTo(before));
                Assert.That(run.Mana,Is.EqualTo(mana));
                yield return Press("Relic0");
                Assert.That(run.Relics.Count,Is.EqualTo(before+1));
                Assert.That(run.Relics.Last(),Is.EqualTo(selected));
                Assert.That(run.Mana,Is.EqualTo(mana-cost));
                Assert.That(Find(Reroll),Is.Null);
            }
        }

        private void CheckFocus(float scale,bool hover)
        {
            for (int slot=0;slot<3;slot++)
            {
                var card=CheckButton("Relic"+slot);
                float expected=scale*(!hover ? 1 : slot==0 ? 1.05f : .96f);
                Assert.That(card.transform.localScale.x,Is.EqualTo(expected).Within(.003f));
                Assert.That(card.transform.localScale.y,Is.EqualTo(expected).Within(.003f));
                if (slot>0)
                {
                    var previous=(RectTransform)Find("Relic"+(slot-1)).transform;
                    var current=(RectTransform)card.transform;
                    Assert.That(previous.anchoredPosition.x+previous.rect.width*previous.localScale.x*.5f,
                        Is.LessThan(current.anchoredPosition.x-current.rect.width*current.localScale.x*.5f));
                }
                var dim=card.GetComponentsInChildren<Image>(true).Single(i=>i.name=="OfferDim");
                Assert.That(dim.raycastTarget,Is.False);
                Assert.That(dim.color.a,Is.EqualTo(hover && slot>0 ? .36f : 0).Within(.01f));
                if (hover && slot>0)
                {
                    Assert.That(dim.isActiveAndEnabled,Is.True);
                    Assert.That(dim.color.r+dim.color.g+dim.color.b,Is.LessThan(.01f));
                }
            }
        }

        private IEnumerator Capture(string stage)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            int w = Touch ? 844 : 1920, h = Touch ? 390 : 1080;
            var camera = new GameObject("Reroll capture").AddComponent<Camera>();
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
                    (Touch ? "Touch-" : "PC-") + stage + ".png");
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
