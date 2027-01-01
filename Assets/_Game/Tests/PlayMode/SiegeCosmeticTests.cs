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
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeCosmeticTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static bool Touch => UnityEngine.Application.isMobilePlatform ||
            System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private GameObject _host;
        private SiegeScreen _screen;
        private Canvas _canvas;
        private void Invoke(string method,params object[] args) =>
            typeof(SiegeScreen).GetMethod(method,Private).Invoke(_screen,args);
        private string Text(string name) =>
            _canvas.GetComponentsInChildren<TMP_Text>().Single(t=>t.name==name).text;
        private Button Find(string name) =>
            _canvas.GetComponentsInChildren<Button>().SingleOrDefault(b=>b.name==name);

        private SiegeCodex _book;
        private void Set(string name,object value) => typeof(SiegeScreen).GetField(name,Private).SetValue(_screen,value);
        private int Equipped(string slot) => (int)typeof(SiegeScreen).GetProperty("Equipped"+slot,Private).GetValue(_screen);
        private static int Pack(int title,int back) => (int)typeof(SiegeScreen)
            .GetMethod("PackCosmetics",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{title,back});

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Isolate the player profile in batch mode.");
            _host=new GameObject("Achievement rewards");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen=_host.AddComponent<SiegeScreen>();
            _canvas=_host.GetComponentInChildren<Canvas>();
            _book=(SiegeCodex)typeof(SiegeScreen).GetField("_codex",Private).GetValue(_screen);
            Set("_desktop",!Touch);
            Set("_coach",false);
            Set("_sound",false);
            Set("_music",false);
            Invoke("Fit");
            Invoke("Redraw");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_host) Object.Destroy(_host);
            yield return null;
        }

        private void CompleteBook()
        {
            foreach(char suit in "hcds")
                for(int i=0;i<10;i++) _book.DiscoverUnit(suit.ToString()+i);
            foreach(string key in new[]{"knight","guard","mage","king","midboss","finalboss","raider","bastion","bomber"})
                _book.DiscoverUnit(key);
            for(int i=0;i<60;i++) _book.DiscoverRelic(i);
            for(int i=0;i<4;i++) _book.AddTraits(i,10000);
            for(int i=0;i<12;i++) _book.CompleteDifficulty(i);
        }

        private void SettleFeats()
        {
            var run=SiegeRun.Create(11,Resources.Load<TextAsset>("SiegeBalance").text)
                .EnableAdventures().EnableVeterans();
            run.Choose(run.Offer[0]);
            var ally=(SiegeUnit)typeof(SiegeRun).GetMethod("Spawn",Private)
                .Invoke(run,new object[]{"h0",-1});
            typeof(SiegeUnit).GetProperty("BestSurvival").SetValue(ally,30);
            typeof(SiegeUnit).GetField("Dealt",Private).SetValue(ally,12345);
            typeof(SiegeRun).GetProperty("Wave").SetValue(run,run.EventWave(0));
            Assert.That(run.ResolveEvent(run.EventChoices-1),Is.True);
            run.MagicUses[5]=1;
            typeof(SiegeRun).GetProperty("SpecialRoyal").SetValue(run,true);
            typeof(SiegeRun).GetProperty("BestHandRank").SetValue(run,9);
            typeof(SiegeRun).GetProperty("Wave").SetValue(run,50);
            typeof(SiegeRun).GetProperty("Phase").SetValue(run,"won");
            var history=new SiegeHistory();
            Assert.That(history.Add(run,new System.DateTime(2027,1,1)),Is.True);
            Invoke("RecordCareer",history.Records[0]);
            Invoke("RecordCareer",history.Records[0]);
        }

        [UnityTest]
        public IEnumerator LockedPreviewsAndStalePreferencesNeverGrantRewards()
        {
            yield return null;
            yield return Press("도감");
            yield return Press("업적");
            yield return Press("Achievement0");
            Assert.That(Find("WearTitle").IsInteractable() || Find("WearBack").IsInteractable(),Is.False);
            Invoke("WearCosmetics",0,0);
            Assert.That(Equipped("Title"),Is.EqualTo(-1));
            Assert.That(Equipped("Back"),Is.EqualTo(-1));
            yield return Capture("Locked");
            yield return Press("ShowRelicGoals");
            Assert.That(Find("NextRelic48"),Is.Not.Null);
            _book.DiscoverUnit("h0");
            Invoke("RestoreCosmetics",Pack(0,11));
            Assert.That(Equipped("Title"),Is.EqualTo(0));
            Assert.That(Equipped("Back"),Is.EqualTo(-1));
            Invoke("RestoreCosmetics",int.MaxValue);
            Assert.That(Equipped("Title"),Is.EqualTo(-1));
            Assert.That(Equipped("Back"),Is.EqualTo(-1));
            Assert.That(_book.DiscoveredMonsters,Is.EqualTo(1));
            Assert.That(_book.HighestDifficulty,Is.Zero);
        }

        [UnityTest]
        public IEnumerator SixteenRewardsMixAndRestoreWithoutChangingLegacyCodes()
        {
            CompleteBook();
            Invoke("RestoreCosmetics",Pack(12,11));
            Assert.That(Equipped("Title"),Is.EqualTo(-1));
            Assert.That(Equipped("Back"),Is.EqualTo(11));
            SettleFeats();
            var codes=new HashSet<int>();
            for(int title=-1;title<SiegeAchievements.Count;title++)
                for(int back=-1;back<SiegeAchievements.Count;back++)
                {
                    int code=Pack(title,back);
                    if (title<12 && back<12) Assert.That(code,Is.EqualTo((title+1)*13+back+1));
                    Assert.That(codes.Add(code),Is.True);
                    Invoke("RestoreCosmetics",code);
                    Assert.That(Equipped("Title"),Is.EqualTo(title));
                    Assert.That(Equipped("Back"),Is.EqualTo(back));
                }
            Invoke("RestoreCosmetics",0);
            yield return null;
            yield return Press("도감");
            yield return Press("업적");
            Assert.That(Text("Collection3"),Does.Contain("16 / 16"));
            var titles=new HashSet<string>();
            var backs=new HashSet<string>();
            for(int id=0;id<SiegeAchievements.Count;id++)
            {
                if (id==4) yield return Press("종족");
                if (id==8) yield return Press("전투");
                if (id==12) yield return Press("위업");
                yield return Press("Achievement"+id);
                Assert.That(titles.Add(Text("RewardTitle")),Is.True);
                Assert.That(backs.Add(Text("RewardBack")),Is.True);
                Assert.That(Find("WearTitle").IsInteractable() && Find("WearBack").IsInteractable(),Is.True);
                var icon=_canvas.GetComponentsInChildren<Image>().Single(i=>i.name=="BackEmblem"+id);
                Assert.That(icon.sprite && !icon.raycastTarget,Is.True);
                if (id==0) yield return Press("WearTitle");
                if (id==11) yield return Press("WearBack");
            }
            Assert.That(Equipped("Title"),Is.EqualTo(0));
            Assert.That(Equipped("Back"),Is.EqualTo(11));
            Assert.That(Text("WornPair"),Does.Contain("첫 계약자").And.Contain("지옥의 왕관"));
            yield return Capture("Equipped");
            yield return Press("WearBack");
            yield return Press("Achievement14");
            yield return Press("WearTitle");
            Assert.That(Equipped("Title"),Is.EqualTo(14));
            Assert.That(Equipped("Back"),Is.EqualTo(15));
            yield return Capture("Veteran");
            yield return Press("도감 닫기");
            Assert.That(Text("EquippedTitle"),Is.EqualTo("살아 있는 전설"));
            yield return Capture("Title");

            // Batch mode stays out of PlayerPrefs. Pass the same stored value to a fresh screen.
            int stored=Pack(Equipped("Title"),Equipped("Back"));
            yield return Cleanup();
            Setup();
            CompleteBook();
            SettleFeats();
            Invoke("RestoreCosmetics",stored);
            Invoke("Redraw");
            yield return null;
            yield return Press("TitleInsignia");
            yield return Press("WearTitle");
            Assert.That(Equipped("Title"),Is.EqualTo(-1));
            Assert.That(Equipped("Back"),Is.EqualTo(15));
            yield return Press("Achievement15");
            yield return Press("WearBack");
            Assert.That(Equipped("Back"),Is.EqualTo(-1));
            yield return Press("WearBack");
            yield return Press("WearTitle");
            yield return Press("RestoreCosmetics");
            Assert.That(Equipped("Title"),Is.EqualTo(-1));
            Assert.That(Equipped("Back"),Is.EqualTo(-1));
            yield return Press("도감 닫기");
            Assert.That(Find("TitleInsignia"),Is.Null);
        }

        [UnityTest]
        public IEnumerator BrowseEveryCardAndEncounterBeforeDiscoveryThenReadSpeciesTotals()
        {
            yield return null;
            yield return Press("도감");
            yield return Press("특수 카드");
            Assert.That(Text("Collection4"),Does.Contain("0 / 8"));
            int[] prices={25,60,40,30,30,55,45,90};
            var names=new HashSet<string>();
            for(int i=0;i<prices.Length;i++)
            {
                yield return Press("Entry"+i);
                Assert.That(names.Add(Text("GuideTitle")),Is.True);
                Assert.That(Text("GuideEffect"),Is.Not.Empty);
                Assert.That(Text("GuidePrice"),Does.EndWith(prices[i].ToString()));
                Assert.That(Text("GuideSale"),Does.EndWith((prices[i]/2).ToString()));
                CheckDetailText();
                if (i==5) yield return Capture("SpecialCards");
            }
            yield return Press("운 시험");
            Assert.That(Text("Collection5"),Does.Contain("0 / 22"));
            for(int i=0;i<22;i++)
            {
                if (i>0 && i%8==0) yield return Press("다음 쪽");
                yield return Press("Entry"+i);
                Assert.That(Text("GuideTitle"),Is.EqualTo(SiegeRun.EncounterName(i)));
                Assert.That(names.Add(Text("GuideTitle")),Is.True);
                Assert.That(Text("GuideOffer"),Is.Not.Empty);
                Assert.That(Text("GuidePass"),Does.Contain("지나가면"));
                CheckDetailText();
                if (i==10 || i==21) yield return Capture("Encounter"+i);
            }
            Assert.That(_book.Career.UsedCards+_book.Career.VisitedEvents,Is.Zero);
            Assert.That(_book.DiscoveredMonsters,Is.Zero);
            SettleFeats();
            yield return Press("몬스터");
            Assert.That(Text("Collection4"),Does.Contain("1 / 8"));
            Assert.That(Text("Collection5"),Does.Contain("1 / 22"));
            Assert.That(Text("CareerSummons"),Is.EqualTo("1마리"));
            Assert.That(Text("CareerDamage"),Is.EqualTo(12345.ToString("N0")));
            Assert.That(Text("CareerWins"),Is.EqualTo("1판"));
            yield return Capture("Career");
        }

        private void CheckDetailText()
        {
            var detail=_canvas.transform.Find("SafeArea/Overlay/Codex/CodexDetail");
            foreach(var label in detail.GetComponentsInChildren<TMP_Text>())
            {
                label.ForceMeshUpdate();
                Assert.That(label.isTextOverflowing || label.isTextTruncated,Is.False,label.text);
            }
        }

        [UnityTest]
        public IEnumerator OnlyUnopenedCardsWearTheBackThroughTheFinalHeartbeat()
        {
            CompleteBook();
            Invoke("RestoreCosmetics",Pack(5,5));
            var run=SiegeRun.Create(678,Resources.Load<TextAsset>("SiegeBalance").text);
            run.Choose(run.Offer[0]);
            Set("_run",run);
            Invoke("Redraw");
            yield return new WaitForSecondsRealtime(.8f);
            for(int i=0;i<5;i++)
            {
                var card=Find("Card"+i).transform;
                Assert.That(card.Find("Back/BackInlay").GetComponent<SiegeBackInlay>().raycastTarget,Is.False);
                Assert.That(card.Find("Back/BackEmblem5").GetComponent<Image>().raycastTarget,Is.False);
            }
            yield return Capture("Deal");
            for(int i=0;i<4;i++) yield return Press("Card"+i);
            Assert.That(_canvas.GetComponentsInChildren<SiegeBackInlay>().Length,Is.EqualTo(1));
            yield return Press("Card4");
            Assert.That(Find("Card4").transform.Find("Heartbeat"),Is.Not.Null);
            Assert.That(run.Cards[4],Is.Null);
            float deadline=Time.realtimeSinceStartup+5;
            while(run.Phase=="draw" && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.That(run.Phase,Is.EqualTo("prepare"));
            Assert.That(_canvas.GetComponentsInChildren<SiegeBackInlay>(),Is.Empty);
            var images=_canvas.GetComponentsInChildren<Image>();
            Assert.That(images.Any(i=>i.name=="RankBorder"),Is.True);
            Assert.That(images.Count(i=>i.name=="SummoningSuit"),Is.EqualTo(run.SummonCards.Count()));
        }

        private IEnumerator Press(string name)
        {
            var button=Find(name);
            Assert.That(button && button.IsInteractable(),Is.True,name);
            float ready=(float)typeof(SiegeButton).GetField("EarliestPress",Private).GetValue(button);
            Assert.That(ready-Time.unscaledTime,Is.LessThan(3),name);
            while (Time.unscaledTime<ready) yield return null;
            Canvas.ForceUpdateCanvases();
            var pointer=new PointerEventData(EventSystem.current)
            {
                button=PointerEventData.InputButton.Left, pointerId=Touch ? 0 : -1, eligibleForClick=true,
                position=RectTransformUtility.WorldToScreenPoint(null,button.transform.position)
            };
            pointer.pressPosition=pointer.position;
            var hits=new List<RaycastResult>();
            _canvas.GetComponent<GraphicRaycaster>().Raycast(pointer,hits);
            if (SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null || hits.Count>0)
            {
                Assert.That(hits,Is.Not.Empty,name);
                Assert.That(hits[0].gameObject.GetComponentInParent<Button>(),Is.SameAs(button),name);
                pointer.pointerCurrentRaycast=hits[0];
            }
            ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerUpHandler);
            Assert.That(pointer.eligibleForClick,Is.True,name);
            ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerClickHandler);
            yield return null;
        }

        private IEnumerator Capture(string stage)
        {
            int w=Touch ? 800 : 1920,h=Touch ? 360 : 1080,inset=Touch ? 32 : 0;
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
                    camera=new GameObject("Cosmetic capture").AddComponent<Camera>();
                    camera.enabled=false;
                    camera.orthographic=true;
                    camera.orthographicSize=h*.5f;
                    camera.targetTexture=target=RenderTexture.GetTemporary(w,h,24);
                    _canvas.renderMode=RenderMode.ScreenSpaceCamera;
                    _canvas.worldCamera=camera;
                    _canvas.planeDistance=1;
                }
                Invoke("FitViewport",new Rect(inset,0,w-2*inset,h),new Vector2(w,h));
                Canvas.ForceUpdateCanvases();
                foreach(var button in _canvas.GetComponentsInChildren<SiegeButton>())
                {
                    if (!camera || button.name is not ("WearTitle" or "WearBack" or "TitleInsignia" or "RestoreCosmetics")) continue;
                    var corners=new Vector3[4];
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    foreach(var corner in corners)
                    {
                        var screen=RectTransformUtility.WorldToScreenPoint(camera,corner);
                        Assert.That(screen.x,Is.InRange(inset-1f,w-inset+1f),button.name);
                        Assert.That(screen.y,Is.InRange(-1f,h+1f),button.name);
                    }
                }
                foreach (var label in _canvas.GetComponentsInChildren<TMP_Text>())
                {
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
                    string name=(Touch ? "TouchCosmetics-" : "Cosmetics-")+stage+".png";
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
                Invoke("Fit");
                Canvas.ForceUpdateCanvases();
            }
            yield return null;
        }
    }
}
