using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using PokerDungeon.Application.Siege;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PokerDungeon.Presentation.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeScreenTests
    {
        private GameObject _host;
        private Canvas _canvas;

        private static bool TouchLayout => UnityEngine.Application.isMobilePlatform ||
            System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private static string HandResultAction => TouchLayout ? "넘기기" : "전투 시작";

        private SiegeScreen CreateScreen(string name)
        {
            _host = new GameObject(name);
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            var screen = _host.AddComponent<SiegeScreen>();
            // This fixture drives the regular campaign. SiegePracticeTests covers first launch.
            typeof(SiegeScreen).GetField("_practiceDone",BindingFlags.Instance | BindingFlags.NonPublic).SetValue(screen,true);
            if (TouchLayout)
            {
                const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
                typeof(SiegeScreen).GetField("_desktop", flags).SetValue(screen, false);
                typeof(SiegeScreen).GetMethod("Fit", flags).Invoke(screen, null);
                typeof(SiegeScreen).GetMethod("Redraw", flags).Invoke(screen, null);
            }
            _canvas = _host.GetComponentInChildren<Canvas>();
            return screen;
        }

        // Only the opening roll varies. Keep the original deal, shop and combat seeds for each route.
        private static SiegeRun WithOpening(int seed, int relic, IReadOnlyList<int> previous = null)
        {
            var json = Resources.Load<TextAsset>("SiegeBalance").text;
            var profile = new SiegeCodex();
            if (relic == 26 || relic == 28) profile.DiscoverRelic(relic);
            for (int openingSeed = 0; openingSeed <= 1000; openingSeed++)
            {
                var run = SiegeRun.CreateForProfile(seed, json, previous, profile, openingSeed);
                if (run.Offer[0] != relic) continue;
                Debug.Log($"[SiegeOpening] seed={seed}, openingSeed={openingSeed}, relic={relic}");
                return run;
            }
            throw new AssertionException($"No opening with relic {relic} in slot 0 for seed {seed}");
        }

        private static readonly string[] DisplayNames = { "전체화면", "창 모드", "테두리 없는 창 모드" };

        [UnityTest]
        public IEnumerator DesktopScreenModesFromTitleAndInGame()
        {
            var screen = CreateScreen("Siege display menu");
            yield return null;
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            var type = typeof(SiegeScreen);
            var modes = (FullScreenMode[])type.GetField("DisplayModes", flags).GetValue(null);
            Assert.That(modes, Is.EqualTo(new[] { FullScreenMode.ExclusiveFullScreen, FullScreenMode.Windowed, FullScreenMode.FullScreenWindow }));
            var method = type.GetMethod("DisplaySize", flags);
            Vector2Int Size(int i, Vector2Int window) => (Vector2Int)method.Invoke(null, new object[] {i, 1920, 1080, window});
            var desktop = new Vector2Int(1920, 1080);
            var small = new Vector2Int(1280, 720);
            Assert.That(Size(0, small), Is.EqualTo(desktop));
            Assert.That(Size(2, small), Is.EqualTo(desktop));
            Assert.That(Size(1, small), Is.EqualTo(small));
            Assert.That(Size(1, desktop), Is.EqualTo(new Vector2Int(1600, 900)));
            Click("설정");
            Assert.That(FindButton("게임 시작"), Is.Null);
            Assert.That(FindButton("정지"), Is.Null);
            Assert.That(FindButton("계속"), Is.Null);
            foreach (string name in DisplayNames) Assert.That(Ready(name), Is.EqualTo(!TouchLayout), name);
            var common = new[] { "닫기", "음악 켬", "효과음 켬", "첫 안내 켬" };
            Capture("Display", TouchLayout ? common : DisplayNames.Concat(common).ToArray());
            Click("효과음 켬");
            Click("첫 안내 켬");
            Click("닫기");
            AssertSettingsClosed();
            Assert.That(Ready("게임 시작"), Is.True);
            Click("설정");
            Assert.That(Ready("효과음 끔"), Is.True);
            Assert.That(Ready("첫 안내 끔"), Is.True);
            if (TouchLayout)
            {
                Click("닫기");
                Click("게임 시작");
                Click("쉬움");
                AssertText("시작 유물 선택");
                // The campaign now opens settings even before a starting relic is chosen.
                Assert.That(Ready("설정"), Is.True);
                Click("설정");
                Assert.That(Ready("닫기"), Is.True);
                foreach (string name in DisplayNames) Assert.That(Ready(name), Is.False, name);
                Click("닫기");
                AssertText("시작 유물 선택");
                Assert.That(Ready("Relic0"), Is.True);
                Assert.That(VisibleText(), Does.Not.Contain("유물 효과는 이번 판이 끝날 때까지"));
                yield break;
            }
            foreach (int index in new[] {1, 2, 0})
            {
                Click(DisplayNames[index]);
                yield return null;
                Assert.That(FindButton(DisplayNames[index]).transform.Find("SelectedMode"), Is.Not.Null);
                Assert.That(_canvas.GetComponentsInChildren<Image>().Count(i => i.name == "SelectedMode"), Is.EqualTo(1));
            }
            Click("닫기");
            Assert.That(Ready("게임 시작"), Is.True);
            var run = WithOpening(2, 43);
            run.Choose(43);
            BindRun(screen, run);
            Click("Card2");
            var before = run.Cards.ToArray();
            Click("설정");
            Click("테두리 없는 창 모드");
            Click("닫기");
            Assert.That(run.Cards, Is.EqualTo(before));
            Assert.That(Faces().Length, Is.EqualTo(1));
            Assert.That(run.Phase, Is.EqualTo("draw"));
            AssertMana(80);
        }

        [UnityTest]
        public IEnumerator TitleToSecondWaveThroughVisibleControls()
        {
            // PNG encoding during the reveal must not skip the staggered-arrival frames.
            float previous = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = 1f / 30;
                yield return PlayFirstWave();
            }
            finally { Time.captureDeltaTime = previous; }
        }

        private IEnumerator PlayFirstWave()
        {
            var screen = CreateScreen("Siege PlayMode Test");
            yield return null;
            Assert.That(_canvas, Is.Not.Null);
            var title = _canvas.transform.Find("SafeArea/Overlay/TitleMenu");
            Assert.That(title, Is.Not.Null);
            var actions = TouchLayout ? new[] { "게임 시작", "연습 전투", "도감", "전적", "설정" } : new[] { "게임 시작", "연습 전투", "도감", "전적", "설정", "게임 종료" };
            Assert.That(title.GetComponentsInChildren<TMP_Text>().Select(label => label.text),
                Is.EquivalentTo(actions.Append("POKER DUNGEON")));
            var logo = title.GetComponentsInChildren<TMP_Text>().Single(t => t.text == "POKER DUNGEON");
            logo.ForceMeshUpdate();
            Assert.That(logo.isTextOverflowing, Is.False);
            Assert.That(logo.textInfo.lineCount, Is.EqualTo(1));
            Assert.That(logo.preferredWidth, Is.LessThanOrEqualTo(logo.rectTransform.rect.width));
            Assert.That(_canvas.GetComponentsInChildren<Button>().Select(button => button.name), Is.EquivalentTo(actions));
            var start = (RectTransform)FindButton("게임 시작").transform;
            var practice = (RectTransform)FindButton("연습 전투").transform;
            Assert.That(practice.rect.width, Is.EqualTo(start.rect.width));
            Assert.That(practice.anchoredPosition.x, Is.EqualTo(start.anchoredPosition.x));
            Assert.That(practice.anchoredPosition.y + practice.rect.yMax, Is.LessThan(start.anchoredPosition.y + start.rect.yMin));
            var settings = (RectTransform)FindButton("설정").transform;
            var book = (RectTransform)FindButton("도감").transform;
            Assert.That(book.parent, Is.EqualTo(title));
            var history = (RectTransform)FindButton("전적").transform;
            Assert.That(book.anchoredPosition.x + book.rect.xMax, Is.LessThan(history.anchoredPosition.x + history.rect.xMin));
            Assert.That(book.anchoredPosition.y, Is.EqualTo(history.anchoredPosition.y));
            Assert.That(book.anchoredPosition.y + book.rect.yMax, Is.LessThan(practice.anchoredPosition.y + practice.rect.yMin));
            Assert.That(settings.anchoredPosition.y + settings.rect.yMax, Is.LessThan(book.anchoredPosition.y + book.rect.yMin));
            Assert.That(start.parent, Is.EqualTo(title));
            Assert.That(settings.parent, Is.EqualTo(title));
            Assert.That(settings.anchoredPosition.x, Is.EqualTo(TouchLayout ? start.anchoredPosition.x : book.anchoredPosition.x));
            Assert.That(settings.anchoredPosition.y + settings.rect.yMax,
                Is.LessThan(start.anchoredPosition.y + start.rect.yMin));
            if (!TouchLayout)
            {
                var quit = (RectTransform)FindButton("게임 종료").transform;
                Assert.That(quit.anchoredPosition.x + quit.rect.xMin, Is.GreaterThan(settings.anchoredPosition.x + settings.rect.xMax));
            }
            Capture("Title", actions);

            Click("게임 시작");
            Assert.That(FindButton("Relic0"), Is.Null);
            Click("쉬움");
            yield return null;
            AssertText("시작 유물 선택");
            Assert.That(VisibleLabel("FirstHint"), Does.Contain("유물"));
            for (var i = 0; i < 3; i++)
                Assert.That(Ready("Relic" + i), Is.True, $"Relic{i}");
            Capture("Offer", "Relic0", "Relic1", "Relic2");
            var centerCard = (RectTransform)FindButton("Relic1").transform;
            var leftCard = (RectTransform)FindButton("Relic0").transform;
            var rightCard = (RectTransform)FindButton("Relic2").transform;
            float spacing = centerCard.anchoredPosition.x - leftCard.anchoredPosition.x;
            Assert.That(rightCard.anchoredPosition.x - centerCard.anchoredPosition.x, Is.EqualTo(spacing).Within(.1f));
            Assert.That(spacing, Is.GreaterThanOrEqualTo(centerCard.rect.width * 1.2f),
                "Opening relics need at least a fifth of a card of clear space between choices.");
            for (int i=0;i<3;i++)
            {
                var card = FindButton("Relic"+i).transform;
                var tags = card.Cast<Transform>().Where(t=>t.name.StartsWith("SynergyTag")).ToArray();
                Assert.That(tags,Has.Length.EqualTo(2));
                Assert.That(tags.Select(t=>t.Find("SynergyName").GetComponent<TMP_Text>().text).Distinct().Count(),Is.EqualTo(2));
                Assert.That(tags.All(t=>t.Find("SynergyProgress").GetComponent<TMP_Text>().text=="1/2"),Is.True);
            }
            var badge = FindButton("Relic0").transform.Find("SynergyTag0");
            var point = RectTransformUtility.WorldToScreenPoint(null,badge.position);
            var hover = new PointerEventData(EventSystem.current) { position=point, button=PointerEventData.InputButton.Left };
            if(TouchLayout)
                Assert.That(ExecuteEvents.Execute(badge.gameObject,hover,ExecuteEvents.pointerClickHandler),Is.True);
            else
            {
                Assert.That(ExecuteEvents.Execute(badge.gameObject,hover,ExecuteEvents.pointerEnterHandler),Is.True);
                typeof(SiegeScreen).GetMethod("ShowTip",BindingFlags.Instance | BindingFlags.NonPublic).Invoke(screen,new object[]{ point });
            }
            AssertText("2세트");
            AssertText("4세트");
            AssertText("6세트");
            Assert.That(Ready("Relic0"),Is.True);
            CaptureEffect("SynergyHint","Relic0","Relic1","Relic2");
            ExecuteEvents.Execute(badge.gameObject,hover,ExecuteEvents.pointerExitHandler);

            // Exercise the live random offer above, then select a known relic for the exact price and army checks.
            var run = WithOpening(6, 40);
            BindRun(screen, run);
            Click("Relic0");
            Assert.That(run.Relics, Is.EqualTo(new[] { 40 }));
            yield return null;
            Assert.That(VisibleLabel("FirstHint"), Does.Contain("카드"));
            AssertRelicHint();
            Click("족보");
            yield return null;
            AssertText("로열 플러시");
            AssertText("투페어");
            Click("닫기");
            yield return null;
            AssertText("왕국 정찰대");
            AssertUnopenedHand();
            Assert.That(FindButton("닫기"), Is.Null);
            AssertMana(80);
            Assert.That(Ready("전투 시작"), Is.False);
            Capture("Draw", "Card0", "Card1", "Card2", "Card3", "Card4", "족보", "한 번에 공개");

            Click("Card2");
            yield return null;
            AssertText("하이카드");
            Assert.That(VisibleLabel("FirstHint"), Does.Contain("족보"));
            var single = Faces().Single();
            Assert.That(Ready("Card2"), Is.False);
            Assert.That(Ready("Card0"), Is.True);
            Assert.That(Ready("전투 시작"), Is.False);
            AssertMana(80);

            var started = Time.unscaledTime;
            Click("한 번에 공개");
            var army = _canvas.transform.Find("SafeArea/Field").GetComponentsInChildren<Image>()
                .Where(img => Regex.IsMatch(img.name, @"^Units/[hcds][0-9]$")).ToArray();
            Assert.That(army.Select(img => img.name), Is.EquivalentTo(run.Summons.Select(key => "Units/" + key)));
            int initial = army.Count(IsVisible);
            Assert.That(initial, Is.LessThan(army.Length));
            Assert.That(army.Any(img => img.color.a == 0f), Is.True);
            yield return null;
            yield return UntilReady(HandResultAction);
            AssertText("투페어");
            var cards = SummoningFaces();
            Assert.That(cards.Length, Is.EqualTo(5));
            Assert.That(cards[2], Is.EqualTo(single));
            Assert.That(cards.Distinct().Count(), Is.EqualTo(5));
            Assert.That(cards.GroupBy(c => c.Substring(0, c.Length - 1)).Select(g => g.Count()),
                Is.EquivalentTo(new[] { 2, 2, 1 }));
            var suits = cards.Select(c => c.Last()).ToArray();
            Assert.That(suits.Distinct().Count(), Is.EqualTo(4));
            const int summons = 2;
            Assert.That(run.Summons.Count, Is.EqualTo(summons));
            Assert.That(run.SummonCards, Is.EqualTo(run.Cards.GroupBy(c=>c[0]).Where(g=>g.Count()==2).Select(g=>g.First())));
            var actors = _canvas.GetComponentsInChildren<Image>().Where(img => img.name.StartsWith("Units/")).ToArray();
            Assert.That(actors.Length, Is.EqualTo(summons + 4));
            Assert.That(actors.All(img => img.sprite != null), Is.True);
            AssertMana(80);
            for (var i = 0; i < 5; i++)
                Assert.That(Ready("Card" + i), Is.False, $"Card{i} already revealed");

            yield return CheckArrival(run, army, initial, started);
            Assert.That(Faces(), Is.EqualTo(cards), "Preparation must restore the same five faces.");
            if (!TouchLayout) Assert.That(VisibleText(), Does.Contain("여러 아군 선택"));
            Assert.That(VisibleLabel("FirstHint"), Does.Contain("강화"));
            var beast = FindButton("♥ 야수") as SiegeButton;
            Assert.That(beast, Is.Not.Null);
            Assert.That(Ready("♥ 야수"), Is.True);
            AssertServiceTiles(run);
            yield return UntilSpendReady(beast);
            int purchases = 0;
            beast.onClick.AddListener(() => purchases++);
            TapControl(beast, 37, true);
            TapControl(beast, 69, true); // The stat line must never buy an upgrade.
            TapControl(beast, 81, true); // Four logical pixels above the cost boundary.
            yield return null;
            Assert.That(purchases, Is.Zero, "Inspecting must not buy an upgrade.");
            AssertText("공속 +10%");
            AssertText("공격력 +5%");
            AssertText("HP ");
            Canvas.ForceUpdateCanvases();
            var hint = _canvas.transform.Find("SafeArea/Hint").GetComponentInChildren<TMP_Text>();
            var box = (RectTransform)hint.transform.parent;
            var tile = (RectTransform)beast.transform;
            float bottom = tile.InverseTransformPoint(box.TransformPoint(new Vector3(0,box.rect.yMin,0))).y;
            Assert.That(bottom, Is.GreaterThan(tile.rect.yMax + 8), "Details should leave the clan labels visible.");
            AssertFocus(run, 0, "♥ 야수");
            Assert.That(hint.text, Does.Contain("<color=#FF8D98>연타마다 공속 +10%</color>"));
            Capture("Inspect", "♥ 야수", "전투 시작");
            AssertMana(80);
            Assert.That(ButtonText(beast), Does.Contain("Lv. 0"));
            Assert.That(Ready("♥ 야수"), Is.True);
            TapControl(beast, 136, false);
            Assert.That(purchases, Is.EqualTo(1));
            yield return null;
            AssertMana(30);
            Assert.That(ButtonText(FindButton("♥ 야수")), Does.Contain("Lv. 1"));
            AssertManaLabel(FindButton("♥ 야수"), "ManaCost", 70);
            AssertServiceTiles(run);
            Assert.That(Ready("♥ 야수"), Is.False);
            Capture("Prepare", "♥ 야수", "♣ 언데드", "♦ 골렘", "♠ 악마", "전체 회복", "전투 시작");
            var beforeBattle = ActorSizes();
            Click("전투 시작");
            Assert.That(ActorSizes(), Is.EquivalentTo(beforeBattle));
            yield return null;
            Assert.That(Ready("Card0"), Is.False);
            Assert.That(Ready("전투 시작"), Is.False);
            AssertBattleControls();
            foreach (var name in new[] { "♥ 야수", "♣ 언데드", "♦ 골렘", "♠ 악마", "전체 회복" })
                Assert.That(FindButton(name), Is.Null, name);
            Assert.That(VisibleText(), Does.Not.Contain("마왕성 방어 중"));
            Assert.That(VisibleText(), Does.Not.Contain("VS"));
            Assert.That(VisibleLabel("FirstHint"), Does.Contain("자동 전투").And.Contain("물약"));
            AssertMana(run.Mana);
            Capture("Battle", "설정", "일시정지", "1배속");

            Click("설정");
            yield return null;
            Assert.That(Ready("닫기"), Is.True);
            Assert.That(Ready("정지"), Is.True);
            Assert.That(Ready("효과음 켬"), Is.True);
            AssertText("정지");
            AssertText("효과음 켬");
            Assert.That(Ready("첫 안내 켬"), Is.True);
            var options = new[] { "닫기", "정지", "음악 켬", "효과음 켬", "첫 안내 켬" };
            foreach (string name in DisplayNames) Assert.That(Ready(name), Is.EqualTo(!TouchLayout));
            Assert.That(Ready("게임 종료"), Is.True);
            Capture("Settings", (TouchLayout ? options : options.Concat(DisplayNames)).Append("게임 종료").ToArray());
            {
                var before = run.Units.Select(unit => unit.Hp).ToArray();
                Click("게임 종료");
                yield return null;
                Assert.That(Ready("정지"), Is.False);
                Capture("Quit", "취소", "종료");
                Click("취소");
                Assert.That(Ready("정지"), Is.True);
                Assert.That(run.Phase, Is.EqualTo("battle"));
                Assert.That(run.Units.Select(unit => unit.Hp), Is.EqualTo(before));
            }
            Click("첫 안내 켬");
            Assert.That(Ready("첫 안내 끔"), Is.True);
            Assert.That(FindButton("첫 안내 켬"), Is.Null);
            Click("첫 안내 끔");
            Assert.That(Ready("첫 안내 켬"), Is.True);
            Click("효과음 켬");
            yield return null;
            Assert.That(Ready("효과음 끔"), Is.True);
            AssertText("효과음 끔");
            Assert.That(FindButton("효과음 켬"), Is.Null);
            Click("정지");
            yield return null;
            AssertSettingsClosed();
            AssertText("일시 정지");

            Click("설정");
            yield return null;
            Assert.That(Ready("효과음 끔"), Is.True);
            AssertText("계속");
            Click("계속");
            yield return null;
            AssertBattleControls();
            Click("1배속");
            yield return null;
            AssertText("2배속");
            yield return UntilReady("Card0");
            Assert.That(_canvas.GetComponentsInChildren<TMP_Text>().Any(t => t.name == "FirstHint" && t.isActiveAndEnabled), Is.False);
            AssertText("장궁 부대");
            AssertUnopenedHand();
            Assert.That(Ready("전투 시작"), Is.False);
        }

        [UnityTest]
        public IEnumerator SeededMarketsSurvivorsVictoryRestartAndArmyDefeat()
        {
            var screen = CreateScreen("Siege Seeded PlayMode Test");
            // Both seeded campaigns use Normal. The retry menu enforces the profile's unlocks.
            var book = (SiegeCodex)typeof(SiegeScreen).GetField("_codex",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(screen);
            Assert.That(book.CompleteDifficulty(0), Is.True);
            // Advance only the simulation. Rebuild the screen at checkpoints without a second Update tick.
            screen.enabled = false;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(SiegeScreen);
            var model = type.GetField("_run", flags);
            var redraw = type.GetMethod("Redraw", flags);
            Assert.That(model, Is.Not.Null);
            Assert.That(redraw, Is.Not.Null);
            var clans = new[] { "♥ 야수", "♣ 언데드", "♦ 골렘", "♠ 악마" };

            string BossTitle(int wave) => wave switch { 30 => "중간 보스", 50 => "최종 보스", _ => "엘리트" };
            var results = TouchLayout ? new[] { "다시 도전", "타이틀" } : new[] { "다시 도전", "타이틀", "게임 종료" };
            foreach (var seed in new[] { 678, 0 })
            {
                bool victory = seed == 678;
                var run = WithOpening(seed, victory ? 43 : 40);
                model.SetValue(screen, run);
                redraw.Invoke(screen, null);
                Click("Relic0");
                Assert.That(run.Relics.Single(), Is.EqualTo(victory ? 43 : 40));

                for (var wave = 1; wave <= 50 && run.Phase!="lost"; wave++)
                {
                    yield return null;
                    Assert.That(run.Wave, Is.EqualTo(wave), $"Seed {seed}");
                    if (wave % 5 == 0)
                    {
                        Assert.That(run.Phase, Is.EqualTo("offer"));
                        AssertText("보부상의 유물");
                        int mana = run.Mana;
                        AssertMana(mana);
                        Assert.That(run.IsMarket, Is.True);
                        Assert.That(run.BoughtRelic || run.BoughtPotion, Is.False);
                        Assert.That(Ready("지나가기"), Is.True);
                        Assert.That(Ready("물약 구매"), Is.EqualTo(run.CanBuyPotion));
                        AssertManaLabel(FindButton("물약 구매"), "ManaCost", run.CurrentPotionPrice);
                        for (int slot = 0; slot < 3; slot++)
                            AssertManaLabel(FindButton("Relic" + slot), "ManaCost", run.RelicPrice(run.Offer[slot]));
                        if (victory && wave == 5)
                        {
                            Assert.That(run.Offer, Is.EqualTo(new[] { 22, 37, 25 }));
                            Assert.That(run.SaleSlot, Is.EqualTo(1));
                            AssertText("-25%");
                            var prices = new[] { 40, 33, 35 };
                            for (int i = 0; i < prices.Length; i++)
                            {
                                var name = "Relic" + i;
                                Assert.That(Ready(name), Is.True, name);
                                AssertManaLabel(FindButton(name), "ManaCost", prices[i]);
                            }
                            var vendor=_canvas.GetComponentsInChildren<Image>().Single(t=>t.name=="Merchant").transform;
                            Assert.That(vendor.GetComponent<Image>().raycastTarget,Is.False);
                            Assert.That(vendor.GetComponent<Image>().sprite.texture.name,Does.StartWith("Merchant"));
                            Capture("Market", "Relic0", "Relic1", "Relic2", "물약 구매", "지나가기");
                            var offer = (SiegeButton)FindButton("Relic0");
                            yield return UntilSpendReady(offer);
                            AssertSafeOfferHint(run,offer);
                            Canvas.ForceUpdateCanvases();
                            float middle = ((RectTransform)offer.transform).rect.height * .5f;
                            TapControl(offer, middle, false, true);
                            Assert.That(run.Phase, Is.EqualTo("offer"));
                            Assert.That(run.Mana, Is.EqualTo(mana));
                            TapControl(offer, middle, false);
                            Assert.That(run.Relics, Is.EqualTo(new[] { 43, 22 }));
                            Assert.That(run.Mana, Is.EqualTo(mana - 40));
                            Assert.That(_canvas.GetComponentsInChildren<Image>().Single(t=>t.name=="Merchant").sprite.texture.name,
                                Is.EqualTo("MerchantTalk"),"The merchant responds to the purchase.");
                        }
                        else if (victory)
                        {
                            Assert.That(run.EliteReward,Is.False);
                            if (wave==10) Assert.That(run.Offer,Is.EqualTo(new[] { 33, 56, 20 }));
                            Assert.That(run.Relics.Intersect(run.Offer),Is.Empty);
                            var item=run.Offer[0];
                            int price=run.RelicPrice(item);
                            Click("Relic0");
                            Assert.That(run.Mana,Is.EqualTo(mana-price));
                            Assert.That(run.Relics.Last(),Is.EqualTo(item));
                        }
                        else
                        {
                            var owned = run.Relics.ToArray();
                            Click("지나가기");
                            Assert.That(run.Mana, Is.EqualTo(mana));
                            Assert.That(run.Relics, Is.EqualTo(owned));
                        }
                        if (victory)
                        {
                            Assert.That(run.Phase, Is.EqualTo("offer"));
                            Assert.That(run.IsMarket && run.BoughtRelic, Is.True);
                            Assert.That(run.BoughtPotion, Is.False);
                            Assert.That(run.Potions, Is.EqualTo(1));
                            Assert.That(Ready("물약 구매"), Is.EqualTo(run.CanBuyPotion));
                            Assert.That(Enumerable.Range(0,3).Any(i => Ready("Relic" + i)), Is.False);
                            Assert.That(FindButton("지나가기"), Is.Null);
                            AssertText("구매 완료");
                            AssertText("판매 종료");
                            int remaining = run.Mana;
                            AssertMana(remaining);
                            if (wave == 5) Capture("MarketPurchased", "물약 구매", "계속");
                            Click("계속");
                            Assert.That(run.Mana, Is.EqualTo(remaining));
                        }
                        AssertMana(run.Mana);
                        Assert.That(FindButton("Relic0"), Is.Null);
                        Assert.That(FindButton("물약 구매"), Is.Null);
                    }
                    Assert.That(run.Phase, Is.EqualTo("draw"));
                    AssertCastleTier(wave);
                    var plan = (string)typeof(SiegeScreen).GetMethod("WaveTip", BindingFlags.NonPublic | BindingFlags.Instance)
                        .Invoke(screen, new object[] { wave });
                    var enemies = run.Units.Where(u => !u.Ally).GroupBy(u => u.Key).ToArray();
                    Assert.That(plan.Count(ch => ch == '×'), Is.EqualTo(enemies.Length));
                    foreach (var group in enemies)
                    {
                        string name = group.Key switch
                        {
                            "knight" => "왕국 검사", "guard" => "근위 기사",
                            "mage" => "왕실 마법사", "king" => wave switch
                            {
                                30 => "빛의 집행자", 50 => "태양 황제", _ => "성왕 아르덴"
                            },
                            _ => throw new AssertionException(group.Key)
                        };
                        Assert.That(plan, Does.Contain($"{name} ×{group.Count()}"));
                    }
                    AssertText($"라운드  {wave:00} / 50");
                    if (wave % 10 == 9)
                    {
                        AssertUnopenedHand();
                        AssertText($"다음 라운드에 {BossTitle(wave + 1)} 등장");
                        Capture(wave == 9 ? "Preview" : "Preview" + (wave + 1),
                            "Card0", "Card1", "Card2", "Card3", "Card4", "족보", "한 번에 공개");
                    }
                    else if (wave % 10 == 0)
                    {
                        Assert.That(VisibleText(), Does.Not.Contain("다음 라운드에"));
                        AssertText(BossTitle(wave));
                        Assert.That(plan, Does.Contain(BossTitle(wave)));
                    }
                    if (victory && wave == 2)
                    {
                        Click("Card2");
                        yield return null;
                        var face = Faces().Single();
                        AssertText("하이카드");
                        Capture("Partial", "Card0", "Card1", "Card3", "Card4", "족보", "한 번에 공개");
                        Click("족보");
                        yield return null;
                        AssertText("포커 족보");
                        Capture("Guide", "닫기", "Rank0", "Rank9");
                        foreach (int r in Enumerable.Range(0,10))
                        {
                            Click("Rank"+r);
                            var guideRoster = _canvas.GetComponentsInChildren<Transform>().Single(t=>t.name=="GuideRoster");
                            foreach (char c in "hcds")
                                Assert.That(guideRoster.GetComponentsInChildren<Image>().Any(i=>i.name=="Guide_"+c+r), Is.True);
                            if (r==6)
                            {
                                AssertText("에픽 2마리");
                                AssertText("무리의 왕");
                                AssertText("마장군");
                                Capture("GuideFullHouse", "닫기", "Rank6");
                            }
                        }
                        Click("닫기");
                        Assert.That(Faces().Single(), Is.EqualTo(face));
                        Click("Card0");
                        Click("Card1");
                        Click("Card3");
                        yield return null;
                        Assert.That(run.Phase, Is.EqualTo("draw"));
                        var four = Faces();
                        Assert.That(four.Length, Is.EqualTo(4));
                        Assert.That(four[2], Is.EqualTo(face));
                        Assert.That(Enumerable.Range(0, 5).Where(i => Ready("Card" + i)), Is.EqualTo(new[] { 4 }));
                        Assert.That(Ready("한 번에 공개"), Is.True);
                        Assert.That(Ready("전투 시작"), Is.False);
                        Capture("PartialFour", "Card4", "족보", "한 번에 공개");
                    }

                    if (victory && (wave == 5 || wave == 8))
                    {
                        // Show the formation without the transient summon popup.
                        run.Reveal(-1);
                        redraw.Invoke(screen, null);
                    }
                    else
                    {
                        Click("한 번에 공개");
                        if (TouchLayout) Click("넘기기");
                    }
                    Assert.That(run.Phase, Is.EqualTo("prepare"));
                    AssertArmyHealth(run);
                    if (victory && (wave%5!=4 || run.Mana >= run.UpgradeCost(3)+70))
                    {
                        // A focused strategy wins with this opening. The distributed route is covered in EditMode.
                        int clan = 3;
                        int level = run.Levels[clan];
                        bool affordable = run.Mana >= run.UpgradeCost(clan);
                        Assert.That(Ready(clans[clan]), Is.EqualTo(affordable));
                        if (affordable)
                        {
                            yield return UntilSpendReady((SiegeButton)FindButton(clans[clan]));
                            Click(clans[clan]);
                        }
                        Assert.That(run.Levels[clan], Is.EqualTo(level + (affordable ? 1 : 0)));
                    }
                    if (victory && wave == 5)
                    {
                        yield return null;
                        Assert.That(run.Units.Count(u => u.Ally), Is.GreaterThanOrEqualTo(4));
                        Capture("Crowd", "♥ 야수", "♣ 언데드", "♦ 골렘", "♠ 악마", "전체 회복", "전투 시작");
                    }
                    if (victory && wave == 8)
                    {
                        yield return null;
                        Assert.That(run.Units.Count(u => u.Ally), Is.GreaterThanOrEqualTo(5));
                        Capture("LatePrepare", "♥ 야수", "♣ 언데드", "♦ 골렘", "♠ 악마", "전체 회복", "전투 시작");
                        int beforeInspect = run.Mana;
                        TapControl((SiegeButton)FindButton(clans[3]), 37, true);
                        yield return null;
                        Assert.That(run.Mana, Is.EqualTo(beforeInspect));
                        AssertFocus(run, 3, "♠ 악마");
                        Capture("LateInspect", clans[3], "전투 시작");
                    }
                    if (wave % 10 == 0) Assert.That(run.Units.Count(u => u.Key == "king"), Is.EqualTo(1));
                    if (wave is 30 or 50)
                    {
                        var tags = new[] { "야수", "언데드", "골렘", "악마", "적월", "흑월", "시간", "탐욕" };
                        var rows = _canvas.GetComponentsInChildren<TMP_Text>()
                            .Where(t => t.name.StartsWith("SynergyRow") && t.isActiveAndEnabled).ToArray();
                        Assert.That(rows.Length, Is.EqualTo(Enumerable.Range(0,8).Count(t=>run.SynergyCount(t)>0)));
                        Assert.That(rows.Select(r=>System.Math.Min(6,run.SynergyCount(r.name.Last()-'0'))), Is.Ordered.Descending);
                        for (int tag = 0; tag < tags.Length; tag++)
                        {
                            int count = run.SynergyCount(tag);
                            if (count==0) continue;
                            var row = rows.Single(t => t.name == "SynergyRow" + tag);
                            var root=row.transform.parent;
                            Assert.That(root.Find("Tier2").GetComponent<TMP_Text>().text,Is.EqualTo("2"));
                            Assert.That(root.Find("Tier4").GetComponent<TMP_Text>().text,Is.EqualTo("4"));
                            Assert.That(root.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="Count").text,Is.EqualTo(count.ToString()));
                            Assert.That(root.Find("ActiveTier2")!=null,Is.EqualTo(count>=2 && count<4));
                            Assert.That(root.Find("Tier6").GetComponent<TMP_Text>().text,Is.EqualTo("6"));
                            Assert.That(root.Find("ActiveTier4")!=null,Is.EqualTo(count>=4 && count<6));
                            Assert.That(root.Find("ActiveTier6")!=null,Is.EqualTo(count>=6));
                            row.ForceMeshUpdate();
                            Assert.That(row.isTextOverflowing, Is.False, row.name);
                            Assert.That(row.text, Is.EqualTo(tags[tag]));
                        }
                        // The opening path reaches the four-piece Beast bonus by 30, then Time by 50.
                        Assert.That(run.SynergyCount(0), Is.EqualTo(wave == 30 ? 5 : 6));
                        Assert.That(run.SynergyCount(6), Is.EqualTo(wave == 30 ? 3 : 5));
                        Capture(wave == 30 ? "MidBossPrepare" : "FinalPrepare","전투 시작","족보");
                    }
                    var sizes = ActorSizes();
                    Click("전투 시작");
                    Assert.That(ActorSizes(), Is.EquivalentTo(sizes), $"Wave {wave} changed sprite sizes");
                    Assert.That(run.Phase, Is.EqualTo("battle"));
                    AssertArmyHealth(run);
                    if (victory && (wave == 4 || wave == 7 || wave == 10))
                    {
                        AssertCastleTier(wave);
                        CaptureEffect($"Castle{wave}", "설정", "1배속");
                    }
                    if (victory && wave == 8)
                    {
                        run.Tick(2.1f);
                        Assert.That(run.Phase, Is.EqualTo("battle"));
                        redraw.Invoke(screen, null);
                        yield return null;
                        AssertBattleControls();
                        Capture("Clash", "설정", "1배속");
                    }
                    for (int tick = 0; tick < 7200 && run.Phase == "battle"; tick++)
                        run.Tick(1f / 60f);
                    Assert.That(run.Phase, Is.Not.EqualTo("battle"), $"Seed {seed}, wave {wave}");
                    redraw.Invoke(screen, null);
                    if (wave % 10 == 0 && wave < 50 && run.Phase!="lost")
                    {
                        yield return null;
                        Assert.That(run.EliteReward,Is.True);
                        AssertText(BossTitle(wave) + " 보상");
                        AssertText("무료 선택");
                        Assert.That(run.Offer.Distinct().Count(),Is.EqualTo(3));
                        Assert.That(run.Offer.Intersect(run.Relics),Is.Empty);
                        if (run.Relics.Any(id => id is >= 40 and <= 47))
                            Assert.That(run.Offer.Any(id => id is >= 40 and <= 47), Is.False);
                        Assert.That(FindButton("지나가기"),Is.Null);
                        Assert.That(_canvas.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="ManaCost"),Is.False);
                        var chest=_canvas.GetComponentsInChildren<Image>().Single(t=>t.name=="RewardChest");
                        Assert.That(chest.raycastTarget,Is.False);
                        Assert.That(chest.sprite.texture.name,Does.StartWith("Reward"));
                        if(victory) Capture("EliteReward"+wave,"Relic0","Relic1","Relic2");
                        int before=run.Mana, index=victory ? 0 : 1, chosen=run.Offer[index];
                        Click("Relic"+index);
                        Assert.That(run.Mana,Is.EqualTo(before));
                        Assert.That(run.Relics.Last(),Is.EqualTo(chosen));
                        Assert.That(run.EliteReward,Is.False);
                        Assert.That(run.Phase,Is.EqualTo("draw"));
                    }
                }

                yield return null;
                if (victory)
                {
                    Assert.That(run.Phase, Is.EqualTo("won"));
                    Assert.That(run.Survivors, Is.Positive);
                    Assert.That(run.Survivors, Is.EqualTo(run.Units.Count(u=>u.Ally && u.Hp>0)));
                    Assert.That(run.Mana, Is.EqualTo(455));
                    Assert.That(run.Wave,Is.EqualTo(50));
                    Assert.That(run.Relics.Distinct().Count(),Is.EqualTo(15));
                    Assert.That(run.EliteReward,Is.False);
                    Assert.That(run.Offer,Is.Empty);
                    Assert.That(FindButton("Relic0"),Is.Null);
                    Assert.That(run.Relics, Has.No.Member(9));
                    AssertText("최종 보스 처치");
                    AssertText("라운드  50 / 50");
                    AssertText($"생존 아군  {run.Survivors}마리");
                    var icons=_canvas.GetComponentsInChildren<SiegePointer>().Where(x=>x.name.StartsWith("ResultRelic")).ToArray();
                    Assert.That(icons,Has.Length.EqualTo(run.Relics.Count));
                    var last=icons.Single(x=>x.name=="ResultRelic"+run.Relics.Last());
                    var tap=new PointerEventData(EventSystem.current)
                        { position=RectTransformUtility.WorldToScreenPoint(null,last.transform.position) };
                    ExecuteEvents.Execute(last.gameObject,tap,ExecuteEvents.pointerClickHandler);
                    var panel=_canvas.transform.Find("SafeArea/Hint");
                    Assert.That(panel.gameObject.activeSelf,Is.True);
                    Assert.That(panel.GetComponentInChildren<TMP_Text>().text,Does.Contain("세트").Or.Contain("개").Or.Contain("1/2"));
                    ExecuteEvents.Execute(panel.GetChild(0).gameObject,tap,ExecuteEvents.pointerClickHandler);
                    Assert.That(panel.gameObject.activeSelf,Is.False);
                    Capture("Win", results);
                    Click("다시 도전");
                    yield return null;
                    Assert.That(model.GetValue(screen), Is.Null);
                    AssertText("난이도 선택");
                    Assert.That(Ready("보통"), Is.True);
                    Click("보통");
                    yield return null;
                    var restart = (SiegeRun)model.GetValue(screen);
                    Assert.That(restart, Is.Not.SameAs(run));
                    Assert.That(restart.Difficulty, Is.EqualTo(run.Difficulty));
                    Assert.That(restart.Opening.Intersect(run.Opening), Is.Empty);
                    Assert.That(restart.Wave, Is.EqualTo(1));
                    Assert.That(restart.Phase, Is.EqualTo("offer"));
                    Assert.That(restart.Relics, Is.Empty);
                    Assert.That(restart.Survivors, Is.Zero);
                    Assert.That(restart.Mana, Is.EqualTo(80));
                    AssertCastleTier(1);
                    AssertText("시작 유물 선택");
                    Assert.That(Ready("Relic0"), Is.True);
                    Click("Relic0");
                    AssertMana(80);
                }
                else
                {
                    Assert.That(run.Phase, Is.EqualTo("lost"));
                    Assert.That(run.Survivors,Is.Zero);
                    Assert.That(run.Units.Any(u=>u.Ally && u.Hp>0),Is.False);
                    Assert.That(run.Mana, Is.GreaterThan(80));
                    AssertText("아군 전멸");
                    Assert.That(run.Survivors, Is.Zero);
                    AssertText("먼저 쓰러진 아군");
                    Assert.That(VisibleLabel("DefeatAdvice"),Is.Not.Empty);
                    Assert.That(Ready("다시 도전"), Is.True);
                    Capture("Lose", results);
                    Click("타이틀");
                    yield return null;
                    Assert.That(model.GetValue(screen), Is.Null);
                    Assert.That(Ready("도감") && Ready("게임 시작"), Is.True);
                }
            }
        }

        [UnityTest]
        public IEnumerator DragonSilhouettesAndFirstMajorAttackCues()
        {
            var type = typeof(SiegeScreen);
            var frame = type.GetMethod("FrameSize", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(frame, Is.Not.Null);
            var sizes = new Dictionary<string, float>();
            var keys = "hcds".SelectMany(s => Enumerable.Range(0, 10).Select(i => $"{s}{i}"))
                .Concat(new[] { "knight", "guard", "mage", "king" });
            foreach (var key in keys)
            {
                float size = (float)frame.Invoke(null, new object[] { key });
                Assert.That(size, Is.GreaterThan(0f), key);
                sizes.Add(key, size);
            }
            Assert.That(sizes.Count, Is.EqualTo(44));

            // Silhouette-A64.csv meanH in a 64 px frame, averaged over idle and walk.
            const float skeletonMean = 51f, dragonMean = 50f;
            float skeletonHeight = sizes["c0"] * skeletonMean / 64f;
            foreach (var key in new[] { "c7", "s7" })
            {
                float height = sizes[key] * dragonMean / 64f;
                Debug.Log($"[SiegeSize] {key} {height:F2} / c0 {skeletonHeight:F2} = {height / skeletonHeight:F3}");
                Assert.That(height / skeletonHeight, Is.GreaterThanOrEqualTo(1.9f), key);
            }

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var redraw = type.GetMethod("Redraw", flags);
            var animate = type.GetMethod("Animate", flags);
            var clock = type.GetField("_clock", flags);
            foreach (int seed in new[] { 32, 794 })
            {
                bool king = seed == 32;
                int targetWave = king ? 20 : 2;
                string kind = king ? "cleave" : "breath";
                var screen = CreateScreen($"Siege skill {seed}");
                var run = WithOpening(seed, king ? 43 : 41);
                type.GetField("_run", flags).SetValue(screen, run);
                run.Choose(run.Offer[0]);
                // Fast-forward before Redraw subscribes the screen to combat cues.
                for (int wave = 1; wave <= targetWave; wave++)
                {
                    if (run.EliteReward) run.Choose(run.Offer[0]);
                    Assert.That(run.Wave, Is.EqualTo(wave));
                    if (run.Phase=="offer") run.Choose(run.Offer[0]);
                    run.Reveal(-1);
                    if (wave%5!=4 || run.Mana >= run.UpgradeCost(3)+70) run.Upgrade(king ? 3 : run.Clan);
                    run.Fight();
                    Assert.That(run.Phase, Is.EqualTo("battle"));
                    if (wave < targetWave) run.Tick(120f);
                }

                var actor = run.Units.Single(u => u.Key == (king ? "king" : "c7"));
                type.GetField("_battleStart", flags).SetValue(screen, run.Mana);
                redraw.Invoke(screen, null);
                bool signaled = false;
                run.Cue += cue =>
                {
                    if (cue.Kind == kind && cue.ActorId == actor.Id) signaled = true;
                };
                const float step = 1f / 60f;
                for (int tick = 1; tick <= 1800 && run.Phase == "battle"; tick++)
                {
                    clock.SetValue(screen, tick * step);
                    run.Tick(step);
                    animate.Invoke(screen, null);
                    if (signaled) break;
                    if (tick % 3 != 0) continue;
                    // Let damage labels age without an extra real-time SiegeScreen.Update.
                    screen.enabled = false;
                    yield return null;
                    screen.enabled = true;
                }
                Assert.That(signaled, Is.True, $"Seed {seed} never emitted {kind}");
                Assert.That(run.Phase, Is.EqualTo("battle"));
                AssertText(king ? "왕의 일격" : "서리 숨결");
                AssertText(king ? "적군" : "아군");
                Assert.That(_canvas.GetComponentsInChildren<SiegeFlash>().Any(f => f.isActiveAndEnabled), Is.True);
                Capture(king ? "King" : "Breath", "설정", "1배속");
                if (king) yield return CaptureCrownDrop(run, actor);
                Object.Destroy(_host);
                yield return null;
            }
        }

        private IEnumerator CaptureCrownDrop(SiegeRun run, SiegeUnit king)
        {
            // Resume the live Update loop after the first cleave and time the drop from the kill signal.
            float dropTime = -1f;
            run.RelicTriggered += cue =>
            {
                if (cue.RelicId != 9) return;
                Assert.That(cue.UnitId, Is.EqualTo(king.Id));
                dropTime = Time.unscaledTime;
            };
            Click("1배속");
            var deadline = Time.realtimeSinceStartup + 60f;
            while (dropTime < 0 && run.Phase == "battle" && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(dropTime, Is.GreaterThanOrEqualTo(0f), "Missing crown drop");
            while (Time.unscaledTime - dropTime < .2f && run.Phase == "battle") yield return null;
            Assert.That(run.Phase, Is.EqualTo("battle"));
            Assert.That(run.Relics, Does.Contain(9));
            AssertText("왕관");
            var area = _canvas.transform.Find("SafeArea");
            var drop = area.Find("RelicFx/CrownDrop");
            Assert.That(drop, Is.Not.Null);
            VisibleImage(drop, "Beam");
            var flying = VisibleImage(drop, "FlyingCrown");
            var slot = RelicIcon(9);
            Assert.That(slot.color.a, Is.LessThan(1f));
            float DistanceToSlot() => Vector2.Distance(area.InverseTransformPoint(flying.transform.position),
                area.InverseTransformPoint(slot.transform.position));
            float initial = DistanceToSlot();
            Assert.That(initial, Is.GreaterThan(100f));
            Debug.Log($"[SiegeFX] CrownDrop +{Time.unscaledTime - dropTime:F3}s");
            CaptureEffect("CrownDrop", "설정", "2배속");

            bool travelled = false;
            while (flying && flying.isActiveAndEnabled && run.Phase == "battle" &&
                   Time.realtimeSinceStartup < deadline)
            {
                Assert.That(slot.color.a, Is.Zero, "Two crowns visible during the flight");
                if (DistanceToSlot() < initial * .8f) travelled = true;
                yield return null;
            }
            Assert.That(travelled, Is.True, "Flying crown never approached the inventory");
            Assert.That(flying && !flying.enabled, Is.True, "Crown still flying or removed before landing");
            Assert.That(DistanceToSlot(), Is.LessThan(1f));
            Assert.That(slot.isActiveAndEnabled && slot.sprite == flying.sprite, Is.True);
            Assert.That(slot.color.a, Is.EqualTo(1f).Within(.001f));
            Assert.That(run.Relics.Count(id => id == 9), Is.EqualTo(1));
        }

        private static bool IsVisible(Image image) => image.isActiveAndEnabled && image.color.a > 0f;

        private (string,float)[] ActorSizes() => _canvas.transform.Find("SafeArea/Field")
            .GetComponentsInChildren<Image>().Where(i=>i.name.StartsWith("Units/"))
            .Select(i=>(i.name,i.rectTransform.sizeDelta.x)).ToArray();

        private IEnumerator CheckArrival(SiegeRun run, Image[] army, int initial, float started)
        {
            while (Time.unscaledTime - started < .68f) yield return null;
            var result = (RectTransform)_canvas.transform.Find("SafeArea/Arrival/SummonRank/HandResult");
            Assert.That(result, Is.Not.Null);
            Assert.That(result.anchoredPosition, Is.EqualTo(Vector2.zero));
            var bonus=result.parent.Find("RelicSummons");
            Assert.That(bonus && bonus.gameObject.activeSelf,Is.False);
            var roster = result.Find("SummonRoster");
            Assert.That(roster.GetComponent<CanvasGroup>().alpha, Is.Zero);
            Assert.That(result.Find("ResultHand/ResultTitle").GetComponent<CanvasGroup>().alpha, Is.GreaterThan(.95f));
            Assert.That(result.GetComponentsInChildren<Image>().Count(i=>i.name=="ResultCard"),Is.EqualTo(5));
            Assert.That(result.GetComponentsInChildren<Image>().Count(i=>i.name=="SummoningSuit"),Is.EqualTo(2));
            Assert.That(_canvas.transform.Find("SafeArea/Arrival/Conjure"),Is.Null);
            Assert.That(_canvas.GetComponentsInChildren<Transform>().Count(t=>t.name=="GradeAura"),Is.Zero);
            Capture("HandCards","족보",HandResultAction);
            while (Time.unscaledTime - started < 1.54f) yield return null;
            Assert.That(roster.GetComponent<CanvasGroup>().alpha, Is.GreaterThan(.95f));
            Assert.That(roster.GetComponentsInChildren<Image>().Where(i=>i.name.StartsWith("Preview_"))
                .All(i=>i.sprite.texture==Resources.Load<Texture2D>("SiegeArt/Idle/"+i.name.Substring(8))),Is.True);
            Assert.That(army.Count(IsVisible), Is.Zero, "Only the preview may be visible before the reveal.");
            Assert.That(run.SummonSources.Count,Is.EqualTo(run.Summons.Count));
            var basic=run.Summons.Where((key,i)=>run.SummonSources[i]<0).ToArray();
            Assert.That(bonus && bonus.gameObject.activeSelf,Is.EqualTo(basic.Length<run.Summons.Count));
            Assert.That(roster.GetComponentsInChildren<Image>().Where(i => i.name.StartsWith("Preview_"))
                .Select(i => i.name), Is.EquivalentTo(basic.Distinct().Select(key=>"Preview_"+key)));
            var quantities = roster.GetComponentsInChildren<TMP_Text>().Select(t => Regex.Match(t.text, "×([0-9]+)"))
                .Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value));
            Assert.That(quantities, Is.EquivalentTo(basic.GroupBy(key=>key).Select(g=>g.Count())));
            Capture("HandResult", "족보", HandResultAction);
            while (Time.unscaledTime - started < 3.05f) yield return null;
            Assert.That(army.Count(IsVisible), Is.Zero);
            while (Time.unscaledTime - started < 3.78f) yield return null;
            Assert.That(result.gameObject.activeInHierarchy, Is.False);
            int count = army.Count(IsVisible);
            Assert.That(count, Is.GreaterThan(initial).And.LessThan(army.Length), "Expected staggered arrivals");
            Debug.Log($"[SiegeFX] Arrival +{Time.unscaledTime - started:F3}s {count}/{army.Length}");
            CaptureEffect("Arrival", "족보", "전투 시작");
            while (Time.unscaledTime - started < 5.2f && !army.All(IsVisible)) yield return null;
            Assert.That(army.All(IsVisible), Is.True, "Not all allies arrived within 5.2 s");
            while (Time.unscaledTime - started < 5.7f && SummonCircles().Length > 0) yield return null;
            Assert.That(SummonCircles(), Is.Empty);
            Assert.That(_canvas.GetComponentsInChildren<Transform>().Count(t=>t.name=="GradeAura"),Is.EqualTo(army.Length));
            var beast = army.First(img => img.name == "Units/h2");
            Assert.That(beast.rectTransform.localScale.x, Is.EqualTo(1.02f).Within(.001f));
            Assert.That(beast.rectTransform.pivot, Is.EqualTo(new Vector2(.5f, 0)));
            var sheet = Resources.Load<Texture2D>("SiegeArt/Idle/h2");
            Assert.That(sheet, Is.Not.Null);
            Assert.That(beast.sprite.texture, Is.SameAs(sheet));
            var first = beast.sprite.rect;
            var deadline = Time.realtimeSinceStartup + 1.5f;
            while (beast.sprite.rect == first && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(beast.sprite.texture, Is.SameAs(sheet));
            Assert.That(beast.sprite.rect, Is.Not.EqualTo(first), "Idle frame did not advance in preparation");
        }

        private Image InventoryIcon(int id)
        {
            var strip = _canvas.transform.Find("SafeArea/Controls").Cast<Transform>()
                .Single(t => t.name == "RelicStrip" && t.gameObject.activeInHierarchy);
            Assert.That(strip, Is.Not.Null);
            var name = id is >= 40 and <= 43 ? "Relics/Suit" + (id - 40) : "Relics/" + id;
            var slot = strip.Cast<Transform>().Single(t => t.name == name && t.gameObject.activeInHierarchy);
            var icon = slot.GetComponent<Image>();
            Assert.That(icon && icon.isActiveAndEnabled && icon.sprite, Is.True, name);
            return icon;
        }

        private void AssertRelicHint()
        {
            var icon = InventoryIcon(40);
            Assert.That(IsVisible(icon) && icon.raycastTarget, Is.True);
            Canvas.ForceUpdateCanvases();
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, icon.transform.position),
                button = PointerEventData.InputButton.Left
            };
            Assert.That(ExecuteEvents.Execute(icon.gameObject, pointer, ExecuteEvents.pointerClickHandler), Is.True);
            var hint = _canvas.transform.Find("SafeArea/Hint");
            Assert.That(hint.gameObject.activeInHierarchy, Is.True);
            var text = string.Join(" ", hint.GetComponentsInChildren<TMP_Text>().Select(t => t.text));
            var copy = typeof(SiegeScreen).GetMethod("RelicCopy", BindingFlags.NonPublic | BindingFlags.Instance);
            var description = (string)copy.Invoke(_host.GetComponent<SiegeScreen>(), new object[] { 40 });
            Assert.That(text, Does.Contain("야수의 심장").And.Contain(description));
            Assert.That(text,Does.Contain("유니크"));
            Assert.That(description, Does.Contain("야수 확률 약 70%"));
            AssertUnopenedHand();
            AssertMana(80);
            CaptureEffect("RelicHint", "족보", "한 번에 공개");
            ExecuteEvents.Execute(icon.gameObject, pointer, ExecuteEvents.pointerExitHandler);
        }

        private static Image VisibleImage(Transform parent, string path)
        {
            var node = parent.Find(path);
            Assert.That(node, Is.Not.Null, path);
            var image = node.GetComponent<Image>();
            Assert.That(image && image.isActiveAndEnabled && image.sprite && image.color.a > 0f, Is.True, path);
            return image;
        }

        private Image RelicIcon(int id)
        {
            var pulse = RelicPulses().Single(t => t.name == "RelicPulse_" + id);
            var icon = InventoryIcon(id);
            Assert.That(pulse.parent, Is.EqualTo(icon.transform));
            return icon;
        }

        private void AssertFocus(SiegeRun run, int clan, string title)
        {
            var expected = run.Units.Where(u => u.Ally && u.Hp > 0 &&
                    (clan == 4 ? u.Hp < u.MaxHp : u.Clan == clan))
                .Select(u => "FocusMark_" + u.Id).ToArray();
            Assert.That(expected, Is.Not.Empty, title);
            var marks = _canvas.GetComponentsInChildren<Transform>()
                .Where(t => t.name.StartsWith("FocusMark_")).Select(t => t.name);
            Assert.That(marks, Is.EquivalentTo(expected), title);
            var markers = _canvas.GetComponentsInChildren<RectTransform>().Where(t => t.name == "TargetMarker").ToArray();
            var rings = _canvas.GetComponentsInChildren<Image>().Where(t => t.name == "TargetRing").ToArray();
            bool dense = expected.Length > 15 && clan != 4;
            Assert.That(markers.Length, Is.EqualTo(dense ? 0 : expected.Length));
            Assert.That(rings.Length, Is.EqualTo(dense ? expected.Length : 0));
            Assert.That(rings.All(t => t.sprite && t.color.a > .6f && t.color.a < .75f), Is.True);
            var field = _canvas.transform.Find("SafeArea/Field");
            var bars = field.Cast<Transform>().Single(t => t.name == "Health" && t.gameObject.activeInHierarchy);
            foreach (var marker in markers)
            foreach (RectTransform bar in bars)
            {
                if (!bar.gameObject.activeInHierarchy) continue;
                var delta = bar.InverseTransformPoint(marker.position);
                Assert.That(Mathf.Abs(delta.x) >= 32 || Mathf.Abs(delta.y) >= 13, Is.True,
                    $"{title} {marker.parent.name} overlaps a health bar by position {delta}");
            }
            var summary = VisibleLabel("FocusCount");
            Assert.That(Regex.Replace(summary, @"\s+", " "), Is.EqualTo($"{title} {expected.Length}마리"));
        }

        private void AssertArmyHealth(SiegeRun run)
        {
            var living=run.Units.Where(u=>u.Ally && u.Hp>0).ToArray();
            Assert.That(run.Survivors,Is.EqualTo(living.Length));
            int hp=living.Sum(u=>u.Hp), max=living.Sum(u=>u.MaxHp);
            int percent=hp==0 ? 0 : hp>=max ? 100 :
                Mathf.Clamp((int)System.Math.Round(100d*hp/max,System.MidpointRounding.AwayFromZero),1,99);
            Assert.That(VisibleLabel("ArmyPercent"),Is.EqualTo(percent+"%"));
            Assert.That(_canvas.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="Survivors"),Is.False);
        }

        private string VisibleLabel(string name)
        {
            var label = _canvas.GetComponentsInChildren<TMP_Text>().Single(t => t.name == name && t.isActiveAndEnabled);
            Assert.That(label.color.a, Is.GreaterThan(0f), name);
            var text = Regex.Replace(label.text, "<[^>]+>", "").Trim();
            Assert.That(text, Is.Not.Empty, name);
            return text;
        }

        [UnityTest]
        public IEnumerator HealInspectionMarksOnlyWoundedSurvivorsWithoutChargingMana()
        {
            var run = WithOpening(0, 40);
            run.Choose(40);
            run.Reveal(-1);
            run.Upgrade(1);
            run.Fight();
            run.Tick(120f);
            Assert.That(run.Wave, Is.EqualTo(2));
            run.Reveal(-1);
            ShowRun(run);
            yield return null;
            AssertServiceTiles(run);
            var heal = (SiegeButton)FindButton("전체 회복");
            Assert.That(Ready(heal.name), Is.True);
            yield return UntilSpendReady(heal);
            int mana = run.Mana;
            int health = run.Units.Where(u => u.Ally).Sum(u => u.Hp);
            TapControl(heal, 69, true);
            TapControl(heal, 81, true);
            yield return null;
            AssertFocus(run, 4, "부상");
            Assert.That(run.Mana, Is.EqualTo(mana));
            Assert.That(run.Units.Where(u => u.Ally).Sum(u => u.Hp), Is.EqualTo(health));
            AssertMana(mana);
            CaptureEffect("HealInspect", "전체 회복", "전투 시작");
            int cost = run.HealCost;
            TapControl(heal, 136, false);
            Assert.That(run.Mana, Is.EqualTo(mana - cost));
            Assert.That(run.Units.Where(u => u.Ally).Sum(u => u.Hp), Is.GreaterThan(health));
            AssertMana(mana - cost);
        }

        private void AssertCastleTier(int wave)
        {
            var castle = _canvas.transform.Find("SafeArea/Castle");
            Assert.That(castle, Is.Not.Null);
            var tiers = castle.Cast<Transform>().Where(t => t.gameObject.activeInHierarchy &&
                t.name.StartsWith("CastleTier")).Select(t => t.name);
            Assert.That(tiers, Is.EqualTo(new[] { "CastleTier" + (1 + (wave - 1)%10 / 3) }), $"Wave {wave}");
        }

        [UnityTest]
        public IEnumerator ShieldAndCriticalAreAttachedToRealHits()
        {
            var run = WithOpening(13, 43);
            run.Choose(43);
            run.Reveal(-1);
            ShowRun(run);
            Click("전투 시작");
            var effects = _canvas.transform.Find("SafeArea/Effects");
            float deadline = Time.realtimeSinceStartup + 12;
            while (effects.Find("GuardShield") == null && Time.realtimeSinceStartup < deadline && run.Phase == "battle")
                yield return null;
            var shield = effects.Find("GuardShield");
            Assert.That(shield, Is.Not.Null);
            Assert.That(shield.GetComponent<Image>().sprite.texture, Is.SameAs(Resources.Load<Texture2D>("SiegeArt/Fx/GuardShield")));
            Assert.That(shield.GetComponent<Image>().raycastTarget, Is.False);
            Assert.That(VisibleText(), Does.Not.Match(@"(?m)^방어$"));
            CaptureEffect("Guard", "설정", "1배속");
            while (!effects.Find("CriticalDamage") && Time.realtimeSinceStartup < deadline && run.Phase == "battle")
                yield return null;
            var marker = effects.Find("CriticalDamage");
            Assert.That(marker, Is.Not.Null);
            var value = marker.GetComponent<TMP_Text>();
            // Only the last 6 HP of this 36 HP knight count toward the first critical.
            Assert.That(value.text, Is.EqualTo("-6!"));
            Assert.That(value.fontSize, Is.GreaterThan(30f));
            Assert.That(value.raycastTarget, Is.False);
            Assert.That(VisibleText(), Does.Not.Match(@"(?m)^치명타$"));
            CaptureEffect("Critical", "설정", "1배속");
        }

        private static void AssertCardMarks(Component root, string faceName, string used, string sources)
        {
            var faces=root.GetComponentsInChildren<Image>().Where(img=>img.name==faceName).ToArray();
            Assert.That(faces.Length, Is.EqualTo(5));
            Assert.That(root.GetComponentsInChildren<Image>().Count(img=>img.name=="RankBorder"), Is.EqualTo(used.Length));
            for(int i=0;i<faces.Length;i++)
            {
                var face=faces[i].rectTransform;
                int index=face.GetSiblingIndex();
                var frame=index>0 ? face.parent.GetChild(index-1) as RectTransform : null;
                bool framed=frame && frame.name=="RankBorder";
                string context=$"{root.name} {faceName} {i}";
                Assert.That(framed,Is.EqualTo(used.Contains(i.ToString())),context);
                if(framed)
                {
                    Assert.That(frame.anchoredPosition,Is.EqualTo(face.anchoredPosition),context);
                    Assert.That(frame.sizeDelta.x,Is.GreaterThan(face.sizeDelta.x),context);
                    Assert.That(frame.sizeDelta.y,Is.GreaterThan(face.sizeDelta.y),context);
                    var gold=frame.GetComponent<Image>().color;
                    Assert.That(gold.r>gold.g && gold.g>gold.b && gold.a>.95f,Is.True,context);
                }
                var diamond=face.Find("SummoningSuit");
                Assert.That(diamond!=null,Is.EqualTo(sources.Contains(i.ToString())),context);
                if(diamond) Assert.That(diamond.localEulerAngles.z,Is.EqualTo(45f).Within(.01f),context);
            }
        }

        [UnityTest]
        public IEnumerator NinthBattleOpensTenthShopAndEliteBattleWithoutForcedRedraw()
        {
            var run=WithOpening(678,43);
            run.Choose(43);
            for(int wave=1;wave<9;wave++)
            {
                if(run.IsMarket)
                {
                    Assert.That(run.BuyRelic(run.Offer[0]),Is.True);
                    run.Choose(-1);
                }
                run.Reveal(-1);
                if(run.Mana>=run.UpgradeCost(3)+(wave%5==4?70:0)) run.Upgrade(3);
                run.Fight();
                run.Tick(120f);
            }
            Assert.That(run.Wave,Is.EqualTo(9));
            ShowRun(run);
            yield return null;
            for (int wave=9;wave<=10;wave++)
            {
                if(wave==10)
                {
                    Assert.That(run.IsMarket,Is.True);
                    AssertText("보부상의 유물");
                    Assert.That(Ready("지나가기"),Is.True);
                    Assert.That(_canvas.transform.Find("SafeArea/Castle/CastleTier4/Eclipse"),Is.Not.Null);
                    Capture("TenthShop","지나가기","Relic0","Relic1","Relic2");
                    Click("Relic0");
                    Assert.That(run.BoughtRelic,Is.True);
                    Click("계속");
                }
                Assert.That(run.Phase,Is.EqualTo("draw"));
                Click("한 번에 공개");
                yield return new WaitForSecondsRealtime(.25f);
                if (TouchLayout) Click("넘기기");
                if(run.Mana>=run.UpgradeCost(3)+(wave==9?70:0)) Click("♠ 악마");
                yield return new WaitForSecondsRealtime(.25f);
                if(wave==10) Capture("TenthReady","전투 시작","족보");
                Click("전투 시작");
                if(Ready("1배속")) Click("1배속");
                float limit=Time.realtimeSinceStartup+55;
                while(run.Phase=="battle" && Time.realtimeSinceStartup<limit) yield return null;
                Assert.That(run.Phase,Is.EqualTo("offer"),"W"+wave+" did not resolve to an offer");
                yield return null;
            }
            Assert.That(run.EliteReward,Is.True);
            Capture("TenthPrize","Relic0","Relic1","Relic2");
            Click("Relic0");
            yield return null;
            Assert.That(run.Wave,Is.EqualTo(11));
            Assert.That(Ready("한 번에 공개"),Is.True);
        }

        // Use the same decisions without presentation for an independent check of the shop and next hand.
        private static SiegeRun ReachCastleShopRoute(int wave)
        {
            var state=WithOpening(678,43);
            state.Choose(43);
            for(int w=1;w<wave;w++)
            {
                if(state.IsMarket)
                {
                    Assert.That(state.BuyRelic(state.Offer[0]),Is.True);
                    state.Choose(-1);
                }
                state.Reveal(-1);
                if(state.Mana>=state.UpgradeCost(3)+(w%5==4?70:0)) state.Upgrade(3);
                state.Fight();
                state.Tick(120f);
                Assert.That(state.Wave,Is.EqualTo(w+1));
            }
            return state;
        }

        [UnityTest]
        public IEnumerator SellingAStoredBottleRequiresConfirmationAndNeverRestocksIt()
        {
            var run=ReachCastleShopRoute(10);
            ShowRun(run);
            yield return null;
            IEnumerator Tap(string name)
            {
                var button=(SiegeButton)FindButton(name);
                Assert.That(button,Is.Not.Null,name);
                Assert.That(button.IsInteractable(),Is.True,name);
                yield return UntilSpendReady(button);
                TapControl(button,((RectTransform)button.transform).rect.height*.5f,false);
                yield return null;
            }
            int before=run.Mana, price=run.PotionPriceAt(1);
            var owned=run.PotionAt(0);
            var second=run.ShopPotionAt(1);
            yield return Tap("물약 구매 2");
            Assert.That(run.Potions,Is.EqualTo(2));
            Assert.That(run.PotionAt(1),Is.EqualTo(second));
            yield return Tap("물약 판매 2");
            AssertText("+12");
            Capture("SellConfirm","판매 확정","취소");
            Click("물약 구매 3");
            Assert.That(run.Mana,Is.EqualTo(before-price));
            yield return Tap("취소");
            Assert.That(run.PotionAt(1),Is.EqualTo(second));
            Assert.That(run.Mana,Is.EqualTo(before-price));
            yield return Tap("물약 판매 2");
            var stale=FindButton("판매 확정");
            yield return Tap("판매 확정");
            if (stale) stale.onClick.Invoke();
            Assert.That(run.PotionAt(0),Is.EqualTo(owned));
            Assert.That(run.Potions,Is.EqualTo(1));
            Assert.That(run.Mana,Is.EqualTo(before-price+12));
            AssertMana(run.Mana);
            Assert.That(Ready("물약 구매 2"),Is.False);
            Assert.That(FindButton("물약 판매 2"),Is.Null);
            var third=run.ShopPotionAt(2);
            yield return Tap("물약 구매 3");
            Assert.That(run.PotionAt(1),Is.EqualTo(third));
            Assert.That(run.PotionAt(0),Is.EqualTo(owned));
            yield return Tap("계속");
            Assert.That(run.Phase,Is.EqualTo("draw"));
            Assert.That(FindButton("물약 판매 1"),Is.Null);
            Object.Destroy(_host);
            yield return null;
        }

        [UnityTest]
        public IEnumerator NinthBattleStillOpensTenthShopWhenCastleGateFails()
        {
            var expected=ReachCastleShopRoute(10);
            var run=ReachCastleShopRoute(9);
            ShowRun(run);
            yield return null;
            Click("한 번에 공개");
            yield return new WaitForSecondsRealtime(.25f);
            if (TouchLayout) Click("넘기기");
            if(run.Mana>=run.UpgradeCost(3)+70) Click("♠ 악마");
            yield return new WaitForSecondsRealtime(.25f);
            Click("전투 시작");
            if(Ready("1배속")) Click("1배속");
            Assert.That(run.Phase,Is.EqualTo("battle"));

            // Gate is first read after Eclipse on entering wave 10. No forced redraw or phase change.
            var strips=(Dictionary<string,Sprite[]>)typeof(SiegeScreen)
                .GetField("_strips",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(_host.GetComponent<SiegeScreen>());
            const string gate="Fx/Gate";
            strips.Add(gate,System.Array.Empty<Sprite>());
            try
            {
                LogAssert.Expect(LogType.Error,new Regex(@"\[Siege\] Castle build wave=10\b"));
                float limit=Time.realtimeSinceStartup+55;
                while(run.Phase=="battle" && Time.realtimeSinceStartup<limit) yield return null;
                yield return null;
                Assert.That(run.Wave,Is.EqualTo(10));
                Assert.That(run.IsMarket,Is.True);
                Assert.That(run.Offer,Is.EqualTo(expected.Offer));
                Assert.That(run.Relics,Is.EqualTo(expected.Relics));
                Assert.That(run.Mana,Is.EqualTo(expected.Mana));
                AssertMana(expected.Mana);
                AssertText("보부상의 유물");
                var buttons=_canvas.GetComponentsInChildren<Button>();
                for(int i=0;i<3;i++)
                {
                    var card=buttons.Single(b=>b.name=="Relic"+i);
                    AssertManaLabel(card,"ManaCost",expected.RelicPrice(expected.Offer[i]));
                }
                var skip=(SiegeButton)buttons.Single(b=>b.name=="지나가기");
                Assert.That(skip.IsInteractable(),Is.True);
                yield return UntilSpendReady(skip);
                TapControl(skip,((RectTransform)skip.transform).rect.height*.5f,false);
                expected.Choose(-1);
                yield return null;
                Assert.That(run.Phase,Is.EqualTo("draw"));
                Assert.That(run.Wave,Is.EqualTo(10));
                Assert.That(FindButton("지나가기"),Is.Null);
                Assert.That(FindButton("Relic0"),Is.Null);
                Assert.That(run.Mana,Is.EqualTo(expected.Mana));
                Assert.That(run.Relics,Is.EqualTo(expected.Relics));
                AssertMana(expected.Mana);
                var backs=_canvas.GetComponentsInChildren<Button>().Where(b=>b.name.StartsWith("Card"));
                Assert.That(backs.Select(b=>b.name),Is.EquivalentTo(new[]{"Card0","Card1","Card2","Card3","Card4"}));
                Click("한 번에 공개");
                expected.Reveal(-1);
                Assert.That(run.Cards,Is.EqualTo(expected.Cards));
                Assert.That(run.Summons,Is.EqualTo(expected.Summons));
                Assert.That(run.Units.Select(u=>u.Id),Is.EqualTo(expected.Units.Select(u=>u.Id)));
                Assert.That(run.Mana,Is.EqualTo(expected.Mana));
                Assert.That(run.Relics,Is.EqualTo(expected.Relics));
                Assert.That(SummoningFaces().Length,Is.EqualTo(5));
                yield return null;
            }
            finally { strips.Remove(gate); }
        }

        [UnityTest]
        public IEnumerator TenthShopFallbackKeepsPurchasesAndHandAfterMerchantFailsTwice()
        {
            IEnumerator TapShop(SiegeButton button)
            {
                Assert.That(button,Is.Not.Null);
                Assert.That(button.IsInteractable(),Is.True,button.name);
                yield return UntilSpendReady(button);
                TapControl(button,((RectTransform)button.transform).rect.height*.5f,false);
            }

            // Each new screen gets exactly two failed render attempts, then a single user action.
            foreach(string action in new[]{"구매","지나가기","다시 시도"})
            {
                var run=ReachCastleShopRoute(10);
                var expected=ReachCastleShopRoute(10);
                void CheckState()
                {
                    Assert.That(run.Wave,Is.EqualTo(10),action);
                    Assert.That(run.Phase,Is.EqualTo(expected.Phase),action);
                    Assert.That(run.Offer,Is.EqualTo(expected.Offer),action);
                    Assert.That(run.Mana,Is.EqualTo(expected.Mana),action);
                    Assert.That(run.Relics,Is.EqualTo(expected.Relics),action);
                    Assert.That(run.BoughtRelic,Is.EqualTo(expected.BoughtRelic),action);
                    Assert.That(run.Potions,Is.EqualTo(expected.Potions),action);
                }

                var screen=CreateScreen("Failed merchant "+action);
                var strips=(Dictionary<string,Sprite[]>)typeof(SiegeScreen)
                    .GetField("_strips",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(screen);
                const string path="Fx/MerchantWave";
                strips.Add(path,System.Array.Empty<Sprite>());
                try
                {
                    for(int attempt=1;attempt<=2;attempt++)
                        LogAssert.Expect(LogType.Error,new Regex($@"\[Siege\] Redraw attempt={attempt} wave=10 phase=offer\b"));
                    BindRun(screen,run);
                    yield return null;
                    CheckState();
                    AssertText($"보부상     마력 {expected.Mana}");
                    Assert.That(Ready("다시 시도") && Ready("지나가기"),Is.True);
                    var wares=_canvas.GetComponentsInChildren<SiegeButton>()
                        .Where(b=>Regex.IsMatch(b.name,@"마력 \d+$")).ToArray();
                    Assert.That(wares.Length,Is.EqualTo(6));
                    for(int i=0;i<3;i++)
                        Assert.That(wares[i].name,Does.EndWith("마력 "+expected.RelicPrice(expected.Offer[i])));
                    for(int i=0;i<3;i++) Assert.That(wares[i+3].name,Does.EndWith("마력 "+expected.PotionPriceAt(i)));

                    // Restoring the asset must not trigger a command or change stock on its own.
                    strips.Remove(path);
                    yield return TapShop(action=="구매" ? wares[0] : (SiegeButton)FindButton(action));
                    if(action=="구매") Assert.That(expected.BuyRelic(expected.Offer[0]),Is.True);
                    if(action!="지나가기")
                    {
                        yield return null;
                        CheckState();
                        Assert.That(FindButton("다시 시도"),Is.Null);
                        AssertText("보부상의 유물");
                        AssertMana(expected.Mana);
                        Assert.That(FindButton("Relic0").IsInteractable(),Is.EqualTo(action!="구매"));
                        yield return TapShop((SiegeButton)FindButton(action=="구매" ? "계속" : "지나가기"));
                    }
                    expected.Choose(-1);
                    yield return null;
                    CheckState();
                    AssertUnopenedHand();
                    AssertMana(expected.Mana);
                    Assert.That(FindButton("다시 시도"),Is.Null);
                    Click("한 번에 공개");
                    expected.Reveal(-1);
                    CheckState();
                    Assert.That(run.Cards,Is.EqualTo(expected.Cards));
                    Assert.That(run.Summons,Is.EqualTo(expected.Summons));
                    Assert.That(SummoningFaces().Length,Is.EqualTo(5));
                }
                finally
                {
                    if(strips.TryGetValue(path,out var frames) && frames.Length==0) strips.Remove(path);
                    Object.Destroy(_host);
                }
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator GoldFramesFollowTheWholeHandAndDiamondsOnlyMarkSummoningCards()
        {
            var screen=CreateScreen("Hand markings");
            const BindingFlags flags=BindingFlags.NonPublic | BindingFlags.Instance;
            var hand=typeof(SiegeRun).GetField("_hand",flags);
            var json=Resources.Load<TextAsset>("SiegeBalance").text;
            // Guide examples use the indicated positions. The wheel must pick 5 and 4, never Ace.
            string[] ranks={"AK952","77Q93","KK773","888J2","56789","KJ752","777KK","9999A","56789","TJQKA","A2345"};
            string[] used={"0","01","0123","012","01234","01234","01234","0123","01234","01234","01234"};
            string[] sources={"0","0","02","0","34","0","03","0","0","0","34"};
            for(int r=0;r<ranks.Length;r++)
            {
                int expected=r==10 ? 4 : r;
                string suits=r is 5 or 8 or 9 ? "hhhhh" : "shcds";
                var cards=ranks[r].Select((v,i)=>v.ToString()+suits[i]).ToArray();
                var run=SiegeRun.Create(2,json);
                run.Choose(run.Offer[0]);
                hand.SetValue(run,cards);
                BindRun(screen,run);
                if(r==2)
                {
                    foreach(int slot in new[]{1,0,3,2}) Click("Card"+slot);
                    var tray=_canvas.transform.Find("SafeArea/Controls");
                    Assert.That(tray.GetComponentsInChildren<Image>().Count(img=>img.name=="RankBorder"),Is.EqualTo(4));
                    Assert.That(tray.GetComponentsInChildren<Image>().Count(img=>img.name=="SummoningSuit"),Is.EqualTo(2));
                    Click("Card4");
                    yield return WaitForTurn(run);
                }
                else Click("한 번에 공개");
                Assert.That(run.Rank,Is.EqualTo(expected),ranks[r]);
                Assert.That(run.SummonCards,Is.EquivalentTo(sources[r].Select(i=>cards[i-'0'])),ranks[r]);
                var displayed=SummoningFaces();
                Assert.That(displayed.Length,Is.EqualTo(5));
                AssertCardMarks(_canvas.transform.Find("SafeArea/Arrival"),"ResultCard",used[r],sources[r]);
                yield return null;
                if(r==4)
                {
                    yield return new WaitForSecondsRealtime(.95f);
                    Capture("StraightFive",HandResultAction,"족보");
                }
                typeof(SiegeScreen).GetMethod("DismissResult",flags).Invoke(screen,null);
                AssertCardMarks(_canvas.transform.Find("SafeArea/Controls"),"Face",used[r],sources[r]);
                Assert.That(Faces(),Is.EqualTo(displayed),ranks[r]);
            }
            Click("족보");
            for(int r=0;r<10;r++) AssertCardMarks(FindButton("Rank"+r),"Example",used[r],sources[r]);
        }

        internal static void AssertDealSlots(Canvas canvas, bool practice)
        {
            var buttons = canvas.GetComponentsInChildren<SiegeButton>();
            var table = canvas.GetComponentsInChildren<SiegeInlay>().Single(g => g.name == "TableInlay");
            Assert.That(table.raycastTarget, Is.False);
            for (int i = 0; i < 5; i++)
            {
                var card = buttons.Single(b => b.name == "Card" + i);
                Assert.That(card.transform.parent, Is.SameAs(table.transform.parent), card.name);
                Assert.That(card.transform.GetSiblingIndex(), Is.GreaterThan(table.transform.GetSiblingIndex()), card.name);
                Assert.That(card.image.color.a, Is.LessThanOrEqualTo(1f / 255f), card.name);
                Assert.That(card.image.raycastTarget && card.isActiveAndEnabled, Is.True, card.name);
                Assert.That(card.IsInteractable(), Is.EqualTo(!practice || i == 0), card.name);
                var back = card.transform.Find("Back").GetComponent<Image>();
                Assert.That(back.isActiveAndEnabled && !back.raycastTarget, Is.True, card.name);
                Assert.That(back.sprite, Is.Not.Null, card.name);
                Assert.That(back.color.a, Is.EqualTo(1f), card.name);
            }
        }

        [UnityTest]
        public IEnumerator DealingCardsCrossTransparentSlotsWithoutLosingInput()
        {
            var run = WithOpening(2, 29);
            run.Choose(29);
            ShowRun(run);
            var screen = _host.GetComponent<SiegeScreen>();
            screen.enabled = false;
            yield return null;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var start = typeof(SiegeScreen).GetField("_dealStart", flags);
            var animate = typeof(SiegeScreen).GetMethod("AnimateDeal", flags);
            var title = (TMP_Text)typeof(SiegeScreen).GetField("_dealTitle",flags).GetValue(screen);
            var names = Enumerable.Range(0, 5).Select(i => "Card" + i).ToArray();
            var corners = new Vector3[4];
            // The lower right corner of each moving back used to disappear under the next empty slot.
            int index = 0;
            foreach (int ms in new[] { 149, 218, 290 })
            {
                start.SetValue(screen, Time.unscaledTime - ms * .001f);
                animate.Invoke(screen, null);
                Assert.That(title.alpha,Is.Zero,"Moving backs still cross the caption");
                AssertDealSlots(_canvas, false);
                var back = (RectTransform)FindButton(names[index]).transform.Find("Back");
                var next = (RectTransform)FindButton(names[index + 1]).transform;
                back.GetWorldCorners(corners);
                Assert.That(corners.Any(p => next.rect.Contains(next.InverseTransformPoint(p))), Is.True, $"Deal {ms} ms");
                CaptureEffect("Deal" + ms, names);
                index++;
            }
            start.SetValue(screen,Time.unscaledTime-.49f);
            animate.Invoke(screen,null);
            Assert.That(title.alpha,Is.GreaterThan(0).And.LessThan(1));
            start.SetValue(screen,Time.unscaledTime-.57f);
            animate.Invoke(screen,null);
            Assert.That(title.alpha,Is.EqualTo(1));
            // Restore the overlay's raycast depth after the last camera capture.
            yield return null;
            var pending = (SiegeButton)FindButton("Card4");
            TapControl(pending, ((RectTransform)pending.transform).rect.height * .5f, false);
            Assert.That(run.Cards[4], Is.Not.Null);
            Assert.That(run.Cards.Count(c => c != null), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RevealedFacesDoNotRaiseTooltipsUnderAStationaryPointer()
        {
            var run=WithOpening(2,29);
            run.Choose(29);
            ShowRun(run);
            yield return null;
            var hint=_canvas.transform.Find("SafeArea/Hint");
            var pointer=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};
            var hits=new List<RaycastResult>();
            var cast=_canvas.GetComponent<GraphicRaycaster>();
            int open=0;
            foreach(int i in new[]{2,0,1,3})
            {
                var button=FindButton("Card"+i);
                pointer.position=RectTransformUtility.WorldToScreenPoint(null,button.transform.position);
                Click("Card"+i);
                yield return null;
                hits.Clear();
                cast.Raycast(pointer,hits);
                Assert.That(hits,Is.Not.Empty);
                var hit=hits[0].gameObject;
                ExecuteEvents.ExecuteHierarchy(hit,pointer,ExecuteEvents.pointerEnterHandler);
                ExecuteEvents.ExecuteHierarchy(hit,pointer,ExecuteEvents.pointerMoveHandler);
                ExecuteEvents.ExecuteHierarchy(hit,pointer,ExecuteEvents.pointerClickHandler);
                yield return null;
                Assert.That(Faces().Length,Is.EqualTo(++open));
                Assert.That(hint.gameObject.activeSelf,Is.False);
                Assert.That(_canvas.GetComponentsInChildren<Image>().Where(v=>v.name=="Face")
                    .Any(v=>v.GetComponent<SiegePointer>()!=null),Is.False);
            }
            Capture("RevealNoTip","Card4","한 번에 공개");
            Click("Card4");
            Assert.That(run.Phase,Is.EqualTo("draw"));
            Assert.That(FindButton("Card4").transform.Find("Heartbeat"),Is.Not.Null);
            Click("한 번에 공개");
            Assert.That(run.Phase,Is.EqualTo("draw"));
            yield return WaitForTurn(run);
            Assert.That(hint.gameObject.activeSelf,Is.False);
            Assert.That(run.Phase,Is.EqualTo("prepare"));
            Assert.That(_canvas.transform.Find("SafeArea/Arrival/SummonRank").gameObject.activeSelf,Is.True);
            Click("족보");
            Assert.That(FindButton("닫기"),Is.Not.Null);
            Assert.That(run.Phase,Is.EqualTo("prepare"));
            Object.Destroy(_host);
            yield return null;
        }

        [UnityTest]
        public IEnumerator DesktopShortcutsRespectGuideAndTouchMode()
        {
            var run = WithOpening(2, 43);
            run.Choose(43);
            var slots = (SiegePotion[])typeof(SiegeRun).GetField("_potions", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(run);
            slots[1] = SiegePotion.Guard;
            slots[2] = SiegePotion.Frost;
            ShowRun(run);
            var screen = _host.GetComponent<SiegeScreen>();
            var settings = UnityEngine.InputSystem.InputSystem.settings;
            var background = settings.backgroundBehavior;
            var editor = settings.editorInputBehaviorInPlayMode;
            settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            // The batch player has no focused window. Feed the real keyboard state to the same handler once.
            screen.enabled = false;
            var handler = typeof(SiegeScreen).GetMethod("HandleDesktopKeys", BindingFlags.Instance | BindingFlags.NonPublic);
            var keyboard = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            void Tap(UnityEngine.InputSystem.Key key)
            {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(key));
                UnityEngine.InputSystem.InputSystem.Update();
                Assert.That(keyboard[key].wasPressedThisFrame, Is.True, key.ToString());
                if (key == UnityEngine.InputSystem.Key.Escape)
                {
                    keyboard.MakeCurrent();
                    typeof(SiegeScreen).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(screen, null);
                }
                else if (key == UnityEngine.InputSystem.Key.F11)
                {
                    keyboard.MakeCurrent();
                    typeof(SiegeScreen).GetMethod("UpdateDisplay", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(screen, null);
                }
                else handler.Invoke(screen, new object[] { keyboard });
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                UnityEngine.InputSystem.InputSystem.Update();
            }
            try
            {
                yield return null;
                var mode = typeof(SiegeScreen).GetField("_displayMode", BindingFlags.Instance | BindingFlags.NonPublic);
                var before = (run.Wave, run.Phase, run.Mana, run.Relics.Count);
                typeof(SiegeScreen).GetMethod("ShowRecovery", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(screen, null);
                Assert.That(Ready("다시 시도"), Is.True);
                Capture("RecoveryHelp", "다시 시도");
                Tap(UnityEngine.InputSystem.Key.Escape);
                Assert.That(FindButton("다시 시도"), Is.Null);
                Assert.That((run.Wave, run.Phase, run.Mana, run.Relics.Count), Is.EqualTo(before));
                Assert.That(Ready("한 번에 공개"), Is.True);
                Tap(UnityEngine.InputSystem.Key.F11);
                Assert.That((int)mode.GetValue(screen), Is.EqualTo(TouchLayout ? 0 : 1));
                yield return new WaitForSecondsRealtime(.22f);
                Tap(UnityEngine.InputSystem.Key.F11);
                Assert.That((int)mode.GetValue(screen), Is.Zero);
                yield return new WaitForSecondsRealtime(.22f);
                Tap(UnityEngine.InputSystem.Key.Tab);
                yield return new WaitForSecondsRealtime(.22f);
                Assert.That(FindButton("닫기") != null, Is.EqualTo(!TouchLayout));
                Tap(UnityEngine.InputSystem.Key.Space);
                Assert.That(run.Phase, Is.EqualTo("draw"));
                if (!TouchLayout)
                {
                    Tap(UnityEngine.InputSystem.Key.Tab);
                    Tap(UnityEngine.InputSystem.Key.Space);
                    Assert.That(run.Phase, Is.EqualTo("draw"), "Block input during guide close.");
                    yield return new WaitForSecondsRealtime(.22f);
                    Tap(UnityEngine.InputSystem.Key.Space);
                    Assert.That(run.Phase, Is.EqualTo("prepare"));
                    var overlay=_canvas.transform.Find("SafeArea/Arrival/SummonRank");
                    Assert.That(overlay.gameObject.activeSelf,Is.True);
                    var alliesBefore=run.Units.Where(u=>u.Ally).Select(u=>u.Id).ToArray();
                    var cardsBefore=run.Cards.ToArray();
                    // This must be a dismissal even after the accidental-click guard expires.
                    yield return new WaitForSecondsRealtime(.28f);
                    Tap(UnityEngine.InputSystem.Key.Space);
                    Assert.That(run.Phase,Is.EqualTo("prepare"),"Dismiss the result before starting battle.");
                    Assert.That(overlay.gameObject.activeSelf,Is.False);
                    Assert.That(FindButton("전투 시작"),Is.Not.Null);
                    Assert.That(SummonCircles(),Is.Not.Empty,"Do not skip the arrivals.");
                    Assert.That(run.Units.Where(u=>u.Ally).Select(u=>u.Id),Is.EqualTo(alliesBefore));
                    Assert.That(run.Cards,Is.EqualTo(cardsBefore));
                    yield return new WaitForSecondsRealtime(.25f);
                    var keys = new[] { UnityEngine.InputSystem.Key.Q, UnityEngine.InputSystem.Key.W, UnityEngine.InputSystem.Key.E };
                    for (int i = 0; i < keys.Length; i++)
                    {
                        Tap(keys[i]);
                        Assert.That(run.IsPotionReserved(i), Is.True);
                        Tap(keys[i]);
                        Assert.That(run.IsPotionReserved(i), Is.False);
                    }
                    Assert.That(run.Potions, Is.EqualTo(3));
                    slots[0] = SiegePotion.None;
                    Tap(UnityEngine.InputSystem.Key.Space);
                    Assert.That(run.Phase, Is.EqualTo("battle"));
                    Assert.That((float)typeof(SiegeButton).GetField("EarliestPress", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(FindButton("PotionSlot1")), Is.LessThanOrEqualTo(Time.unscaledTime));
                    var chord = new UnityEngine.InputSystem.LowLevel.KeyboardState(
                        UnityEngine.InputSystem.Key.Q, UnityEngine.InputSystem.Key.W, UnityEngine.InputSystem.Key.E);
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, chord);
                    UnityEngine.InputSystem.InputSystem.Update();
                    handler.Invoke(screen, new object[] { keyboard });
                    Assert.That(run.PotionSecondsLeft, Is.Positive);
                    Assert.That(run.FrostSecondsLeft, Is.Positive);
                    Assert.That(run.Potions, Is.Zero);

                    // Press again before the battle button arms. Holding that key must never
                    // also start the fight once the guard expires.
                    var quick=WithOpening(2,43);
                    quick.Choose(43);
                    BindRun(screen,quick);
                    yield return new WaitForSecondsRealtime(.22f);
                    Tap(UnityEngine.InputSystem.Key.Space);
                    var result=_canvas.transform.Find("SafeArea/Arrival/SummonRank");
                    Assert.That(result.gameObject.activeSelf,Is.True);
                    var held=new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Space);
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,held);
                    UnityEngine.InputSystem.InputSystem.Update();
                    handler.Invoke(screen,new object[]{keyboard});
                    Assert.That(result.gameObject.activeSelf,Is.False);
                    yield return new WaitForSecondsRealtime(.25f);
                    UnityEngine.InputSystem.InputSystem.Update();
                    handler.Invoke(screen,new object[]{keyboard});
                    Assert.That(quick.Phase,Is.EqualTo("prepare"));
                    Assert.That(quick.Units.Any(u=>u.Ally),Is.True);

                    // Release the held key before testing a separate press on the next hand.
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
                        new UnityEngine.InputSystem.LowLevel.KeyboardState());
                    UnityEngine.InputSystem.InputSystem.Update();
                    Assert.That(keyboard.spaceKey.isPressed, Is.False);
                    var manual=WithOpening(2,43);
                    manual.Choose(43);
                    BindRun(screen,manual);
                    for (int n=0;n<5;n++) Click("Card"+n);
                    Tap(UnityEngine.InputSystem.Key.Space);
                    Assert.That(manual.Phase,Is.EqualTo("draw"));
                    screen.enabled=true;
                    float deadline=Time.unscaledTime+6;
                    while (manual.Phase=="draw" && Time.unscaledTime<deadline) yield return null;
                    yield return new WaitForSecondsRealtime(.35f);
                    Tap(UnityEngine.InputSystem.Key.Space);
                    Assert.That(manual.Phase,Is.EqualTo("prepare"));
                    Assert.That(FindButton("전투 시작"),Is.Null);
                    Assert.That(_canvas.transform.Find("SafeArea/Arrival/SummonRank"),Is.Null);
                    Assert.That(Faces().Length,Is.EqualTo(5));
                }
                else
                {
                    run.Reveal(-1);
                    BindRun(screen, run);
                    Tap(UnityEngine.InputSystem.Key.Q);
                    Tap(UnityEngine.InputSystem.Key.W);
                    Tap(UnityEngine.InputSystem.Key.E);
                    Assert.That(Enumerable.Range(0, 3).Any(run.IsPotionReserved), Is.False);
                }
            }
            finally
            {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editor;
            }
        }

        [UnityTest]
        public IEnumerator WaveAndUnitHintsUseTheLiveHud()
        {
            var run = WithOpening(2, 43);
            ShowRun(run);
            var original = run.Offer.ToArray();
            Click("설정");
            Click("게임 종료");
            Click("취소");
            Click("닫기");
            Assert.That(run.Offer, Is.EqualTo(original));
            Click("Relic0");
            yield return null;
            var hud = _canvas.transform.Find("SafeArea/Controls");
            var track = hud.GetComponentsInChildren<RectTransform>().Single(t => t.name == "WaveTrack");
            var hint = _canvas.transform.Find("SafeArea/Hint");
            var screen = _host.GetComponent<SiegeScreen>();
            string Inspect(Transform target)
            {
                Canvas.ForceUpdateCanvases();
                var point = RectTransformUtility.WorldToScreenPoint(null, target.position);
                var data = new PointerEventData(EventSystem.current) { position=point, button=PointerEventData.InputButton.Left };
                Assert.That(target.GetComponent<Image>().raycastTarget, Is.True);
                if (TouchLayout)
                    Assert.That(ExecuteEvents.Execute(target.gameObject, data, ExecuteEvents.pointerClickHandler), Is.True);
                else
                {
                    Assert.That(ExecuteEvents.Execute(target.gameObject, data, ExecuteEvents.pointerEnterHandler), Is.True);
                    typeof(SiegeScreen).GetMethod("ShowTip", BindingFlags.NonPublic | BindingFlags.Instance)
                        .Invoke(screen, new object[] { point });
                }
                var label = hint.GetComponentInChildren<TMP_Text>();
                label.ForceMeshUpdate();
                Assert.That(label.isTextOverflowing, Is.False, label.text);
                return label.text;
            }
            for (int wave=1;wave<=10;wave++)
            {
                var node = track.Find("WaveInfo"+wave);
                Assert.That(node, Is.Not.Null);
                string info = Inspect(node);
                Assert.That(info, Does.Contain(wave+"라운드"));
                Assert.That(info.Contains("보부상"), Is.EqualTo(wave%5==0));
                if (wave==10)
                {
                    Assert.That(info, Does.Contain("성왕 아르덴 ×1").And.Contain("근위 기사 ×2"));
                    Capture("WaveHint", "한 번에 공개", "족보");
                }
            }
            Assert.That(track.GetComponentsInChildren<RectTransform>().Count(t => t.name=="WaveLine"), Is.EqualTo(1));
            var knight = _canvas.transform.Find("SafeArea/Field").GetComponentsInChildren<RectTransform>()
                .First(t => t.name=="UnitInfo" && t.parent.name=="knight");
            string stats = Inspect(knight);
            Assert.That(track.GetComponentsInChildren<RectTransform>().Any(t => t.name=="WaveLine"), Is.False);
            Assert.That(stats, Does.Contain("왕국 검사").And.Contain("HP").And.Contain("공격력").And.Contain("단일 공격"));
            Assert.That(stats.Split('\n').Length, Is.EqualTo(3));
            var box = (RectTransform)hint.GetComponentInChildren<TMP_Text>().transform.parent;
            Assert.That(box.rect.width, Is.LessThan(400));
            Assert.That(box.rect.height, Is.LessThan(155));
            Capture("UnitHint", "한 번에 공개", "족보");
            Assert.That(Inspect(InventoryIcon(43).transform), Does.Contain("악마의 계약"));
            Assert.That(box.rect.width, Is.EqualTo(526));
            AssertUnopenedHand();
            run.Reveal(-1);
            typeof(SiegeScreen).GetMethod("Redraw", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(screen,null);
            yield return null;
            var ally = _canvas.transform.Find("SafeArea/Field").GetComponentsInChildren<RectTransform>()
                .First(t => t.name=="UnitInfo" && t.parent.name=="s2");
            var description=Inspect(ally);
            Assert.That(description, Does.Contain("언커먼").And.Contain("흡혈박쥐").And.Contain("치명타"));
            Assert.That(description.Split('\n').Length, Is.EqualTo(3));
            Capture("AllyGrade","족보","전투 시작");
        }

        [UnityTest]
        public IEnumerator PreviewSeparatesHornWithoutShowingTheUnitOrItsEffectEarly()
        {
            var run = WithOpening(2, 29);
            run.Choose(29);
            ShowRun(run);
            yield return null;
            Click("한 번에 공개");
            float start = Time.unscaledTime;
            while (Time.unscaledTime-start < 1.58f) yield return null;
            var roster = _canvas.transform.Find("SafeArea/Arrival/SummonRank/HandResult/SummonRoster");
            Assert.That(run.Summons.Distinct().Count(), Is.EqualTo(3));
            Assert.That(roster.GetComponentsInChildren<Image>().Count(img=>img.name.StartsWith("Preview_")), Is.EqualTo(2));
            Assert.That(roster.Find("Preview_d3"), Is.Null);
            var bonus=roster.parent.parent.Find("RelicSummons");
            Assert.That(bonus.GetComponent<CanvasGroup>().alpha,Is.GreaterThan(.95f));
            var row=bonus.Find("Source_29_d3");
            Assert.That(row.gameObject.activeInHierarchy,Is.True);
            var lines=row.GetComponentsInChildren<TMP_Text>().Select(t=>t.text).ToArray();
            Assert.That(lines,Does.Contain("구원의 나팔"));
            Assert.That(lines,Does.Contain("강철 골렘 ×1"));
            Assert.That(row.GetComponentsInChildren<Image>().Any(img=>img.sprite!=null),Is.True);
            Assert.That(run.SummonSources.Count(id=>id==29),Is.EqualTo(1));
            var target = _canvas.GetComponentsInChildren<CanvasGroup>().Single(group=>group.name=="RelicEffect_29");
            Assert.That(target.alpha, Is.Zero);
            Capture("HornResult", "족보", HandResultAction);
            while (Time.unscaledTime-start < 5.35f && target && target.alpha==0) yield return null;
            Assert.That(target && target.alpha>0, Is.True, "The horn mark should accompany its unit.");
            Assert.That(roster.gameObject.activeInHierarchy, Is.False);
            Assert.That(bonus && bonus.gameObject.activeInHierarchy,Is.False);
            Click("전투 시작");
            Assert.That(run.Phase, Is.EqualTo("battle"));
            Assert.That(SummonCircles(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator FormationFreeDropPersistsAndOccupiedFeetStayInPlace()
        {
            var run=SiegeRun.Create(5, Resources.Load<TextAsset>("SiegeBalance").text);
            run.Choose(13);
            run.Reveal(-1);
            Assert.That(run.Units.Count(u=>u.Ally), Is.EqualTo(3));
            var screen=CreateScreen("Formation");
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            typeof(SiegeScreen).GetField("_coach",flags).SetValue(screen,false);
            BindRun(screen,run);
            yield return null;
            var safe=(RectTransform)_canvas.transform.Find("SafeArea");
            var layer=safe.Find("PlacementFloor");
            Vector2 Foot(float x,float y,float lift=0)
            {
                var p=(Vector2)typeof(SiegeScreen).GetMethod("PreparationPoint",flags).Invoke(screen,new object[]{x,y});
                return RectTransformUtility.WorldToScreenPoint(null,safe.TransformPoint(new Vector3(p.x-800,450-p.y+lift)));
            }
            GameObject Hit(Vector2 point)
            {
                Canvas.ForceUpdateCanvases();
                var hits=new List<RaycastResult>();
                _canvas.GetComponent<GraphicRaycaster>().Raycast(new PointerEventData(EventSystem.current){position=point},hits);
                Assert.That(hits, Is.Not.Empty);
                return hits[0].gameObject;
            }
            var data=new PointerEventData(EventSystem.current) {pointerId=TouchLayout ? 4 : -1, button=PointerEventData.InputButton.Left};
            GameObject Grab(SiegeUnit unit)
            {
                data.position=data.pressPosition=Foot(unit.X,unit.Y,20);
                var hit=Hit(data.position);
                Assert.That(hit.name,Is.EqualTo("UnitInfo"));
                ExecuteEvents.Execute(hit,data,ExecuteEvents.beginDragHandler);
                Assert.That((int)typeof(SiegeScreen).GetField("_picked",flags).GetValue(screen),Is.EqualTo(unit.Id));
                return hit;
            }
            void Release(GameObject hit, Vector2 destination)
            {
                data.position=destination;
                ExecuteEvents.Execute(hit,data,ExecuteEvents.endDragHandler);
                Assert.That(layer.gameObject.activeSelf,Is.False);
            }
            var first=run.Units.Single(u=>u.Id==5);
            var second=run.Units.Single(u=>u.Id==6);
            var army=run.Units.Single(u=>u.Id==7);
            var startA=new Vector2(first.X,first.Y);
            var startB=new Vector2(second.X,second.Y);
            Assert.That(run.HasPlacements,Is.False);
            Assert.That(FindButton("배치"),Is.Null);
            Capture("FormationBefore","족보","전투 시작");
            void CheckPreview(bool occupied)
            {
                Assert.That(layer.Find("SwapHint"),Is.Null);
                var shadow=(Image)typeof(SiegeScreen).GetField("_dropShadow",flags).GetValue(screen);
                Assert.That((Color32)shadow.color,Is.EqualTo(occupied ?
                    new Color32(246,80,69,255) : new Color32(22,12,33,92)));
            }
            Assert.That(run.CanPlaceUnit(first.Id,second.X-8,second.Y),Is.False);
            Assert.That(run.CanPlaceUnit(first.Id,second.X-8.125,second.Y),Is.True);
            foreach(float offset in new[]{0f,7.875f})
            {
                var blocked=Grab(first);
                data.position=Foot(second.X-offset,second.Y);
                ExecuteEvents.Execute(blocked,data,ExecuteEvents.dragHandler);
                CheckPreview(true);
                Release(blocked,data.position);
                Assert.That(new Vector2(first.X,first.Y),Is.EqualTo(startA));
                Assert.That(new Vector2(second.X,second.Y),Is.EqualTo(startB));
                Assert.That(run.HasPlacements,Is.False);
                Assert.That(FindButton("자동 배치"),Is.Null);
            }
            var free=Grab(first);
            data.position=Foot(second.X-8.125f,second.Y);
            ExecuteEvents.Execute(free,data,ExecuteEvents.dragHandler);
            CheckPreview(false);
            Release(free,data.position);
            Assert.That(first.X,Is.EqualTo(startB.x-8.125f).Within(.002f));
            Assert.That(new Vector2(second.X,second.Y),Is.EqualTo(startB));
            Assert.That(run.IsPlaced(first.Id),Is.True);
            yield return null;
            Click("자동 배치");
            yield return null;
            Assert.That(run.HasPlacements,Is.False);
            Assert.That(new Vector2(first.X,first.Y),Is.EqualTo(startA));
            const float x=61.375f,y=23.625f;
            var held=Grab(army);
            data.position=Foot(x,y);
            ExecuteEvents.Execute(held,data,ExecuteEvents.dragHandler);
            Assert.That(layer.gameObject.activeSelf,Is.True);
            Assert.That(layer.childCount,Is.LessThan(10),"No tiled overlay.");
            CheckPreview(false);
            yield return null;
            Capture("FormationDrag","전투 시작");
            Release(held,Foot(x,y));
            Assert.That(run.IsPlaced(7),Is.True);
            void AtDropPoint()
            {
                Assert.That(army.X,Is.EqualTo(x).Within(.002f));
                Assert.That(army.Y,Is.EqualTo(y).Within(.002f));
            }
            AtDropPoint();
            yield return null;
            Release(Grab(army),Foot(330,68));
            AtDropPoint();

            // A touch may end after the app is resumed. Do not commit the pending move.
            var interrupted=Grab(army);
            data.position=Foot(145,85);
            ExecuteEvents.Execute(interrupted,data,ExecuteEvents.dragHandler);
            CheckPreview(false);
            var actor=(CanvasGroup)typeof(SiegeScreen).GetField("_heldActor",flags).GetValue(screen);
            Assert.That(actor.alpha,Is.LessThan(1f));
            Click("전투 시작");
            Assert.That(run.Phase,Is.EqualTo("prepare"),"Dragging must block battle input.");
            var pause=typeof(SiegeScreen).GetMethod("OnApplicationPause",flags);
            pause.Invoke(screen,new object[]{true});
            Assert.That(layer.gameObject.activeSelf,Is.False);
            Assert.That(actor.alpha,Is.EqualTo(1f));
            Assert.That((bool)typeof(SiegeScreen).GetProperty("DraggingArmy",flags).GetValue(screen),Is.False);
            AtDropPoint();
            pause.Invoke(screen,new object[]{false});
            Release(interrupted,data.position);
            AtDropPoint();
            Assert.That(run.IsPlaced(7),Is.True);
            Assert.That(new Vector2(first.X,first.Y),Is.EqualTo(startA));
            Assert.That(new Vector2(second.X,second.Y),Is.EqualTo(startB));
            var fight=(SiegeButton)FindButton("전투 시작");
            yield return UntilSpendReady(fight);
            TapControl(fight,((RectTransform)fight.transform).rect.height*.5f,false);
            Assert.That(run.Phase,Is.EqualTo("battle"));
            Assert.That(FindButton("자동 배치"),Is.Null);
            Assert.That(layer.gameObject.activeSelf,Is.False);
            AtDropPoint();
            run.Tick(120f);
            Assert.That(run.Wave,Is.EqualTo(2));
            Assert.That(run.IsPlaced(7),Is.True);
            run.Reveal(-1);
            BindRun(screen,run);
            AtDropPoint();
            Assert.That(run.Units.Count(u=>run.IsPlaced(u.Id)),Is.EqualTo(1));
            Capture("FormationSurvivor","자동 배치","전투 시작");
            Object.Destroy(_host);
            yield return null;
        }

        [UnityTest] public IEnumerator FormationFeetStayOnTheExpandedGround() => CheckPlacementContinuity(false);
        [UnityTest] public IEnumerator PracticeDragonKeepsItsSizeAndFeetAtBattleStart() => CheckPlacementContinuity(true);

        private IEnumerator CheckPlacementContinuity(bool practice)
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var json=Resources.Load<TextAsset>("SiegeBalance").text;
            var run=practice ? SiegeRun.CreatePractice(json) : SiegeRun.Create(5,json);
            run.Choose(practice ? run.Offer[0] : 13);
            run.Reveal(-1);
            if (practice) run.Upgrade(3);
            var screen=CreateScreen("Placement continuity");
            screen.enabled=false;
            var type=typeof(SiegeScreen);
            type.GetField("_coach",flags).SetValue(screen,practice);
            type.GetField("_practiced",flags).SetValue(screen,practice);
            BindRun(screen,run);
            yield return null;
            var safe=(RectTransform)_canvas.transform.Find("SafeArea");
            var unit=run.Units.Last(u=>u.Ally);
            // The overlay raycaster clips to the actual Game View. CaptureViews renders
            // the full 1280 x 591 phone separately, then restores this interactive viewport.
            type.GetMethod("Fit",flags).Invoke(screen,null);
            Canvas.ForceUpdateCanvases();
            var views=(IDictionary)type.GetField("_actorById",flags).GetValue(screen);
            RectTransform Actor()
            {
                var actor=views[unit.Id];
                return (RectTransform)actor.GetType().GetField("Root").GetValue(actor);
            }
            Vector2 Point(float x,float y) =>
                (Vector2)type.GetMethod("PreparationPoint",flags).Invoke(screen,new object[]{x,y});
            Vector2 Pixel(Vector2 p) => RectTransformUtility.WorldToScreenPoint(null,
                safe.TransformPoint(new Vector3(p.x-800,450-p.y)));
            Vector2 Ground(RectTransform root) => RectTransformUtility.WorldToScreenPoint(null,
                root.TransformPoint(new Vector3(0,root.rect.yMin)));
            GameObject Hit(Vector2 pixel)
            {
                Canvas.ForceUpdateCanvases();
                var hits=new List<RaycastResult>();
                _canvas.GetComponent<GraphicRaycaster>().Raycast(new PointerEventData(EventSystem.current){position=pixel},hits);
                Assert.That(hits,Is.Not.Empty);
                Assert.That(hits[0].gameObject.name,Is.EqualTo("UnitInfo"));
                return hits[0].gameObject;
            }
            var top=Point(44,10);
            var bottom=Point(44,126);
            float upper=TouchLayout ? 252 : 292;
            float lower=TouchLayout ? 626 : 700;
            Assert.That(Point(240,10).x-top.x,Is.GreaterThan(710));
            Assert.That(top.y,Is.EqualTo(upper).Within(.25f));
            Assert.That(bottom.y,Is.EqualTo(lower).Within(.25f));
            Assert.That(Point(240,10).y,Is.EqualTo(upper-50.96f).Within(.25f));
            Assert.That(Point(240,126).y,Is.EqualTo(lower-50.96f).Within(.25f));
            Assert.That(bottom.y+9,Is.LessThan(TouchLayout ? 643 : 730));
            var pointer=new PointerEventData(EventSystem.current){pointerId=TouchLayout ? 5 : -1};
            pointer.position=pointer.pressPosition=Pixel(Point(unit.X,unit.Y)-Vector2.up*20);
            var source=Hit(pointer.position);
            ExecuteEvents.Execute(source,pointer,ExecuteEvents.beginDragHandler);
            Assert.That(type.GetField("_picked",flags).GetValue(screen),Is.EqualTo(unit.Id));
            // About four reference pixels inside the slanted lower edge, independent of the inverse map.
            var drop=Pixel(new Vector2(954,TouchLayout ? 575 : 649));
            void CheckLessonClear()
            {
                if (!practice) return;
                var lesson=(RectTransform)type.GetField("_coachLine",flags).GetValue(screen);
                if (!lesson || !lesson.gameObject.activeInHierarchy) return;
                Assert.That(RectTransformUtility.RectangleContainsScreenPoint(lesson,drop,null),Is.False,
                    "The lesson panel must leave the lower footprint visible.");
            }
            pointer.position=drop;
            ExecuteEvents.Execute(source,pointer,ExecuteEvents.dragHandler);
            type.GetMethod("RefreshCoach",flags).Invoke(screen,null);
            CheckLessonClear();
            var shadow=(Image)type.GetField("_dropShadow",flags).GetValue(screen);
            Assert.That(Vector2.Distance(RectTransformUtility.WorldToScreenPoint(null,shadow.transform.position),drop),
                Is.LessThan(.25f));
            var held=(Image)type.GetField("_dragFigure",flags).GetValue(screen);
            var expected=new Vector3[4];
            held.rectTransform.GetWorldCorners(expected);
            string stage=practice ? "PracticeFoot" : "FormationFoot";
            Capture(stage+"Drag","전투 시작");
            ExecuteEvents.Execute(source,pointer,ExecuteEvents.endDragHandler);
            Assert.That(run.IsPlaced(unit.Id),Is.True);
            Assert.That(unit.X,Is.InRange(44,240));
            Assert.That(unit.Y,Is.InRange(124,126));
            void AssertFoot()
            {
                var root=Actor();
                Assert.That(Vector2.Distance(Ground(root),drop),Is.LessThan(.25f));
                var figure=root.GetComponentsInChildren<Image>().Single(img=>img.name=="Units/"+unit.Key);
                var actual=new Vector3[4];
                figure.rectTransform.GetWorldCorners(actual);
                for(int i=0;i<4;i++) Assert.That(Vector3.Distance(expected[i],actual[i]),Is.LessThan(.25f));
            }
            AssertFoot();
            // DropPlacement rebuilds the actors. Raycast after the new graphics have a canvas depth.
            yield return null;
            type.GetMethod("RefreshCoach",flags).Invoke(screen,null);
            CheckLessonClear();
            pointer.position=pointer.pressPosition=Pixel(Point(unit.X,unit.Y)-Vector2.up*20);
            var placed=Hit(pointer.position);
            Assert.That(placed.transform.parent,Is.EqualTo(Actor()));
            Capture(stage+"Placed","전투 시작","자동 배치");
            // Grab the lower body again. Releasing at the same footprint must not move the unit.
            ExecuteEvents.Execute(placed,pointer,ExecuteEvents.beginDragHandler);
            Assert.That(type.GetField("_picked",flags).GetValue(screen),Is.EqualTo(unit.Id));
            pointer.position=drop;
            ExecuteEvents.Execute(placed,pointer,ExecuteEvents.endDragHandler);
            Assert.That(run.IsPlaced(unit.Id),Is.True);
            AssertFoot();
            var fight=(SiegeButton)FindButton("전투 시작");
            yield return UntilSpendReady(fight);
            TapControl(fight,((RectTransform)fight.transform).rect.height*.5f,false);
            Assert.That(run.Phase,Is.EqualTo("battle"));
            AssertFoot();
            Capture(stage+"Battle","일시정지");
        }

        [UnityTest]
        public IEnumerator FormationCanSelectAllFiftyEightAllies()
        {
            var run=DenseFormation(1723935696,45, legacyEasy:83);
            run.Reveal(-1);
            Assert.That(run.Units.Count(u=>u.Ally),Is.EqualTo(58));
            ShowRun(run);
            yield return null;
            Capture("FormationCrowd","전투 시작");
            var screen=_host.GetComponent<SiegeScreen>();
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var safe=(RectTransform)_canvas.transform.Find("SafeArea");
            var cast=_canvas.GetComponent<GraphicRaycaster>();
            var p=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};
            var hits=new List<RaycastResult>();
            foreach(var unit in run.Units.Where(u=>u.Ally))
            {
                var foot=(Vector2)typeof(SiegeScreen).GetMethod("PreparationPoint",flags).Invoke(screen,new object[]{unit.X,unit.Y});
                p.position=p.pressPosition=RectTransformUtility.WorldToScreenPoint(null,safe.TransformPoint(new Vector3(foot.x-800,450-foot.y+20)));
                hits.Clear();
                cast.Raycast(p,hits);
                Assert.That(hits,Is.Not.Empty);
                Assert.That(hits[0].gameObject.name,Is.EqualTo("UnitInfo"),unit.Key+" "+unit.Id);
                ExecuteEvents.Execute(hits[0].gameObject,p,ExecuteEvents.beginDragHandler);
                Assert.That((int)typeof(SiegeScreen).GetField("_picked",flags).GetValue(screen),Is.EqualTo(unit.Id));
                p.position=Vector2.zero;
                ExecuteEvents.Execute(hits[0].gameObject,p,ExecuteEvents.endDragHandler);
            }
            Assert.That(run.HasPlacements,Is.False);
            Object.Destroy(_host);
            yield return null;
        }

        private void ShowRun(SiegeRun run)
        {
            BindRun(CreateScreen("Siege effects"), run);
        }

        private static void BindRun(SiegeScreen screen, SiegeRun run)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(SiegeScreen).GetField("_run", flags).SetValue(screen, run);
            typeof(SiegeScreen).GetMethod("Redraw", flags).Invoke(screen, null);
        }

        private IEnumerator WaitForTurn(SiegeRun run)
        {
            var screen=_host.GetComponent<SiegeScreen>();
            var slot=typeof(SiegeScreen).GetField("_turnSlot",BindingFlags.Instance|BindingFlags.NonPublic);
            float start=Time.unscaledTime;
            while((int)slot.GetValue(screen)>=0 && Time.unscaledTime-start<8f) yield return null;
            Assert.That((int)slot.GetValue(screen),Is.EqualTo(-1));
            Assert.That(run.Phase,Is.EqualTo("prepare"));
        }

        [UnityTest]
        public IEnumerator ManualLastFaceStaysFullSizeBeforeOneSummonAndRestartCancelsTheHold()
        {
            var run=WithOpening(2,43);
            run.Choose(43);
            ShowRun(run);
            yield return null;
            var screen=_host.GetComponent<SiegeScreen>();
            var controls=_canvas.transform.Find("SafeArea/Controls");
            const string overlay="SafeArea/Arrival/SummonRank";
            foreach (int i in new[]{4,0,3,1,2}) Click("Card"+i);
            Click("Card2");
            Click("한 번에 공개");
            Assert.That(run.Cards[2],Is.Null);
            float started=Time.unscaledTime;
            while (run.Phase=="draw" && Time.unscaledTime-started<6f) yield return null;
            Assert.That(Time.unscaledTime-started,Is.GreaterThanOrEqualTo(.64f));
            var last=controls.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="LastFace");
            Assert.That(last.localScale.x,Is.LessThan(1f));
            while (last && last.localScale.x<1f && Time.unscaledTime-started<8f) yield return null;
            double visible=Time.unscaledTimeAsDouble;
            Assert.That(last.localScale,Is.EqualTo(Vector3.one));
            Assert.That(Faces().Length,Is.EqualTo(5));
            Assert.That(controls.GetComponentsInChildren<Image>().Count(i=>i.name=="Face" &&
                i.rectTransform.rect.width>=148),Is.EqualTo(5));
            var allies=run.Units.Where(u=>u.Ally).Select(u=>u.Id).ToArray();
            Click("설정");
            Assert.That(FindButton("닫기"),Is.Null);
            Assert.That(FindButton("한 번에 공개"),Is.Null);
            Assert.That(FindButton("전투 시작"),Is.Null);
            Assert.That(SummonCircles(),Is.Empty);
            Assert.That(RelicPulses(),Is.Empty);
            Assert.That(_canvas.transform.Find(overlay),Is.Null);
            Capture("FullHand");
            yield return WaitForTurn(run);
            Assert.That(Time.unscaledTimeAsDouble-visible,Is.GreaterThanOrEqualTo(1d));
            Assert.That(_canvas.transform.Find(overlay).gameObject.activeSelf,Is.True);
            Assert.That(run.Units.Where(u=>u.Ally).Select(u=>u.Id),Is.EqualTo(allies));
            Assert.That(SummonCircles(),Is.EquivalentTo(allies.Select(id=>"Summon_"+id)));

            var interrupted=WithOpening(2,43);
            interrupted.Choose(43);
            BindRun(screen,interrupted);
            for (int i=0;i<5;i++) Click("Card"+i);
            started=Time.unscaledTime;
            while (interrupted.Phase=="draw" && Time.unscaledTime-started<6f) yield return null;
            Assert.That(interrupted.Phase,Is.EqualTo("prepare"));
            var next=WithOpening(2,43);
            next.Choose(43);
            BindRun(screen,next);
            yield return new WaitForSecondsRealtime(1.35f);
            Assert.That(next.Phase,Is.EqualTo("draw"));
            Assert.That(Faces(),Is.Empty);
            Assert.That(SummonCircles(),Is.Empty);
            Assert.That(_canvas.transform.Find(overlay),Is.Null);
            Click("한 번에 공개");
            Assert.That(_canvas.transform.Find(overlay).gameObject.activeSelf,Is.True);
        }

        private string[] SummonCircles()
        {
            var layer = _canvas.transform.Find("SafeArea/SummonFx");
            Assert.That(layer, Is.Not.Null);
            return layer.Cast<Transform>().Where(t => t.gameObject.activeInHierarchy &&
                t.name.StartsWith("Summon_")).Select(t => t.name).ToArray();
        }

        private Transform[] RelicPulses()
        {
            return _canvas.GetComponentsInChildren<Transform>()
                .Where(t => t.name.StartsWith("RelicPulse_")).ToArray();
        }

        [UnityTest]
        public IEnumerator FifthCardTriggersSuitPulseAndBattleClearsLiveSummons()
        {
            var run = WithOpening(2, 43);
            ShowRun(run);
            Click("Relic0");
            Assert.That(run.Relics.Single(), Is.EqualTo(43));
            yield return null;
            for (int i = 0; i < 4; i++)
            {
                Click("Card" + i);
                Assert.That(SummonCircles(), Is.Empty);
                Assert.That(RelicPulses(), Is.Empty);
            }

            Click("Card4");
            yield return WaitForTurn(run);
            var revealed = Time.unscaledTime;
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            var expected = run.Units.Where(u => u.Ally).Select(u => "Summon_" + u.Id).ToArray();
            Assert.That(expected, Is.Not.Empty);
            Assert.That(SummonCircles(), Is.EquivalentTo(expected));
            var pulses = RelicPulses();
            Assert.That(pulses.Select(t => t.name), Is.EqualTo(new[] { "RelicPulse_43" }));
            Assert.That(pulses[0].parent.name, Is.EqualTo("Relics/Suit3"));
            Assert.That(pulses[0].parent, Is.EqualTo(InventoryIcon(43).transform));
            var action = (SiegeButton)FindButton(HandResultAction);
            Assert.That(PressTime(action) - revealed, Is.EqualTo(.2f).Within(.01f));
            yield return UntilSpendReady(action);
            Assert.That(RelicPulses(), Is.Not.Empty);
            CaptureEffect("RelicProc", "족보", HandResultAction);
            Assert.That(SummonCircles(), Is.Not.Empty);
            if (TouchLayout)
            {
                TapControl(action, ((RectTransform)action.transform).rect.height / 2f, false);
                Assert.That(run.Phase, Is.EqualTo("prepare"));
                action = (SiegeButton)FindButton("전투 시작");
                Assert.That(PressTime(action) - Time.unscaledTime, Is.EqualTo(.25f).Within(.01f));
                yield return UntilSpendReady(action);
            }
            TapControl(action, ((RectTransform)action.transform).rect.height / 2f, false);
            Assert.That(run.Phase, Is.EqualTo("battle"));
            Assert.That(SummonCircles(), Is.Empty);
            Assert.That(RelicPulses(), Is.Empty, "The suit pulse carried into battle");
            Assert.That(_canvas.transform.Find("SafeArea/Arrival").GetComponentsInChildren<TMP_Text>(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator ExtraRevivalShowsBookAndSoulsOnTheRevivedSkeleton()
        {
            var run = WithOpening(6, 41);
            run.Choose(41);
            for (int wave = 1; wave <= 4; wave++)
            {
                run.Reveal(-1);
                run.Fight();
                run.Tick(120f);
            }
            Assert.That(run.Wave, Is.EqualTo(5));
            Assert.That(run.Offer, Does.Contain(34));
            run.Choose(34);
            Assert.That(run.Relics, Is.EqualTo(new[] { 41, 34 }));
            yield return CaptureBattleRelic(run, 34, "Revival", new[] { 5 }, "Souls", "Book");
        }

        [UnityTest]
        public IEnumerator TwoGolemsReceiveSeparateHealsWithOneInventoryPulse()
        {
            var run = WithOpening(10, 2, new[] { 40, 43, 41 });
            run.Choose(2);
            Assert.That(run.Relics, Is.EqualTo(new[] { 2 }));
            yield return CaptureBattleRelic(run, 2, "HealPulse", new[] { 5, 6 }, "Heal");
        }

        private IEnumerator CaptureBattleRelic(SiegeRun run, int relic, string stage, int[] targets, params string[] effects)
        {
            run.Reveal(-1);
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            ShowRun(run);
            yield return null;
            var hits = new List<(int id, string key, int hp, int maxHp, float time)>();
            int revived = 0;
            run.Cue += cue =>
            {
                if (cue.Kind == "revive" && cue.ActorId == targets[0]) revived = cue.ActorId;
            };
            // Snapshot HP at the signal. Other attacks in the same Update can change it again.
            run.RelicTriggered += cue =>
            {
                if (cue.RelicId != relic) return;
                var unit = run.Units.Single(u => u.Id == cue.UnitId);
                hits.Add((unit.Id, unit.Key, unit.Hp, unit.MaxHp, Time.unscaledTime));
            };
            Assert.That(RelicPulses(), Is.Empty);
            Click("전투 시작");
            Assert.That(Ready("1배속"), Is.True);
            var deadline = Time.realtimeSinceStartup + 15f;
            while (hits.Count == 0 && run.Phase == "battle" && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(hits, Is.Not.Empty, $"Missing relic {relic}");
            var started = hits[0].time;
            while (Time.unscaledTime - started < .2f && run.Phase == "battle") yield return null;
            Assert.That(run.Phase, Is.EqualTo("battle"));
            Assert.That(hits.Select(h => h.id), Is.EquivalentTo(targets));
            Assert.That(hits.All(h => h.time == started), Is.True, "Expected a single burst");
            if (relic == 34)
            {
                Assert.That(revived, Is.EqualTo(targets[0]));
                Assert.That(hits[0].key, Is.EqualTo("c2"));
                Assert.That(hits[0].hp, Is.EqualTo(41));
                Assert.That(hits[0].maxHp, Is.EqualTo(102));
            }
            else Assert.That(hits.All(h => h.key.StartsWith("d") && h.hp == h.maxHp), Is.True);

            var root = _canvas.transform.Find("SafeArea/RelicFx/RelicEffect_" + relic);
            Assert.That(root, Is.Not.Null);
            Assert.That(root.GetComponent<CanvasGroup>().alpha, Is.GreaterThan(0f));
            foreach (var target in targets)
                foreach (var effect in effects)
                    VisibleImage(root, $"Target_{target}/{effect}");
            foreach (var effect in effects)
                Assert.That(root.GetComponentsInChildren<Image>().Count(i => i.name == effect), Is.EqualTo(targets.Length));
            var icon = RelicIcon(relic);
            Assert.That(icon.color.a, Is.GreaterThan(0f));
            Assert.That(icon.transform.Find("RelicPulse_" + relic).GetComponent<CanvasGroup>().alpha, Is.GreaterThan(0f));
            Debug.Log($"[SiegeFX] {stage} +{Time.unscaledTime - started:F3}s");
            CaptureEffect(stage, "설정", "1배속");
        }

        [UnityTest]
        public IEnumerator FiendSummonAdvancesItsOwnSpriteStripAfterTheFifthCard()
        {
            var run = WithOpening(0, 27);
            run.Choose(27);
            run.Reveal(-1);
            run.Fight();
            run.Tick(120f);
            Assert.That(run.Wave, Is.EqualTo(2));
            ShowRun(run);
            yield return null;
            for (int i = 0; i < 4; i++) Click("Card" + i);
            const string path = "SafeArea/Arrival/Conjure";
            Assert.That(_canvas.transform.Find(path), Is.Null);
            Click("Card4");
            yield return WaitForTurn(run);
            var started = Time.unscaledTime;
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            Assert.That(run.Cards, Is.EqualTo("4s Ts Jh 4d 4h".Split(' ')));
            Assert.That(run.Summons, Is.EqualTo(new[] { "s3" }));
            AssertText("상급 악마");
            Assert.That(_canvas.transform.Find(path),Is.Null,"A normal rare summon must stay in formation.");
            var body=_canvas.transform.Find("SafeArea/Field").GetComponentsInChildren<Image>().Single(i=>i.name=="Units/s3");
            while (Time.unscaledTime - started < 3.68f) yield return null;
            var first=body.sprite;
            Assert.That(first.texture,Is.SameAs(Resources.Load<Texture2D>("SiegeArt/Fx/Spawn_s3")));
            while (Time.unscaledTime - started < 3.95f) yield return null;
            Assert.That(IsVisible(body),Is.True);
            Assert.That(body.sprite.texture,Is.SameAs(first.texture));
            Assert.That(body.sprite.rect.x,Is.GreaterThan(first.rect.x));
            Debug.Log($"[SiegeFX] FiendSummon +{Time.unscaledTime - started:F3}s");
            CaptureEffect("FiendSummon", "족보", "전투 시작");
        }

        [UnityTest]
        public IEnumerator RoyalSummonExcludesSurvivorsExpiresAndDoesNotRepeatOnUpgrade()
        {
            var run = WithOpening(902, 28);
            run.Choose(28);
            run.Reveal(-1);
            run.Fight();
            run.Tick(120f);
            Assert.That(run.Wave, Is.EqualTo(2));
            var survivors = new HashSet<int>(run.Units.Where(u => u.Ally).Select(u => u.Id));
            Assert.That(survivors, Is.Not.Empty);
            ShowRun(run);
            yield return null;
            Assert.That(SummonCircles(), Is.Empty);
            Click("한 번에 공개");
            var started = Time.unscaledTime;
            Assert.That(run.Rank, Is.EqualTo(9));
            Assert.That(run.Cards, Is.EqualTo("Tc Jc Qc Kc Ac".Split(' ')));
            var expected = run.Units.Where(u => u.Ally && !survivors.Contains(u.Id))
                .Select(u => "Summon_" + u.Id).ToArray();
            Assert.That(expected.Length, Is.EqualTo(run.Summons.Count));
            Assert.That(SummonCircles(), Is.EquivalentTo(expected));
            Assert.That(RelicPulses(), Is.Empty, "The royal flush was dealt without a suit change.");
            while (Time.unscaledTime - started < 1.60f) yield return null;
            var roster = _canvas.transform.Find("SafeArea/Arrival/SummonRank/HandResult/SummonRoster");
            Assert.That(roster.GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains("불사의 군주")), Is.True);
            AssertText($"족보 소환 {run.SummonSources.Count(id=>id<0)}마리");
            Capture("RoyalResult", "족보", HandResultAction);
            while (Time.unscaledTime - started < 4.02f) yield return null;
            AssertText("로열 플러시");
            Assert.That(IsVisible(_canvas.transform.Find("SafeArea/Arrival/FeaturedMonster").GetComponent<Image>()), Is.True);
            Assert.That(SummonCircles(), Is.EquivalentTo(expected));
            Debug.Log($"[SiegeFX] RoyalSummon +{Time.unscaledTime - started:F3}s");
            CaptureEffect("RoyalSummon", "♥ 야수", "♣ 언데드", "♦ 골렘", "♠ 악마", "전체 회복", "전투 시작");
            while (Time.unscaledTime - started < 5.7f && SummonCircles().Length > 0) yield return null;
            Assert.That(SummonCircles(), Is.Empty, "Summon circles outlived 5.7 s");
            yield return UntilSpendReady((SiegeButton)FindButton("♥ 야수"));
            Click("♥ 야수");
            Assert.That(run.Levels[0], Is.EqualTo(1));
            Assert.That(SummonCircles(), Is.Empty, "Upgrade replayed the summon");
            yield return null;
            Assert.That(SummonCircles(), Is.Empty, "Delayed summon after upgrade");
            Assert.That(RelicPulses(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator BonusCardsAndTooltipsShowTheActualSummonRates()
        {
            var screen = CreateScreen("Siege bonus descriptions");
            var run = SiegeRun.Create(0, Resources.Load<TextAsset>("SiegeBalance").text, null, 1404);
            BindRun(screen, run);
            yield return null;
            Assert.That(run.Offer, Is.EqualTo(new[] { 17, 0, 1 }));
            for (int i = 0; i < run.Offer.Count; i++)
            {
                int rate = run.SummonStatPercent(run.Offer[i]);
                Assert.That(ButtonText(FindButton("Relic" + i)), Does.Contain(rate + "%"));
            }
            Capture("BonusOffer", "Relic0", "Relic1", "Relic2");
            Click("Relic2");
            yield return null;
            var icon = InventoryIcon(1);
            var tap = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, icon.transform.position)
            };
            Assert.That(ExecuteEvents.Execute(icon.gameObject, tap, ExecuteEvents.pointerClickHandler), Is.True);
            var label = _canvas.transform.Find("SafeArea/Hint").GetComponentInChildren<TMP_Text>();
            Assert.That(label.text, Does.Contain("도플갱어의 거울").And.Contain(run.SummonStatPercent(1) + "%"));
            CaptureEffect("BonusHint", "한 번에 공개", "족보");
            yield return UntilReady("한 번에 공개");
            Click("한 번에 공개");
            var copy = run.Units.Single(u => u.SummonRelicId == 1);
            var original = run.Units.First(u => u.Key == copy.Key && u.SummonRelicId < 0);
            var tip = typeof(SiegeScreen).GetMethod("UnitTip", BindingFlags.Instance | BindingFlags.NonPublic);
            string Info(SiegeUnit u) => (string)tip.Invoke(screen, new object[] { u });
            Assert.That(Info(copy), Does.Contain("(복제)").And.Contain(copy.Hp + " / " + copy.MaxHp));
            Assert.That(Info(original), Does.Not.Contain("(복제)"));
            Assert.That(copy.MaxHp, Is.LessThan(original.MaxHp));
            var star = typeof(SiegeScreen).GetField("_featured", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(screen);
            Assert.That(star, Is.Null);
            Assert.That(Info(copy),Does.Contain("언커먼"));
            Assert.That(Info(original),Does.Contain("언커먼"));
        }

        [UnityTest]
        public IEnumerator AllRelicDescriptionsFitTheLiveOfferCard()
        {
            CreateScreen("Siege Relic Typography Test");
            Click("게임 시작");
            Click("쉬움");
            yield return null;
            Canvas.ForceUpdateCanvases();

            var copy = typeof(SiegeScreen).GetMethod("RelicCopy", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(copy, Is.Not.Null);
            var descriptions = Enumerable.Range(0, 60)
                .Select(id => (string)copy.Invoke(_host.GetComponent<SiegeScreen>(), new object[] { id })).ToArray();
            Assert.That(descriptions[2],Does.Contain("20%").And.Not.Contain("완전 회복"));
            Assert.That(descriptions[16],Does.Contain("획득"));
            Assert.That(descriptions[27],Does.Contain("2단계").And.Contain("40 할인"));
            Assert.That(descriptions[30],Does.Contain("70%").And.Contain("포카드는 85%"));
            File.WriteAllLines("Logs/SiegeRelics-Copy.txt",descriptions.Select(t=>t.Replace("\n","\\n")));
            var button = FindButton("Relic0");
            Assert.That(button, Is.Not.Null);
            var card = (RectTransform)button.transform;
            var body = button.GetComponentsInChildren<TMP_Text>().SingleOrDefault(t => descriptions.Contains(t.text));
            Assert.That(body, Is.Not.Null, "Relic0 must display its RelicCopy text.");
            var original = body.text;
            var errors = new List<string>();
            Assert.That(card.rect.size, Is.EqualTo(new Vector2(406, 502)));
            Assert.That(body.fontSize, Is.EqualTo(26f));
            var labels=typeof(SiegeScreen).Assembly.GetType("PokerDungeon.Presentation.Siege.SiegeLabels");
            const BindingFlags flags=BindingFlags.Static | BindingFlags.NonPublic;
            var relicGrade=labels.GetMethod("RelicGrade",flags);
            var monsterGrade=labels.GetMethod("UnitGrade",flags);
            var gradeNames=(string[])labels.GetField("Grades",flags).GetValue(null);
            Assert.That(gradeNames,Is.EqualTo(new[]{"커먼","언커먼","레어","에픽","유니크","레전더리","신화"}));
            var palette=(string[])labels.GetField("GradeColors",flags).GetValue(null);
            Assert.That(palette.Distinct().Count(),Is.EqualTo(7));
            var grades=Enumerable.Range(0,60).Select(id=>(int)relicGrade.Invoke(null,new object[]{id})).ToArray();
            Assert.That(grades.Distinct(),Is.EquivalentTo(Enumerable.Range(0,7)));
            Assert.That(grades[9],Is.EqualTo(6));
            Assert.That(grades.Count(g=>g==6),Is.EqualTo(1));
            Assert.That(grades[1],Is.EqualTo(5));
            Assert.That(grades[39],Is.EqualTo(5));
            var tribes = new[] { "야수", "언데드", "골렘", "악마" };
            for (int clan = 0; clan < tribes.Length; clan++)
            {
                int id = 44 + clan;
                Assert.That(grades[id], Is.EqualTo(4), $"Relic {id}");
                Assert.That(grades[id], Is.EqualTo(grades[40 + clan]));
                Assert.That(descriptions[id], Does.Contain(tribes[clan]).And.Contain("75%")
                    .And.Contain("+3%p").And.Contain("90%"));
            }
            foreach (char suit in "hcds")
                Assert.That(Enumerable.Range(0,10).Select(r=>(int)monsterGrade.Invoke(null,new object[]{suit.ToString()+r})),
                    Is.EqualTo(new[]{0,1,1,2,2,3,3,4,5,6}));
            var run=(SiegeRun)typeof(SiegeScreen).GetField("_run",BindingFlags.NonPublic|BindingFlags.Instance)
                .GetValue(_host.GetComponent<SiegeScreen>());
            for(int i=0;i<3;i++)
            {
                var grade=FindButton("Relic"+i).GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="RelicGrade");
                Assert.That(grade.text,Is.EqualTo(gradeNames[grades[run.Offer[i]]]));
                Assert.That("#"+ColorUtility.ToHtmlStringRGB(grade.color),Is.EqualTo(palette[grades[run.Offer[i]]]));
            }

            try
            {
                for (int id = 0; id < descriptions.Length; id++)
                {
                    body.text = descriptions[id];
                    string context = $"Relic {id}";
                    var lines = MeasureInk(body, card, context, errors);
                    if (lines.Length == 0) continue;
                    var info = body.textInfo;
                    float size = info.characterInfo.Take(info.characterCount)
                        .Where(c => c.isVisible && !char.IsWhiteSpace(c.character)).Min(c => c.pointSize);
                    float left = lines.Min(line => line.xMin) - card.rect.xMin;
                    float right = card.rect.xMax - lines.Max(line => line.xMax);
                    string stats = $"{context}: lines={info.lineCount}, font={body.fontSize:F2}, " +
                        $"minPoint={size:F2}, left={left:F2}, right={right:F2}";
                    Debug.Log($"[SiegeInk] {stats}");
                    if (info.lineCount > 3 || body.fontSize < 26 || size < 26 ||
                        left < 24 - InkTolerance || right < 24 - InkTolerance)
                        errors.Add(stats);
                    for (int i = 1; i < lines.Length; i++)
                    {
                        float gap = lines[i - 1].yMin - lines[i].yMax;
                        if (gap < -InkTolerance)
                            errors.Add($"{context}: lines {i} and {i + 1} overlap by {-gap:F2}");
                    }
                }
            }
            finally
            {
                body.text = original;
                body.ForceMeshUpdate();
            }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        private const float InkTolerance = .001f;

        // TMP quads include transparent distance-field padding. Use their laid-out centers
        // and scaled glyph metrics, in the outer control's local units, without shader effects.
        private static Rect[] MeasureInk(TMP_Text label, RectTransform outer, string context, List<string> errors)
        {
            label.ForceMeshUpdate();
            var info = label.textInfo;
            var chars = info.characterInfo.Take(info.characterCount)
                .Where(c => c.isVisible && !char.IsWhiteSpace(c.character)).ToArray();
            var expected = Regex.Replace(label.text, @"<[^>]+>|\s", "");
            var actual = new string(chars.Select(c => c.character).ToArray());
            if (chars.Length == 0 || label.isTextTruncated || actual != expected)
                errors.Add($"{context}: expected [{expected}], rendered [{actual}]");

            var toOuter = outer.worldToLocalMatrix * label.rectTransform.localToWorldMatrix;
            var lines = new List<Rect>();
            foreach (var line in chars.GroupBy(c => c.lineNumber).OrderBy(g => g.Key))
            {
                var min = Vector2.positiveInfinity;
                var max = Vector2.negativeInfinity;
                foreach (var c in line)
                {
                    var metrics = (c.alternativeGlyph ?? c.textElement.glyph).metrics;
                    var center = (c.bottomLeft + c.topRight) * .5f;
                    var half = new Vector3(metrics.width, metrics.height, 0) * (.5f * Mathf.Abs(c.scale));
                    var a = (Vector2)toOuter.MultiplyPoint3x4(center - half);
                    var b = (Vector2)toOuter.MultiplyPoint3x4(center + half);
                    min = Vector2.Min(min, Vector2.Min(a, b));
                    max = Vector2.Max(max, Vector2.Max(a, b));
                }
                lines.Add(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
            }
            return lines.ToArray();
        }

        private void CheckButtonInk(string stage, Button[] buttons)
        {
            var errors = new List<string>();
            // The guide button is also present during preparation and battle, outside their capture target lists.
            var guide = FindButton("족보");
            var targets = buttons.AsEnumerable();
            if (Ready("족보") && !buttons.Contains(guide)) targets = targets.Append(guide);
            foreach (var button in targets)
            {
                // Card backs, relic offers and the settings cog are not text action buttons.
                if (button.name.StartsWith("Card") || button.name.StartsWith("Relic") ||
                    (button.name == "설정" && stage != "Title"))
                    continue;
                var outer = (RectTransform)button.transform;
                var labels = button.GetComponentsInChildren<TMP_Text>()
                    .Where(t => t.isActiveAndEnabled && t.color.a > 0 && !string.IsNullOrWhiteSpace(t.text)).ToArray();
                var context = $"{stage}/{button.name}";
                if (labels.Length == 0) errors.Add($"{context}: missing label");
                foreach (var label in labels)
                {
                    string id = $"{context} [{label.text}]";
                    foreach (var line in MeasureInk(label, outer, id, errors))
                    {
                        float left = line.xMin - outer.rect.xMin, right = outer.rect.xMax - line.xMax;
                        float top = outer.rect.yMax - line.yMax, bottom = line.yMin - outer.rect.yMin;
                        if (Mathf.Min(left, right, top, bottom) < 8 - InkTolerance)
                            errors.Add($"{id}: left={left:F2}, right={right:F2}, top={top:F2}, bottom={bottom:F2}");
                    }
                }
            }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        [UnityTest]
        public IEnumerator OfferStripsAndReusableNumbersPreserveTheOriginalArt()
        {
            const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
            var screen=CreateScreen("Siege asset reuse");
            var run=WithOpening(0,27);
            run.Choose(27);
            run.Reveal(-1);
            BindRun(screen,run);
            yield return null;
            screen.enabled=false;
            var type=typeof(SiegeScreen);
            Sprite[] Frames(string key)=>(Sprite[])type.GetMethod("Strip",flags).Invoke(screen,new object[]{key});
            foreach(var key in new[]{"MerchantWave","MerchantIdle","MerchantTalk","RewardChest","RewardOpened","SlotSelectedGlow"})
            {
                var frames=Frames(key);
                var texture=Resources.Load<Texture2D>("SiegeArt/Fx/"+key);
                int side=key=="SlotSelectedGlow" ? 24 : 32;
                Assert.That(frames,Is.SameAs(Frames(key)));
                Assert.That(frames.Length,Is.EqualTo(key=="SlotSelectedGlow" ? 8 : key is "RewardChest" or "MerchantWave" or "MerchantTalk" ? 6 : 4));
                Assert.That(texture.filterMode,Is.EqualTo(FilterMode.Point));
                Assert.That(texture.mipmapCount,Is.EqualTo(1));
                for(int i=0;i<frames.Length;i++)
                {
                    Assert.That(frames[i].texture,Is.SameAs(texture));
                    Assert.That(frames[i].rect,Is.EqualTo(new Rect(side*i,0,side,side)));
                }
            }
            var effects=_canvas.transform.Find("SafeArea/Effects");
            var unit=run.Units.First(u=>u.Ally);
            var method=type.GetMethod("DamageNumber",flags);
            void Emit(int amount,bool critical=false) =>
                method.Invoke(screen,new object[]{unit,620f,510f,amount,critical});
            void Clear() => type.GetMethod("ClearEffects",flags).Invoke(screen,null);
            Emit(-31);
            var first=effects.Find("Damage");
            Assert.That(first.GetComponent<TMP_Text>().text,Is.EqualTo("-31"));
            Clear();
            Assert.That(effects.Find("Damage"),Is.Null);
            Emit(8888);
            Assert.That(first.GetComponent<TMP_Text>().text,Is.EqualTo("+8888"));
            Assert.That(first.GetComponent<TMP_Text>().preferredWidth,Is.LessThanOrEqualTo(106));
            Clear();
            Emit(17);
            Assert.That(((RectTransform)first).sizeDelta.x,Is.EqualTo(86));
            Assert.That(effects.Find("Damage"),Is.SameAs(first));
            Assert.That(first.GetComponent<TMP_Text>().text,Is.EqualTo("+17"));
            Assert.That(first.GetComponent<CanvasGroup>().alpha,Is.EqualTo(1));
            Clear();
            Emit(-45,true);
            var critical=effects.Find("CriticalDamage");
            Assert.That(critical.GetComponent<TMP_Text>().text,Is.EqualTo("-45!"));
            Assert.That(critical,Is.Not.SameAs(first));
            yield return new WaitForSecondsRealtime(.63f);
            type.GetMethod("AdvanceNumbers",flags).Invoke(screen,null);
            Assert.That(effects.Find("CriticalDamage"),Is.Null);
            Emit(-24,true);
            Assert.That(effects.Find("CriticalDamage"),Is.SameAs(critical));
            Assert.That(critical.GetComponent<TMP_Text>().text,Is.EqualTo("-24!"));
            Clear();
            for(int i=0;i<72;i++) Emit(-i-1,true);
            Assert.That(effects.GetComponentsInChildren<TMP_Text>().Length,Is.InRange(1,14));
            Clear();
            Assert.That(effects.GetComponentsInChildren<TMP_Text>(),Is.Empty);
        }

        private void AssertSafeOfferHint(SiegeRun run, SiegeButton card)
        {
            int before=run.Mana;
            var owned=run.Relics.ToArray();
            var raycaster=_canvas.GetComponent<GraphicRaycaster>();
            void Tap(Transform t)
            {
                Canvas.ForceUpdateCanvases();
                var point=RectTransformUtility.WorldToScreenPoint(raycaster.eventCamera,t.position);
                var ev=new PointerEventData(EventSystem.current)
                {
                    position=point, pressPosition=point, button=PointerEventData.InputButton.Left, eligibleForClick=true
                };
                var results=new List<RaycastResult>();
                raycaster.Raycast(ev,results);
                Assert.That(results,Is.Not.Empty,t.name);
                var hit=results[0].gameObject;
                Assert.That(hit,Is.EqualTo(t.gameObject));
                ev.pointerCurrentRaycast=ev.pointerPressRaycast=results[0];
                ExecuteEvents.ExecuteHierarchy(hit,ev,ExecuteEvents.pointerDownHandler);
                ExecuteEvents.ExecuteHierarchy(hit,ev,ExecuteEvents.pointerUpHandler);
                ExecuteEvents.ExecuteHierarchy(hit,ev,ExecuteEvents.pointerClickHandler);
                Assert.That(run.Phase,Is.EqualTo("offer"));
                Assert.That(run.Mana,Is.EqualTo(before));
                Assert.That(run.Relics,Is.EqualTo(owned));
            }
            var hint=_canvas.transform.Find("SafeArea/Hint");
            Tap(card.transform.Find("SynergyTag0"));
            Assert.That(hint.gameObject.activeInHierarchy,Is.True);
            var panel=(RectTransform)hint.GetChild(0);
            var price=card.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="ManaCost");
            Assert.That(RectTransformUtility.RectangleContainsScreenPoint(panel,
                RectTransformUtility.WorldToScreenPoint(raycaster.eventCamera,price.transform.position),raycaster.eventCamera),Is.False);
            CaptureEffect("ShopTag","Relic0","Relic1","Relic2","지나가기");
            Tap(panel);
            Assert.That(hint.gameObject.activeSelf,Is.False);
        }

        [UnityTest]
        public IEnumerator InterestExpiresAndPreviewKeepsFocusUntilThePointerLeaves()
        {
            const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
            var run=WithOpening(0,27);
            run.Choose(27);
            var relics=(List<int>)typeof(SiegeRun).GetField("_relics",flags).GetValue(run);
            relics.Add(3); // The shop's second greed tag.
            var screen=CreateScreen("Siege interest and upgrade focus");
            BindRun(screen,run);
            yield return null;
            var original=_canvas.transform.Find("SafeArea/Field/Health");
            var hud=_canvas.transform.Find("SafeArea/Controls/StatusCrests");
            var enemy=_canvas.GetComponentsInChildren<Image>().First(i=>i.name.StartsWith("Units/"));
            Click("Card0");
            yield return null;
            Assert.That(_canvas.transform.Find("SafeArea/Field/Health"),Is.SameAs(original));
            Click("한 번에 공개");
            yield return null;
            Assert.That(_canvas.transform.Find("SafeArea/Field/Health"),Is.SameAs(original));
            Assert.That(_canvas.transform.Find("SafeArea/Controls/StatusCrests"),Is.SameAs(hud));
            Assert.That(enemy && enemy.gameObject.activeInHierarchy,Is.True);
            Assert.That(run.InterestEarned,Is.EqualTo(8));
            var income=_canvas.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="InterestIncome");
            Assert.That(income.text,Is.EqualTo("이자 +8"));
            Assert.That(income.isActiveAndEnabled,Is.True);
            int paid=run.Mana;
            yield return new WaitForSecondsRealtime(2.55f);
            Assert.That(income.isActiveAndEnabled,Is.False);
            Assert.That(run.Mana,Is.EqualTo(paid));
            var button=(SiegeButton)FindButton("♥ 야수");
            var inspect=button.GetComponentsInChildren<SiegePointer>().Single(p=>p.transform!=button.transform);
            var ev=new PointerEventData(EventSystem.current) { button=PointerEventData.InputButton.Left };
            var focus=typeof(SiegeScreen).GetField("_focus",flags);
            for(int i=0;i<2;i++)
            {
                ExecuteEvents.Execute(inspect.gameObject,ev,ExecuteEvents.pointerDownHandler);
                Assert.That(focus.GetValue(screen),Is.EqualTo(0));
                ev.pointerCurrentRaycast=new RaycastResult { gameObject=button.gameObject };
                ExecuteEvents.Execute(inspect.gameObject,ev,ExecuteEvents.pointerExitHandler);
                Assert.That(focus.GetValue(screen),Is.EqualTo(0));
            }
            ev.pointerCurrentRaycast=default;
            ExecuteEvents.Execute(button.gameObject,ev,ExecuteEvents.pointerExitHandler);
            Assert.That(focus.GetValue(screen),Is.EqualTo(-1));
            Assert.That(run.Mana,Is.EqualTo(paid));
            AssertManaLabel(button,"ManaCost",10);
            Click("♥ 야수");
            yield return null;
            AssertManaLabel(FindButton("♥ 야수"),"ManaCost",30);
            AssertMana(paid-10);
            Click("♥ 야수");
            yield return null;
            AssertManaLabel(FindButton("♥ 야수"),"ManaCost",90);
            AssertMana(paid-40);
        }

        private static SiegeRun DenseFormation(int seed, int targetWave, int legacyEasy = 0)
        {
            var json = Resources.Load<TextAsset>("SiegeBalance").text;
            // Keep the original 36, 38 and 58-unit layouts reproducible across balance changes.
            var run = legacyEasy != 0
                ? SiegeFormationBenchmark.Legacy(seed, SiegeFormationBenchmark.Easy(json, legacyEasy))
                : SiegeRun.CreateForProfile(seed, json, null, null, difficulty:0);
            run.Choose(run.Offer[0]);
            for (int wave = 1; wave <= targetWave; wave++)
            {
                if (run.IsMarket)
                {
                    var affordable = run.Offer.Where(id=>run.RelicPrice(id)<=run.Mana).ToArray();
                    run.Choose(affordable.Length==0 ? -1 : affordable[0]);
                }
                if (wave == targetWave) break;
                run.Reveal(-1);
                var allies=run.Units.Where(u=>u.Ally).ToArray();
                if(allies.Sum(u=>u.MaxHp-u.Hp)>40) run.Heal();
                int clan=allies.GroupBy(u=>u.Clan).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key).First().Key;
                if(run.Mana>=run.UpgradeCost(clan)+(wave%5==4?70:0)) run.Upgrade(clan);
                run.Fight();
                run.Tick(120f);
                if(run.EliteReward) run.Choose(run.Offer[0]);
                Assert.That(run.Wave,Is.EqualTo(wave+1));
            }
            return run;
        }

        [UnityTest] public IEnumerator EliteLaneTracksCenterDropAndReset() => CheckEliteFloor(10, false);
        [UnityTest] public IEnumerator EliteLaneShowsBothFlanks() => CheckEliteFloor(20, false);
        [UnityTest] public IEnumerator EliteLaneShowsCrossOnce() => CheckEliteFloor(40, false);
        [UnityTest] public IEnumerator EliteLaneShowsReservedFreeze() => CheckEliteFloor(10, true);

        private IEnumerator CheckEliteFloor(int wave, bool freeze)
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var run=DenseFormation(601373246,wave);
            run.Reveal(-1);
            if(freeze)
            {
                var bottles=(SiegePotion[])typeof(SiegeRun).GetField("_potions",flags).GetValue(run);
                bottles[0]=SiegePotion.Frost;
                Assert.That(run.TogglePotionReservation(0),Is.True);
            }
            var screen=CreateScreen("Elite telegraph");
            typeof(SiegeScreen).GetField("_coach",flags).SetValue(screen,false);
            BindRun(screen,run);
            yield return null;
            var safe=(RectTransform)_canvas.transform.Find("SafeArea");
            var floor=safe.Find("EliteWarning");
            Assert.That(floor.gameObject.activeInHierarchy,Is.True);
            Assert.That(floor.Find("EliteLane0").gameObject.activeInHierarchy,Is.True);
            Assert.That(floor.Find("EliteLane1").gameObject.activeInHierarchy,Is.EqualTo(wave!=10));
            var expectedLanes=Enumerable.Range(0,wave==10 ? 1 : 2).Select(i=>
            {
                var lane=(RectTransform)floor.Find("EliteLane"+i);
                return (lane.anchoredPosition,lane.sizeDelta);
            }).ToArray();
            Assert.That(floor.GetComponentsInChildren<Graphic>().Any(g=>g.raycastTarget),Is.False);
            var notice=safe.Find("EliteNotice");
            Assert.That(notice.GetSiblingIndex(),Is.GreaterThan(safe.Find("Field").GetSiblingIndex()));
            Assert.That(floor.GetSiblingIndex(),Is.LessThan(safe.Find("Field").GetSiblingIndex()));
            Assert.That(notice.GetComponentsInChildren<Graphic>().Any(g=>g.raycastTarget),Is.False);
            var label=notice.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="EliteRisk");
            int AtRisk() => run.Units.Count(u=>u.Ally && u.Hp>0 && run.InEliteStrike(u.X,u.Y));
            int initial=AtRisk();
            int Markers() => _canvas.GetComponentsInChildren<Image>()
                .Count(img=>img.material.shader.name=="PokerDungeon/UI/SiegeDangerRim");
            Assert.That(Markers(),Is.EqualTo(initial));
            Assert.That(label.text,Does.Contain($"위험 {initial}마리"));
            if(!freeze) Capture("EliteWarning"+wave,"전투 시작");

            if(wave==10 && !freeze)
            {
                // Drag from the painted lane using the same raycast and projection as the player.
                var unit=run.Units.First(u=>u.Ally && run.InEliteStrike(u.X,u.Y));
                Vector2 Foot(float x,float y,float lift=0)
                {
                    var p=(Vector2)typeof(SiegeScreen).GetMethod("PreparationPoint",flags).Invoke(screen,new object[]{x,y});
                    return RectTransformUtility.WorldToScreenPoint(null,safe.TransformPoint(new Vector3(p.x-800,450-p.y+lift)));
                }
                var e=new PointerEventData(EventSystem.current){pointerId=TouchLayout?4:-1,button=PointerEventData.InputButton.Left};
                e.position=e.pressPosition=Foot(unit.X,unit.Y,20);
                var hits=new List<RaycastResult>();
                _canvas.GetComponent<GraphicRaycaster>().Raycast(e,hits);
                var target=hits.First().gameObject;
                Assert.That(target.name,Is.EqualTo("UnitInfo"));
                ExecuteEvents.Execute(target,e,ExecuteEvents.beginDragHandler);
                e.position=Foot(48,14);
                ExecuteEvents.Execute(target,e,ExecuteEvents.dragHandler);
                Assert.That(Markers(),Is.EqualTo(initial-1));
                Assert.That(label.text,Does.Contain($"위험 {initial-1}마리"));
                ExecuteEvents.Execute(target,e,ExecuteEvents.endDragHandler);
                yield return null;
                Assert.That(AtRisk(),Is.EqualTo(initial-1));
                Assert.That(label.text,Does.Contain($"위험 {initial-1}마리"));
                Capture("EliteMoved","전투 시작","자동 배치");
                Click("자동 배치");
                yield return null;
                Assert.That(AtRisk(),Is.EqualTo(initial));
                Assert.That(Markers(),Is.EqualTo(initial));
                Assert.That(label.text,Does.Contain($"위험 {initial}마리"));
            }

            Click("전투 시작");
            yield return new WaitForSecondsRealtime(.14f);
            Assert.That(run.EliteStrikeState,Is.EqualTo(freeze ? -1 : 1));
            Assert.That(floor.gameObject.activeInHierarchy,Is.False);
            Assert.That(notice.gameObject.activeInHierarchy,Is.False);
            Assert.That(Markers(),Is.Zero);
            var impact=safe.Find("EliteImpact");
            Assert.That(impact.GetSiblingIndex(),Is.GreaterThan(safe.Find("Field").GetSiblingIndex()));
            Assert.That(impact.gameObject.activeInHierarchy,Is.True);
            var strike=safe.Find("EliteStrike");
            Assert.That(strike.gameObject.activeInHierarchy,Is.True);
            Assert.That(strike.Find("EliteSlash1").gameObject.activeInHierarchy,Is.EqualTo(wave!=10));
            for (int i=0;i<expectedLanes.Length;i++)
            {
                var slash=(RectTransform)strike.Find("EliteSlash"+i);
                Assert.That((slash.anchoredPosition,slash.sizeDelta),Is.EqualTo(expectedLanes[i]));
            }
            Assert.That(VisibleText(),Does.Contain(freeze ? "빙결로 무효" : "성왕의 선제 검기"));
            Capture(freeze ? "EliteFrozen" : "EliteStrike"+wave,"일시정지");
            var timeout=Time.realtimeSinceStartup+3;
            while(strike.gameObject.activeInHierarchy && Time.realtimeSinceStartup<timeout) yield return null;
            Assert.That(strike.gameObject.activeInHierarchy,Is.False);
            Assert.That(impact.gameObject.activeInHierarchy,Is.False);
        }

        [UnityTest]
        public IEnumerator LensPromotionStillCountsAsAHandSummon()
        {
            // The opening hand is always two pair. Round two has one summon and four suits.
            var run = WithOpening(5, 30);
            run.Choose(30);
            run.Reveal(-1);
            run.Fight();
            run.Tick(120f);
            Assert.That(run.Wave, Is.EqualTo(2));
            ShowRun(run);
            yield return null;
            Click("한 번에 공개");
            yield return new WaitForSecondsRealtime(1.62f);
            Assert.That(run.Summons.Count, Is.EqualTo(1));
            Assert.That(run.SummonSources[0], Is.EqualTo(30));
            var stage = _canvas.transform.Find("SafeArea/Arrival/SummonRank");
            var roster = stage.Find("HandResult/SummonRoster");
            var promotion = roster.Find("LensPromotion").GetComponent<TMP_Text>();
            Assert.That(promotion.text, Does.Contain("무지개 렌즈 승급").And.Contain("→"));
            Assert.That(roster.Find("Preview_" + run.Summons[0]), Is.Not.Null);
            Assert.That(stage.Find("RelicSummons"), Is.Null, "A promotion must not count as an extra unit.");
            Assert.That(VisibleText(), Does.Not.Contain("기본 소환 없음"));
            Capture("LensPromotion", HandResultAction);
            yield return new WaitForSecondsRealtime(2.7f);
            Assert.That(VisibleText(), Does.Contain("무지개 렌즈 승급").And.Contain("→"));
            Capture("LensSummary", "전투 시작");
        }

        [UnityTest]
        public IEnumerator Wave28AutoFormationDuringSummonKeepsTheBattlePlayable()
        {
            var run = DenseFormation(865728804,27);
            run.Reveal(-1);
            var survivor = run.Units.Where(u => u.Ally).OrderBy(u => u.X).First();
            Assert.That(run.PlaceUnit(survivor.Id, 48, 80), Is.True);
            run.Fight();
            run.Tick(120);
            Assert.That(run.Wave, Is.EqualTo(28));
            Assert.That(run.HasPlacements, Is.True);
            ShowRun(run);
            yield return null;
            Click("한 번에 공개");
            Assert.That(SummonCircles(), Is.Not.Empty);
            Click("자동 배치");
            Assert.That(run.HasPlacements, Is.False);
            // Destroy() takes effect at the frame boundary. A stale arrival fails on the next Update.
            yield return null;
            yield return null;
            Assert.That(SummonCircles(), Is.Empty);
            Click("전투 시작");
            yield return null;
            Assert.That(run.Phase, Is.EqualTo("battle"));
            Assert.That(FindButton("다시 시도"), Is.Null);
            AssertBattleControls();
            Capture("Wave28Repositioned", "일시정지");
        }

        // Use a real checkpoint when collecting a late-wave profile, otherwise use the
        // same reproducible 58-ally population as FormationCanSelectAllFiftyEightAllies.
        [UnityTest]
        public IEnumerator LateBattleProjectionAndTracks()
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var type=typeof(SiegeScreen);
            var args=System.Environment.GetCommandLineArgs();
            int option=System.Array.IndexOf(args,"-siegeLateProfile");
            SiegeRun run;
            if(option>=0)
            {
                string json=Resources.Load<TextAsset>("SiegeBalance").text;
                Assert.IsTrue(SiegeRun.TryRestoreProgress(json,File.ReadAllBytes(args[option+1]),out run));
                Assert.AreEqual("prepare",run.Phase);
            }
            else
            {
                run=DenseFormation(1723935696,45,legacyEasy:83);
                run.Reveal(-1);
                Assert.AreEqual(58,run.Units.Count(u=>u.Ally));
            }
            var screen=CreateScreen("Late battle");
            screen.enabled=false;
            type.GetField("_coach",flags).SetValue(screen,false);
            BindRun(screen,run);
            System.Action Call(string method) => (System.Action)System.Delegate.CreateDelegate(
                typeof(System.Action),screen,type.GetMethod(method,flags));
            var project=Call("ProjectFormation");
            var animate=Call("Animate");
            var stats=Call("Stats");
            var effects=Call("AdvanceEffects");
            var begin=Call("BeginBattle");
            var clock=type.GetField("_clock",flags);
            // Some Unity Mono versions expose a byte counter but always return zero.
            // Calibrate with a known allocation and count profiler events instead.
            using var gc=new Unity.Profiling.ProfilerRecorder(Unity.Profiling.ProfilerCategory.Memory,
                "GC.Alloc",4096,Unity.Profiling.ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
            gc.Start();
            var probe=new byte[16384];
            gc.Stop();
            bool measured=gc.Count>0;
            System.GC.KeepAlive(probe);
            yield return null;
            int wave=run.Wave;
            var beforeFight=((IList)type.GetField("_actors",flags).GetValue(screen)).Cast<object>().ToArray();
            if(option>=0) Capture("Late"+wave+"Ready","전투 시작");
            var timer=new System.Diagnostics.Stopwatch();
            timer.Start();
            begin();
            timer.Stop();
            double start=timer.Elapsed.TotalMilliseconds;
            yield return null;
            Assert.AreEqual("battle",run.Phase);
            var actors=(IList)type.GetField("_actors",flags).GetValue(screen);
            if(run.Units.All(u=>u.Hp>0) && beforeFight.Length==actors.Count)
            {
                CollectionAssert.AreEquivalent(beforeFight,actors.Cast<object>().ToArray(),"Army unnecessarily rebuilt");
                Assert.AreEqual(0,_canvas.GetComponentsInChildren<SiegeFormationInput>().Count(
                    input=>input.enabled && input.name=="UnitInfo"));
            }
            var aType=actors[0].GetType();
            var roots=actors.Cast<object>().Select(a=>(RectTransform)aType.GetField("Root").GetValue(a)).ToArray();
            var tracks=actors.Cast<object>().Select(a=>(RectTransform)aType.GetField("Track").GetValue(a)).ToArray();
            const int n=240;
            var ticks=new double[n];
            var ui=new double[n];
            var spacing=new double[n];
            var alloc=new long[n];
            long projectionAllocations=0;
            int samples=0;
            uint hash=2166136261u;
            void Sample(RectTransform rect)
            {
                Vector2 p=rect.anchoredPosition;
                hash=unchecked((hash^(uint)p.x.GetHashCode())*16777619u);
                hash=unchecked((hash^(uint)p.y.GetHashCode())*16777619u);
            }
            for(int i=0;i<n && run.Phase=="battle";i++)
            {
                clock.SetValue(screen,(i+1)/60f);
                screen.enabled=true;
                try
                {
                    timer.Restart();
                    run.Tick(1f/60);
                    timer.Stop();
                    ticks[i]=timer.Elapsed.TotalMilliseconds;
                    if(run.Phase!="battle") break;
                    gc.Reset();
                    gc.Start();
                    timer.Restart();
                    animate();
                    stats();
                    effects();
                    timer.Stop();
                    gc.Stop();
                    alloc[i]=gc.Count;
                    ui[i]=timer.Elapsed.TotalMilliseconds;
                    for(int j=0;j<roots.Length;j++) { Sample(roots[j]); Sample(tracks[j]); }
                    gc.Reset();
                    gc.Start();
                    timer.Restart();
                    project();
                    timer.Stop();
                    gc.Stop();
                    if(i>25) projectionAllocations+=gc.Count;
                    spacing[i]=timer.Elapsed.TotalMilliseconds;
                    samples++;
                }
                finally { screen.enabled=false; }
                if(option>=0 && i==122) CaptureEffect("Late"+wave+"Fight","설정","1배속");
                yield return null;
            }
            Assert.Greater(samples,60);
            string Cost(double[] series)
            {
                var m=series.Skip(26).Take(samples-26).OrderBy(v=>v).ToArray();
                return $"{m[m.Length/2]:F4}/{m[(95*m.Length-1)/100]:F4}/{m[(99*m.Length-1)/100]:F4}";
            }
            Debug.Log($"[LateProfile] R{wave} actors={roots.Length} frames={samples} xy={hash:X8} start={start:F3}ms " +
                $"p50/95/99 simulation={Cost(ticks)} display={Cost(ui)} projection={Cost(spacing)} " +
                $"allocationEvents={measured} displayAvg={(measured?alloc.Skip(26).Take(samples-26).Average():-1):F1} projectionTotal={(measured?projectionAllocations:-1)}");
            if(measured) Assert.Zero(projectionAllocations,"Projection allocated after warm-up");
        }

        // Keep both wave-24 stress populations using seeded Easy runs with the full merchant pool.
        // Timings cover the main-thread methods, excluding GPU and editor idle time.
        [UnityTest]
        public IEnumerator DenseFormationLayoutAndFrameCost()
        {
            var original = DenseFormation(222053428,24,legacyEasy:85);
            original.Reveal(-1);
            Assert.That(original.Units.Count(u => u.Ally), Is.EqualTo(36));
            var run = DenseFormation(290286125,24,legacyEasy:85);
            var screen=CreateScreen("Dense formation");
            screen.enabled=false;
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var type=typeof(SiegeScreen);
            type.GetField("_coach",flags).SetValue(screen,false);
            BindRun(screen,run);
            System.Action Call(string name) => (System.Action)System.Delegate.CreateDelegate(
                typeof(System.Action),screen,type.GetMethod(name,flags));
            var redraw=Call("Redraw");
            var refreshHand=Call("RefreshHand");
            var animate=Call("Animate");
            var effects=Call("AdvanceEffects");
            var stats=Call("Stats");
            var clock=type.GetField("_clock",flags);
            var timer=new System.Diagnostics.Stopwatch();
            var timings=new double[240];
            var allocations=new int[240];
            using var recorder=new Unity.Profiling.ProfilerRecorder(Unity.Profiling.ProfilerCategory.Memory,
                "GC.Alloc", 32768, Unity.Profiling.ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
            recorder.Start();
            var probe=new byte[16384];
            recorder.Stop();
            System.GC.KeepAlive(probe);
            bool valid=recorder.Count>0;
            Debug.Log($"[SiegePerf] GC.Alloc recording={valid}, probe={recorder.Count}");
            void Sample(int i, System.Action action)
            {
                recorder.Reset();
                recorder.Start();
                timer.Restart();
                action();
                timer.Stop();
                recorder.Stop();
                allocations[i]=recorder.Count;
                timings[i]=timer.Elapsed.TotalMilliseconds;
            }
            void Report(string name,int n)
            {
                var t=timings.Take(n).OrderBy(ms=>ms).ToArray();
                Debug.Log($"[SiegePerf] {name} n={n} ms={t.Average():F4} median={t[n/2]:F4} p95={t[(n*95+99)/100-1]:F4} GC.Alloc={(valid ? allocations.Take(n).Average() : -1):F1}");
            }

            yield return null;
            for(int i=0;i<4;i++)
            {
                run.Reveal(i);
                Sample(i,refreshHand);
                yield return null;
            }
            Report("partial-redraw",4);
            run.Reveal(4);
            redraw();
            yield return null;
            Assert.That(run.Units.Count(u=>u.Ally),Is.EqualTo(38));
            Capture("DensePrepare","전투 시작","전체 회복");
            for(int i=0;i<180;i++)
            {
                Sample(i,animate);
                if(i%12==0) yield return null;
            }
            Report("prepare-animate",180);
            Call("BeginBattle")();
            yield return null;
            int steps=0;
            void Frame()
            {
                run.Tick(1f/60);
                animate();
                stats();
                effects();
            }
            for(int i=0;i<240&&run.Phase=="battle";i++)
            {
                clock.SetValue(screen,(i+1)/60f);
                screen.enabled=true;
                try { Sample(i,Frame); }
                finally { screen.enabled=false; }
                steps++;
                if(i==122) CaptureEffect("DenseFight","설정","1배속");
                yield return null;
            }
            Assert.That(steps,Is.EqualTo(240));
            Assert.That(_canvas.GetComponentsInChildren<TMP_Text>().Count(n=>n.name is "Damage" or "CriticalDamage"),Is.LessThanOrEqualTo(14));
            Report("battle-tick-visuals",steps);
            Assert.That(run.Phase,Is.EqualTo("battle"));

            // The lifted bridge tracks the preparation ground. Pausing must keep even the lowest row in place.
            type.GetField("_paused",flags).SetValue(screen,true);
            redraw();
            yield return null;
            var bars=_canvas.transform.Find("SafeArea/Field/Health").Cast<RectTransform>().ToArray();
            Assert.That(bars.Length,Is.GreaterThan(10));
            Assert.That(bars.Min(t=>t.anchoredPosition.y),Is.LessThan(TouchLayout ? -115f : -185f));
            Assert.That(bars.Max(t=>t.anchoredPosition.y)-bars.Min(t=>t.anchoredPosition.y),Is.GreaterThan(275f));
            var paused=bars.Select(t=>t.anchoredPosition).ToArray();
            animate();
            Assert.That(bars.Select(t=>t.anchoredPosition),Is.EqualTo(paused));
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_host != null) Object.Destroy(_host);
            yield return null;
        }

        private Button FindButton(string name)
        {
            return _canvas.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == name);
        }

        private bool Ready(string name)
        {
            var button = FindButton(name);
            return button != null && button.isActiveAndEnabled && button.IsInteractable();
        }

        private IEnumerator UntilReady(string name)
        {
            var deadline = Time.realtimeSinceStartup + 30f;
            while (!Ready(name) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(Ready(name), Is.True, $"Timed out waiting for {name}: {VisibleText()}");
        }

        [UnityTest]
        public IEnumerator PhoenixReturnsToEditableFormationOnlyOnceAndRecordsOnlyTheFinalWipe()
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var run=SiegeRun.Create(5,Resources.Load<TextAsset>("SiegeBalance").text);
            run.Choose(13);
            run.Reveal(-1);
            ((List<int>)typeof(SiegeRun).GetField("_relics",flags).GetValue(run)).Add(39);
            var actor=run.Units.First(u=>u.Ally);
            Assert.That(run.PlaceUnit(actor.Id,60,12),Is.True);
            var hp=actor.Hp;
            var hand=run.Cards.ToArray();
            var screen=CreateScreen("Feather battle");
            BindRun(screen,run);
            var history=(SiegeHistory)typeof(SiegeScreen).GetField("_history",flags).GetValue(screen);
            for (int i=0;i<2;i++)
            {
                yield return UntilSpendReady((SiegeButton)FindButton("전투 시작"));
                Click("전투 시작");
                Assert.That(run.Phase,Is.EqualTo("battle"));
                foreach (var ally in run.Units.Where(u=>u.Ally))
                    typeof(SiegeUnit).GetProperty(nameof(SiegeUnit.Hp)).SetValue(ally,0);
                float until=Time.realtimeSinceStartup+6;
                while (run.Phase=="battle" && Time.realtimeSinceStartup<until) yield return null;
                if (i==1) break;
                Assert.That(run.Phase,Is.EqualTo("prepare"));
                Assert.That(run.Wave,Is.EqualTo(1));
                Assert.That(run.PhoenixUsed,Is.True);
                Assert.That(history.Records,Is.Empty);
                Assert.That(run.Cards,Is.EqualTo(hand));
                Assert.That(actor.Hp,Is.EqualTo(hp));
                Assert.That(run.IsPlaced(actor.Id),Is.True);
                AssertText("불사조 깃털 발동");
                Capture("PhoenixReturn","전투 시작","자동 배치");
                Click("자동 배치");
                Assert.That(run.IsPlaced(actor.Id),Is.False);
            }
            Assert.That(run.Phase,Is.EqualTo("lost"));
            AssertText("아군 전멸");
            Assert.That(history.Records.Count,Is.EqualTo(1));
            Assert.That(history.Records[0].Survivors,Is.Zero);
        }

        [UnityTest]
        public IEnumerator SurvivorHudTracksCasualtiesAndOldRecordsLeaveSurvivalUnknown()
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var type=typeof(SiegeScreen);
            var screen=CreateScreen("Survivor display");
            screen.enabled=false;
            var run=WithOpening(678,43);
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            run.Fight();
            type.GetField("_run",flags).SetValue(screen,run);
            type.GetMethod("Redraw",flags).Invoke(screen,null);
            var allies=run.Units.Where(u=>u.Ally).ToArray();
            Assert.That(allies.Length,Is.GreaterThanOrEqualTo(2));
            AssertArmyHealth(run);
            var label=_canvas.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="ArmyPercent");
            Assert.That(label.raycastTarget,Is.False);
            Assert.That(Ready("PotionSlot0"),Is.True);
            for (int i=0;i<allies.Length;i++)
            {
                typeof(SiegeUnit).GetProperty(nameof(SiegeUnit.Hp)).SetValue(allies[i],0);
                yield return new WaitForSecondsRealtime(.1f);
                type.GetMethod("Stats",flags).Invoke(screen,null);
                Assert.That(run.Survivors,Is.EqualTo(allies.Length-i-1));
                AssertArmyHealth(run);
            }
            run.Tick(2f);
            Assert.That(run.Phase,Is.EqualTo("lost"));
            var history=(SiegeHistory)type.GetField("_history",flags).GetValue(screen);
            Assert.That(history.Add(run,System.DateTime.Now),Is.True);
            var record=history.Records.Single();
            Assert.That(record.Survivors,Is.Zero);
            // Match the fields present in pre-survivor saves. A legacy value is never a head count.
            typeof(SiegeRecord).GetField("_survivors",flags).SetValue(record,null);
            typeof(SiegeRecord).GetField("_legacyCastle",flags).SetValue(record,63);
            Assert.That(history.IsValid(),Is.True);
            Assert.That(record.Survivors,Is.EqualTo(-1));
            type.GetMethod("ReturnToTitle",flags).Invoke(screen,null);
            Click("전적");
            Assert.That(FindButton("전적 1").GetComponentsInChildren<TMP_Text>().Select(t=>t.text),Has.Member("—"));
            Click("전적 1");
            AssertText("생존 —");
        }

        [UnityTest]
        public IEnumerator TitleArchiveShowsLockedLevelsAndSortedBattleReports()
        {
            var screen = CreateScreen("Archive");
            yield return null;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(SiegeScreen);
            Click("게임 시작");
            yield return null;
            Assert.That(Ready("쉬움"), Is.True);
            Assert.That(Ready("보통") || Ready("지옥 10"), Is.False);
            Assert.That(type.GetField("_run", flags).GetValue(screen), Is.Null);
            Capture("Difficulty","쉬움","다음 난이도","뒤로");
            Click("다음 난이도");
            Assert.That(FindButton("지옥 1"), Is.Not.Null);
            Assert.That(Ready("지옥 1"), Is.False);
            Capture("DifficultyLocked","이전 난이도","다음 난이도","뒤로");
            Click("뒤로");
            Click("전적");
            yield return null;
            AssertText("아직 끝낸 판이 없어요");
            Click("닫기");
            var codex = (SiegeCodex)type.GetField("_codex", flags).GetValue(screen);
            for(int d=0;d<12;d++) Assert.That(codex.CompleteDifficulty(d), Is.True);
            Click("게임 시작");
            var levels = new[] { "쉬움", "보통", "어려움" }.Concat(Enumerable.Range(1, 10).Select(i => "지옥 " + i)).ToArray();
            var starts = new[] { 0, 3, 6, 9, 10 };
            for (int page = starts.Length - 1; page >= 0; page--)
            {
                foreach (string level in levels.Skip(starts[page]).Take(3))
                    Assert.That(Ready(level), Is.True, level);
                if (page > 0) Click("이전 난이도");
            }
            Capture("DifficultyBaseUnlocked","쉬움","보통","어려움","다음 난이도","뒤로");
            for (int page = 1; page < starts.Length; page++) Click("다음 난이도");
            Capture("DifficultyUnlocked","지옥 8","지옥 9","지옥 10","이전 난이도","뒤로");
            Click("지옥 10");
            yield return null;
            var run = (SiegeRun)type.GetField("_run",flags).GetValue(screen);
            Assert.That(run.Difficulty,Is.EqualTo(12));
            // Keep the real difficulty selection above. The archive needs more than one
            // page of fighters, which a clock-seeded Hell 10 run can lose too early to fill.
            run = SiegeRun.CreateForProfile(7, Resources.Load<TextAsset>("SiegeBalance").text,
                null, codex, difficulty: run.Difficulty);
            BindRun(screen, run);
            for (int wave=1;wave<=50 && run.Phase!="lost" && run.Phase!="won";wave++)
            {
                if (run.Phase=="offer") run.Choose(run.IsMarket ? -1 : run.Offer[0]);
                run.Reveal(-1);
                run.Fight();
                run.Tick(120);
                if (run.EliteReward) run.Choose(run.Offer[0]);
            }
            Assert.That(run.Phase,Is.EqualTo("lost").Or.EqualTo("won"));
            type.GetMethod("Redraw",flags).Invoke(screen,null);
            type.GetMethod("Redraw",flags).Invoke(screen,null);
            Click("타이틀");
            Click("전적");
            yield return null;
            Assert.That(FindButton("전적 2"),Is.Null);
            AssertText("생존 아군");
            Assert.That(FindButton("전적 1").GetComponentsInChildren<TMP_Text>().Select(t=>t.text),
                Has.Member($"{run.Survivors}마리"));
            Capture("History","전적 1","닫기");
            Click("전적 1");
            yield return null;
            var report=((SiegeHistory)type.GetField("_history",flags).GetValue(screen)).Records.Single();
            Assert.That(report.Survivors,Is.EqualTo(run.Survivors));
            Assert.That(VisibleText(),Does.Contain($"생존 {report.Survivors}마리"));
            Assert.That(report.Fighters.Length,Is.GreaterThan(5));
            Assert.That(VisibleText(),Does.Contain("공격 1위").And.Contain("탱킹 1위"));
            void CheckReportRows(IEnumerable<SiegeFighterRecord> expected)
            {
                Assert.That(VisibleText(), Does.Not.Contain("#"));
                var rows=_canvas.GetComponentsInChildren<RectTransform>().Where(t=>t.name=="FighterRow").ToArray();
                var fighters=expected.Take(5).ToArray();
                Assert.That(rows.Length,Is.EqualTo(fighters.Length));
                for(int i=0;i<rows.Length;i++)
                {
                    var f=fighters[i];
                    Assert.That(rows[i].GetChild(0).name,Is.EqualTo("Units/"+f.Key));
                    var values=new[] { f.Wave, f.Dealt, f.Taken, f.Blocked, f.Taken+f.Blocked, f.Kills };
                    var cells=rows[i].GetComponentsInChildren<TMP_Text>().Select(t=>t.text).ToArray();
                    Assert.That(cells[0],Is.Not.Empty);
                    Assert.That(cells.Skip(1),Is.EqualTo(values.Select(v=>v.ToString("N0"))));
                }
            }
            CheckReportRows(report.Fighters.OrderByDescending(x=>x.Dealt));
            Capture("Report","목록","다음 쪽");
            var item=_canvas.transform.Find("SafeArea/Overlay/Archive").GetComponentsInChildren<SiegePointer>()
                .First(pointer=>pointer.name.StartsWith("Relics/"));
            var data=new PointerEventData(EventSystem.current) {position=RectTransformUtility.WorldToScreenPoint(null,item.transform.position)};
            // Batch mode has no hardware pointer. Drive the normal Update path with a virtual mouse.
            var mouse=TouchLayout ? null : UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
            try
            {
                if (TouchLayout) item.OnPointerClick(data);
                else
                {
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,
                        new UnityEngine.InputSystem.LowLevel.MouseState { position=data.position });
                    UnityEngine.InputSystem.InputSystem.Update();
                    mouse.MakeCurrent();
                    item.OnPointerEnter(data);
                }
                Assert.That(type.GetField("_getTip",flags).GetValue(screen),Is.Not.Null);
                yield return null;
                var hint=_canvas.transform.Find("SafeArea/Hint");
                Assert.That(hint.gameObject.activeInHierarchy,Is.True);
                Assert.That(hint.GetComponentInChildren<TMP_Text>().text,Does.Contain("\n"));
                Capture("ReportRelic","목록");
            }
            finally
            {
                if (mouse!=null) UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
            }
            var sort=_canvas.GetComponentsInChildren<Button>().Single(x=>x.name.StartsWith("탱킹 1위"));
            Click(sort.name);
            var tanks=report.Fighters.OrderByDescending(x=>x.Taken+x.Blocked);
            CheckReportRows(tanks);
            Click("다음 쪽");
            CheckReportRows(tanks.Skip(5));
            Assert.That(Ready("이전 쪽"), Is.True);
            Click("목록");
            Click("닫기");
            Assert.That(FindButton("난이도  지옥 10"), Is.Null);
            Click("게임 시작");
            Assert.That(Ready("지옥 10"), Is.True);
            Assert.That(type.GetField("_difficulty", flags).GetValue(screen), Is.EqualTo(12));
        }

        private void Click(string name)
        {
            var button = FindButton(name);
            Assert.That(button, Is.Not.Null, name);
            Assert.That(button.interactable && button.isActiveAndEnabled && button.IsInteractable(), Is.True, name);
            button.onClick.Invoke();
        }

        private void AssertSettingsClosed()
        {
            Assert.That(Ready("설정"), Is.True);
            foreach (var name in new[] { "닫기", "정지", "계속", "효과음 켬", "효과음 끔", "첫 안내 켬", "첫 안내 끔" })
                Assert.That(FindButton(name), Is.Null, name);
        }

        private void AssertBattleControls()
        {
            AssertSettingsClosed();
            Assert.That(Ready("1배속"), Is.True);
            AssertText("1배속");
            Assert.That(VisibleText(), Does.Not.Contain("일시 정지"));
        }

        private void AssertUnopenedHand()
        {
            Assert.That(Ready("한 번에 공개"), Is.True);
            Assert.That(Faces(), Is.Empty);
            Assert.That(_canvas.GetComponentsInChildren<Button>().Count(b => Regex.IsMatch(b.name, "^Card[0-4]$")),
                Is.EqualTo(5));
            for (var i = 0; i < 5; i++)
                Assert.That(Ready("Card" + i), Is.True, $"Card{i}");
        }

        private static string ButtonText(Button button)
        {
            return string.Join(" ", button.GetComponentsInChildren<TMP_Text>()
                .Where(label => label.isActiveAndEnabled).Select(label => label.text));
        }

        private static float PressTime(SiegeButton button) =>
            (float)typeof(SiegeButton).GetField("EarliestPress", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(button);

        private IEnumerator UntilSpendReady(SiegeButton button)
        {
            // Respect transition and double-spend guards even when the seeded battle finishes in one frame.
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var screen = _host.GetComponent<SiegeScreen>();
            var earliest = PressTime(button);
            var lastSpend = (float)typeof(SiegeScreen).GetField("_lastSpend", flags).GetValue(screen);
            var deadline = Time.realtimeSinceStartup + 3f;
            while (Time.unscaledTime < earliest || Time.unscaledTime - lastSpend < .18f)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), button.name);
                yield return null;
            }
        }

        private void TapControl(SiegeButton button, float fromTop, bool inspect, bool cancel=false)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var local = new Vector2(rect.rect.center.x, rect.rect.yMax - fromTop);
            var action = (RectTransform)rect.Find("CardAction");
            if (!inspect && action) local = rect.InverseTransformPoint(action.TransformPoint(action.rect.center));
            var raycaster = _canvas.GetComponent<GraphicRaycaster>();
            var position = RectTransformUtility.WorldToScreenPoint(raycaster.eventCamera, rect.TransformPoint(local));
            var pointer = new PointerEventData(EventSystem.current)
            {
                pointerId = 0, button = PointerEventData.InputButton.Left, eligibleForClick = true,
                position = position, pressPosition = position
            };
            var hits = new List<RaycastResult>();
            raycaster.Raycast(pointer, hits);
            var target = button.gameObject;
            if (hits.Count == 0 && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null &&
                button.targetGraphic.depth < 0)
            {
                // There is no graphics depth in some headless runners. Dispatch to the region covering the point.
                var child = button.GetComponentsInChildren<SiegePointer>().SingleOrDefault(p =>
                    p.transform != rect && RectTransformUtility.RectangleContainsScreenPoint(
                        (RectTransform)p.transform, position, raycaster.eventCamera));
                if (child != null) target = child.gameObject;
                Debug.Log("[SiegeTap] Headless region dispatch without graphic depth");
            }
            else
            {
                Assert.That(hits.Count, Is.GreaterThan(0), $"{button.name} tap at {position} in {Screen.width}x{Screen.height}");
                pointer.pointerCurrentRaycast = pointer.pointerPressRaycast = hits[0];
                target = hits[0].gameObject;
            }

            var handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(target);
            Assert.That(handler, Is.Not.Null);
            if (inspect)
            {
                Assert.That(handler.transform.IsChildOf(rect) && handler != button.gameObject, Is.True);
                Assert.That(handler.GetComponent<SiegePointer>(), Is.Not.Null);
            }
            else Assert.That(handler, Is.EqualTo(button.gameObject));

            pointer.pointerPress = ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerDownHandler);
            Assert.That(pointer.pointerPress, Is.EqualTo(handler));
            if (cancel) ExecuteEvents.Execute(handler, pointer, ExecuteEvents.pointerExitHandler);
            ExecuteEvents.Execute(handler, pointer, ExecuteEvents.pointerUpHandler);
            if (cancel)
            {
                Assert.That(pointer.eligibleForClick, Is.False);
                return;
            }
            Assert.That(pointer.eligibleForClick, Is.True);
            Assert.That(ExecuteEvents.Execute(handler, pointer, ExecuteEvents.pointerClickHandler), Is.True);
        }

        private string VisibleText()
        {
            return string.Join("\n", _canvas.GetComponentsInChildren<TMP_Text>()
                .Where(label => label.isActiveAndEnabled && label.color.a > 0)
                .Select(label => Regex.Replace(label.text, "<[^>]+>", "")));
        }

        private void AssertText(string expected)
        {
            Assert.That(VisibleText(), Does.Contain(expected));
        }

        private void AssertMana(int expected) => AssertManaLabel(_canvas, "ManaBalance", expected);

        private static void AssertManaLabel(Component scope, string name, int expected)
        {
            var labels = scope.GetComponentsInChildren<TMP_Text>()
                .Where(t => t.name == name && t.isActiveAndEnabled && t.color.a > 0f).ToArray();
            Assert.That(labels.Length, Is.EqualTo(1), $"{scope.name}/{name}");
            var label = labels[0];
            Assert.That(label.text, Is.EqualTo(expected.ToString()), $"{scope.name}/{name}");
            if (name == "ManaBalance") Assert.That(label.GetComponentInParent<Button>(), Is.Null);
            VisibleImage(label.transform.parent, "Mana");
        }

        private void AssertServiceTiles(SiegeRun run)
        {
            var names = new[] { "♥ 야수", "♣ 언데드", "♦ 골렘", "♠ 악마", "전체 회복" };
            for (int i = 0; i < names.Length; i++)
            {
                var button = FindButton(names[i]);
                Assert.That(button, Is.Not.Null, names[i]);
                Assert.That(((RectTransform)button.transform).rect.size, Is.EqualTo(new Vector2(240, TouchLayout ? 176 : 166)), names[i]);
                var inspect = button.GetComponentsInChildren<SiegePointer>().Single(p=>p.transform!=button.transform);
                var upper = ((RectTransform)inspect.transform).rect;
                Assert.That(upper.height, Is.EqualTo(85), names[i]);
                float realHeight = (((RectTransform)button.transform).rect.height-upper.height) *
                    (TouchLayout ? .88f * .4f : .75f * .8f);
                Assert.That(realHeight,Is.GreaterThanOrEqualTo(TouchLayout ? 32 : 40), names[i]);
                AssertManaLabel(button, "ManaCost", i == 4 ? run.HealCost : run.UpgradeCost(i));
            }
        }

        private static void CheckButtonFrames(string scene,Transform area,Transform tray)
        {
            int services=0;
            foreach (var graphic in area.GetComponentsInChildren<SiegeInlay>())
            {
                if (graphic.name is not ("ServicePrice" or "ActionFace" or "DifficultyRibbon")) continue;
                var rect=graphic.rectTransform;
                Assert.That(graphic.raycastTarget,Is.False,scene+" decorative edge");
                if (graphic.name=="ActionFace")
                {
                    var button=(RectTransform)rect.parent;
                    Assert.That(rect.rect.size,Is.EqualTo(button.rect.size),scene+" "+button.name);
                    Assert.That(rect.anchoredPosition,Is.EqualTo(Vector2.zero),scene+" action centre");
                }
                if (graphic.name!="ServicePrice" || !tray || !rect.IsChildOf(tray)) continue;
                services++;
                var track=(RectTransform)rect.parent.Find("ServiceGauge");
                Assert.That(track,Is.Not.Null,scene);
                // Evaluate after FitViewport: the old border remained at 218 while the fill stretched.
                foreach (int side in new[]{-1,1})
                {
                    float gaugeEdge=rect.InverseTransformPoint(track.TransformPoint(Vector3.right*(track.rect.width*.5f*side))).x;
                    Assert.That(gaugeEdge,Is.EqualTo(rect.rect.width*.5f*side).Within(.1f),scene+" "+rect.parent.name);
                }
            }
            if (tray && (tray.Find("Services") || tray.Find("TouchServices")))
                Assert.That(services,Is.EqualTo(5),scene+" upgrade and heal faces");
        }

        private string[] SummoningFaces()
        {
            // Only the central hand should be visible until the result closes.
            var result = Faces("ResultCard");
            Assert.That(result, Has.Length.EqualTo(5));
            Assert.That(Faces(), Is.Empty, "No second hand below the result.");
            Assert.That(VisibleText(), Does.Not.Contain("여러 아군 선택"));
            return result;
        }

        private string[] Faces(string faceName = "Face")
        {
            return _canvas.GetComponentsInChildren<Image>().Where(img => img.name == faceName).Select(img =>
            {
                Assert.That(img.sprite, Is.Not.Null);
                var labels = img.GetComponentsInChildren<TMP_Text>();
                Assert.That(labels.Length, Is.EqualTo(2));
                Assert.That(labels[0].text, Does.Match("^(10|[2-9AJQK])$"));
                Assert.That(labels[1].text, Does.Match("^[♥♣♦♠]$"));
                return labels[0].text + labels[1].text;
            }).ToArray();
        }

        private void Capture(string stage, params string[] names) => CaptureViews(stage, names, 1920, 1080, 800, 360);

        private void CaptureEffect(string stage, params string[] names) => CaptureViews(stage, names, 1600, 900, 844, 390);

        private void CaptureViews(string stage, string[] names, int width, int height, int mobileWidth, int mobileHeight)
        {
            var text = VisibleText();
            Assert.That(text, Does.Not.Contain("·"), stage);
            Assert.That(text, Does.Not.Match(@"(?m)^(용사\s+\d+명|VS)$"), stage);
            foreach (var crest in _canvas.GetComponentsInChildren<RectTransform>().Where(t=>t.name=="StatusCrests"))
                foreach (var label in crest.GetComponentsInChildren<TMP_Text>(true))
                {
                    Assert.That(label.name,Is.Not.EqualTo("Survivors"),stage);
                    Assert.That(label.text,Does.Not.Match(@"^아군\s+\d+마리$"),stage);
                }
            var tray = _canvas.transform.Find("SafeArea/Controls").GetComponentsInChildren<RectTransform>()
                .SingleOrDefault(t => t.name == "HandTray");
            if (tray != null)
            {
                Assert.That(tray.localScale.x, Is.EqualTo(tray.localScale.y));
                if (TouchLayout) Assert.That(tray.localScale.y, Is.EqualTo(.88f).Within(.001f), stage);
                else Assert.That(tray.localScale.y, Is.InRange(.799f,1.001f), stage);
                if (FindButton("전투 시작") != null || FindButton("넘기기") != null)
                    Assert.That(tray.Find("Services") != null, Is.EqualTo(!TouchLayout), stage);
                Assert.That(tray.anchoredPosition.y - 450 * tray.localScale.y, Is.EqualTo(-450).Within(.1f));
            }
            foreach (var removed in new[] { "마왕성 방어 중", "소환할 카드 선택", "카드 공개", "군단 소환",
                         "출전 병력", "용사 한 명당", "지난 전투 마력", "이번 도전에 함께할" })
                Assert.That(text, Does.Not.Contain(removed), stage);
            var area = (RectTransform)_canvas.transform.Find("SafeArea");
            Assert.That(area, Is.Not.Null);
            Assert.That(area.rect.size, Is.EqualTo(new Vector2(1600, 900)));
            var buttons = names.Select(name =>
            {
                var button = FindButton(name);
                Assert.That(button, Is.Not.Null, $"{stage}: {name}");
                return button;
            }).ToArray();

            Canvas.ForceUpdateCanvases();
            // Headless runs have no render target. Raycast in the original overlay before simulating both sizes.
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                CheckCenters(stage, buttons, null);
            if (TouchLayout)
            {
                CheckViewport($"Mobile-{stage}", area, buttons, mobileWidth, mobileHeight, 32);
                if(stage is "Title" or "Draw" or "StraightFive" or "Prepare" or "Clash" or "TenthShop" or "TenthReady" or "TenthPrize"
                    or "FormationFootDrag" or "FormationFootPlaced" or "FormationFootBattle"
                    or "PracticeFootDrag" or "PracticeFootPlaced" or "PracticeFootBattle")
                    CheckViewport($"Phone-{stage}",area,buttons,1280,591,0);
                if (stage is "HandCards" or "GuideFullHouse" or "AllyGrade" or "HandResult" or "UnitHint" or "WaveHint" or "Title" or "Display" or "Draw" or "Prepare" or "Settings")
                    CheckViewport($"Notch-{stage}", area, buttons, 932, 430, 0);
            }
            else
            {
                CheckViewport($"Siege-{stage}", area, buttons, width, height, 0);
                if (stage is "HandCards" or "GuideFullHouse" or "AllyGrade" or "HandResult" or "UnitHint" or "WaveHint" or "Draw" or "Prepare" or "Clash" or "Guide" or "Inspect" or "Settings" or "Title" or "Market" or "Win" or "Lose" or "Display")
                    CheckViewport($"Wide-{stage}", area, buttons, 2100, 900, 0);
                if (stage is "HandCards" or "GuideFullHouse" or "AllyGrade" or "HandResult" or "UnitHint" or "WaveHint" or "Title" or "Prepare" or "Draw" or "Display" or "Settings" or "Inspect" or "Clash")
                {
                    CheckViewport($"Window-{stage}", area, buttons, 1280, 720, 0);
                    CheckViewport($"QHD-{stage}", area, buttons, 2560, 1440, 0);
                    CheckViewport($"UHD-{stage}", area, buttons, 3840, 2160, 0);
                }
            }
            CheckButtonInk(stage, buttons);
        }

        private void CheckViewport(string name, RectTransform area, Button[] buttons, int width, int height, int inset)
        {
            var safe = name.StartsWith("Phone-") ? new Rect(52,0,width-52,height) :
                name.StartsWith("Notch-") ? new Rect(59, 18, width - 77, height - 18) :
                new Rect(inset, 0, width - 2 * inset, height);
            var screen = _host.GetComponent<SiegeScreen>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var center = new Vector2(width, height) / 2;
            var previousActive = RenderTexture.active;
            var previousMode = _canvas.renderMode;
            var previousCamera = _canvas.worldCamera;
            var previousDistance = _canvas.planeDistance;
            var previousScale = area.localScale;
            var previousPosition = area.anchoredPosition3D;
            Camera camera = null;
            RenderTexture target = null;
            try
            {
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                {
                    camera = new GameObject("Siege Capture Camera").AddComponent<Camera>();
                    camera.enabled = false;
                    camera.orthographic = true;
                    camera.orthographicSize = height * .5f;
                    camera.aspect = (float)width / height;
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = Color.black;
                    target = RenderTexture.GetTemporary(width, height, 24);
                    camera.targetTexture = target;
                    _canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    _canvas.worldCamera = camera;
                    _canvas.planeDistance = 1;
                }

                typeof(SiegeScreen).GetMethod("FitViewport", flags).Invoke(screen, new object[] { safe, center * 2 });
                Assert.That(area.anchoredPosition, Is.EqualTo(safe.center - center), name);
                float fit = Mathf.Min(safe.width / area.rect.width, safe.height / area.rect.height);
                Assert.That(area.localScale.x, Is.EqualTo(fit).Within(.001f), name);
                Assert.That(area.localScale.y, Is.EqualTo(fit).Within(.001f), name);
                var tray = area.Find("Controls").GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "HandTray");
                if (tray != null)
                {
                    float expected = TouchLayout ? .88f : width switch
                    {
                        1280 => 1f, 1920 => .88f, 2560 => .83f, 3840 => .8f, _ => .94f
                    };
                    Assert.That(tray.localScale.y, Is.EqualTo(expected).Within(.001f), name);
                    Assert.That(tray.anchoredPosition.y - 450 * tray.localScale.y, Is.EqualTo(-450).Within(.1f), name);
                }
                Canvas.ForceUpdateCanvases();
                foreach (string field in new[]{"_modalDim","_resultDim","_saleConfirm"})
                {
                    var cover=(RectTransform)typeof(SiegeScreen).GetField(field,flags).GetValue(screen);
                    if (!cover || !cover.gameObject.activeInHierarchy) continue;
                    Assert.That(cover.rect.width*fit,Is.EqualTo((float)width).Within(.2f),name+" "+field+" width");
                    Assert.That(cover.rect.height*fit,Is.EqualTo((float)height).Within(.2f),name+" "+field+" height");
                    Assert.That((cover.anchoredPosition*fit+area.anchoredPosition).magnitude,Is.LessThan(.2f),name+" "+field+" centre");
                }
                if (TouchLayout)
                {
                    var court=(RectTransform)area.Find("BattleCourt");
                    Assert.That(court.rect.width*fit,Is.EqualTo((float)width).Within(.2f),name+" field width");
                    Assert.That(court.anchoredPosition.x*fit+area.anchoredPosition.x,Is.EqualTo(0).Within(.2f),name+" field centre");
                    if ((FindButton("전투 시작") || FindButton("넘기기")) && tray)
                    {
                        var bands=tray.GetComponentsInChildren<Image>().Where(i=>i.name=="Shade"
                            && i.rectTransform.rect.width*fit*.88f>=width-.1f).ToArray();
                        Assert.That(bands.Length,Is.GreaterThanOrEqualTo(3),name+" full-width service background");
                    }
                }
                var panel = area.Find("Arrival/SummonRank/HandResult") as RectTransform;
                CheckButtonFrames(name,area,tray);
                if (panel && panel.gameObject.activeInHierarchy && tray)
                {
                    var edge = TouchLayout ? (RectTransform)tray.Find("Hand") : tray;
                    float top = TouchLayout ? edge.rect.yMax : edge.rect.yMax - 732;
                    var bottom = edge.InverseTransformPoint(panel.TransformPoint(new Vector3(0,panel.rect.yMin,0))).y;
                    Assert.That(bottom, Is.GreaterThan(top + 7), name + " result hidden behind actions");
                    foreach (var label in panel.GetComponentsInChildren<TMP_Text>())
                        Assert.That(label.isTextOverflowing,Is.False,name+" "+label.text);
                }
                if (camera != null)
                {
                    camera.Render();
                    SaveCapture(name, target);
                }
                // Overlay world coordinates are already pixels. Recenter the simulated viewport on the canvas.
                var canvasRect = (RectTransform)_canvas.transform;
                var offset = camera == null ? center - (Vector2)canvasRect.TransformPoint(canvasRect.rect.center) : Vector2.zero;
                foreach (var button in buttons)
                    CheckCorners(name, (RectTransform)button.transform, camera, offset, safe);
                if (camera != null) CheckCenters(name, buttons, camera);
                if (camera != null && name.EndsWith("-WaveHint"))
                {
                    var track = area.Find("Controls").GetComponentsInChildren<RectTransform>().Single(t => t.name == "WaveTrack");
                    var raycaster = _canvas.GetComponent<GraphicRaycaster>();
                    var hits = new List<RaycastResult>();
                    var cursor = new PointerEventData(EventSystem.current);
                    for (int i = 1; i <= 11; i++)
                    {
                        var waveHit = track.Find("WaveInfo" + Mathf.Min(i, 10));
                        var point = i == 11 ? track.Find("EliteWave") : waveHit;
                        cursor.position = RectTransformUtility.WorldToScreenPoint(camera, point.position);
                        hits.Clear();
                        raycaster.Raycast(cursor, hits);
                        Assert.That(hits, Is.Not.Empty, name + " wave " + i);
                        Assert.That(hits[0].gameObject, Is.EqualTo(waveHit.gameObject), name + " wave " + i);
                    }
                }
            }
            finally
            {
                if (camera != null) camera.targetTexture = null;
                _canvas.renderMode = previousMode;
                _canvas.worldCamera = previousCamera;
                _canvas.planeDistance = previousDistance;
                typeof(SiegeScreen).GetMethod("Fit", flags).Invoke(screen, null);
                area.localScale = previousScale;
                area.anchoredPosition3D = previousPosition;
                RenderTexture.active = previousActive;
                if (target != null) RenderTexture.ReleaseTemporary(target);
                if (camera != null) Object.Destroy(camera.gameObject);
                Canvas.ForceUpdateCanvases();
            }
        }

        private static void CheckCorners(string stage, RectTransform rect, Camera camera, Vector2 offset, Rect safe)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var pixels = corners.Select(c => RectTransformUtility.WorldToScreenPoint(camera, c) + offset).ToArray();
            var width = Vector2.Distance(pixels[0], pixels[3]);
            var height = Vector2.Distance(pixels[0], pixels[1]);
            var id = $"[SiegeLayout] {stage} {rect.name} {width:F2} x {height:F2} px";
            Debug.Log(id);
            Assert.That(width > 0 && height > 0, Is.True, id);
            if (stage.StartsWith("Window-")) Assert.That(height, Is.GreaterThanOrEqualTo(40), id);
            const float epsilon = .05f;
            foreach (var point in pixels)
                Assert.That(point.x >= safe.xMin - epsilon && point.x <= safe.xMax + epsilon &&
                            point.y >= safe.yMin - epsilon && point.y <= safe.yMax + epsilon,
                    Is.True, $"{id}: corner {point} outside {safe}");
        }

        private void CheckCenters(string stage, Button[] buttons, Camera camera)
        {
            var raycaster = _canvas.GetComponent<GraphicRaycaster>();
            Assert.That(raycaster, Is.Not.Null);
            Assert.That(EventSystem.current, Is.Not.Null);
            var pointer = new PointerEventData(EventSystem.current);
            var hits = new List<RaycastResult>();
            foreach (var button in buttons)
            {
                var rect = (RectTransform)button.transform.Find("CardAction") ?? (RectTransform)button.transform;
                pointer.position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
                hits.Clear();
                raycaster.Raycast(pointer, hits);
                var id = $"[SiegeRaycast] {stage} {button.name} at {pointer.position}";
                if (hits.Count == 0 && camera == null && button.targetGraphic.depth < 0)
                {
                    Debug.Log($"{id}: no headless canvas depth, center hit unverified");
                    continue;
                }
                if (hits.Count == 0)
                {
                    var graphic = button.targetGraphic;
                    Debug.Log($"[SiegeDiag] {id} depth={graphic.depth} cull={graphic.canvasRenderer.cull} active={graphic.isActiveAndEnabled} target={graphic.raycastTarget} direct={graphic.Raycast(pointer.position,camera)} inside={RectTransformUtility.RectangleContainsScreenPoint(rect,pointer.position,camera)} viewport={camera?.ScreenToViewportPoint(pointer.position)} display={Display.RelativeMouseAt(pointer.position)}");
                }
                Assert.That(hits.Count, Is.GreaterThan(0), id);
                var hit = hits[0].gameObject;
                Assert.That(hit.GetComponentInParent<Button>(), Is.EqualTo(button), $"{id}: first hit {hit.name}");
            }
        }

        private static void SaveCapture(string name, RenderTexture target)
        {
            var folder = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "../Logs"));
            Directory.CreateDirectory(folder);
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
                var samples = Enumerable.Range(0, 32 * 18).Select(i => (Color32)image.GetPixel(
                    (2 * (i % 32) + 1) * target.width / 64, (2 * (i / 32) + 1) * target.height / 36));
                Assert.That(samples.Distinct().Count(), Is.GreaterThan(8), $"Empty {name} capture");
            }
            finally
            {
                Object.Destroy(image);
            }
        }
    }
}
