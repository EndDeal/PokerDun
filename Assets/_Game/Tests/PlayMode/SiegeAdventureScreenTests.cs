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
    public sealed class SiegeAdventureScreenTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static bool Touch=>UnityEngine.Application.isMobilePlatform ||
            System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private SiegeScreen _screen;
        private Canvas _canvas;
        private string _json;
        private void Set(string field,object value)=>typeof(SiegeScreen).GetField(field,Private).SetValue(_screen,value);
        private void Call(string method,params object[] args)=>typeof(SiegeScreen).GetMethod(method,Private).Invoke(_screen,args);
        private SiegeButton Find(string key)=>_canvas.GetComponentsInChildren<SiegeButton>().SingleOrDefault(b=>b.name==key);

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Use the isolated batch profile.");
            var host=new GameObject("Encounter screen tests");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            _screen=host.AddComponent<SiegeScreen>();
            _canvas=host.GetComponentInChildren<Canvas>();
            _json=Resources.Load<TextAsset>("SiegeBalance").text;
            Set("_desktop",!Touch);
            Set("_coach",false);
            Set("_sound",false);
            Set("_music",false);
            Call("Fit");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_screen) Object.Destroy(_screen.gameObject);
            yield return null;
        }

        private void Show(SiegeRun run)
        {
            Call("ClearEventDisplay");
            Set("_run",run);
            Call("Redraw");
            Canvas.ForceUpdateCanvases();
        }

        // Pin only the schedule for the layout sweep. The resume test below uses a real seeded campaign.
        private SiegeRun Encounter(int id,int seed=678)
        {
            var run=SiegeRun.Create(seed,_json).EnableAdventures();
            run.Choose(run.Offer[0]);
            ((int[])typeof(SiegeRun).GetField("_eventWaves",Private).GetValue(run))[0]=run.Wave;
            ((int[])typeof(SiegeRun).GetField("_eventIds",Private).GetValue(run))[0]=id;
            Assert.That(run.PendingEvent,Is.EqualTo(id));
            return run;
        }

        [UnityTest]
        public IEnumerator OnlyTheWinningCupGlowsAndTheEmptyCupKeepsItsCaption()
        {
            int prizes=0;
            for (int choice=0;choice<3;choice++)
            {
                var run=Encounter(20);
                Show(run);
                int mana=run.Mana;
                Find("EventChoice"+choice).onClick.Invoke();
                yield return new WaitForSecondsRealtime(.62f);
                var views=_canvas.GetComponentsInChildren<RectTransform>();
                bool won=run.Mana>mana;
                Assert.That(views.Count(t=>t.name=="WinningCupGlow"),Is.EqualTo(won ? 1 : 0));
                Assert.That(views.Count(t=>t.name=="EmptyCup"),Is.EqualTo(won ? 0 : 1));
                Hit(Find("EventContinue"));
                if (won) { prizes++; Capture("WinningCup37"); }
            }
            Assert.That(prizes,Is.EqualTo(1));
        }

        private PointerEventData Hit(SiegeButton button,bool requireRaycast=true)
        {
            var pointer=new PointerEventData(EventSystem.current)
            {
                pointerId=Touch ? 1 : -1, button=PointerEventData.InputButton.Left, eligibleForClick=true,
                position=RectTransformUtility.WorldToScreenPoint(null,button.transform.position)
            };
            pointer.pressPosition=pointer.position;
            // The opening guard is tested before Unity registers canvas depth. Later presses must hit the rendered button.
            if (!requireRaycast) return pointer;
            var hits=new List<RaycastResult>();
            _canvas.GetComponent<GraphicRaycaster>().Raycast(pointer,hits);
            if (hits.Count>0 || SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
            {
                Assert.That(hits,Is.Not.Empty,$"{button.name} at {pointer.position}, depth={button.GetComponent<Image>().depth}");
                pointer.pointerPressRaycast=pointer.pointerCurrentRaycast=hits[0];
                Assert.That(hits[0].gameObject.GetComponentInParent<Button>(),Is.SameAs(button),button.name);
            }
            return pointer;
        }

        private void Tap(SiegeButton button,bool requireRaycast=true)
        {
            Canvas.ForceUpdateCanvases();
            var p=Hit(button,requireRaycast);
            button.OnPointerDown(p);
            button.OnPointerUp(p);
            button.OnPointerClick(p);
        }

        private RectTransform CheckPage(int id)
        {
            Canvas.ForceUpdateCanvases();
            var page=_canvas.GetComponentsInChildren<RectTransform>().Single(p=>p.name=="AdventureEvent");
            Assert.That(Find("Card0"),Is.Null);
            Assert.That(Find("한 번에 공개"),Is.Null);
            foreach (var label in page.GetComponentsInChildren<TMP_Text>())
            {
                label.ForceMeshUpdate();
                string message=$"event {id}, {label.name}  {label.text}";
                Assert.That(label.isTextOverflowing || label.isTextTruncated,Is.False,message);
                Assert.That(label.textBounds.size.x,Is.LessThanOrEqualTo(label.rectTransform.rect.width+4),message);
                Assert.That(label.textBounds.size.y,Is.LessThanOrEqualTo(label.rectTransform.rect.height+4),message);
            }
            return page;
        }

        [UnityTest]
        public IEnumerator EveryVisitorHasReadableOptionsAndAnUnobstructedResult()
        {
            var cast=new HashSet<string>();
            for (int id=0;id<22;id++)
            {
                var run=Encounter(id);
                Show(run);
                // Graphics created by Redraw have depth -1 until the first canvas render.
                yield return null;
                var page=CheckPage(id);
                cast.Add(page.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="VisitorName").text);
                Assert.That(page.GetComponentsInChildren<SiegeButton>().Count(b=>b.name.StartsWith("EventChoice")),
                    Is.EqualTo(run.EventChoices));
                var exit=Find("EventChoice"+(run.EventChoices-1));
                Assert.That(exit.GetComponentInChildren<TMP_Text>().text,Is.EqualTo("지나가기"));
                Assert.That(exit.IsInteractable(),Is.True);
                if (id is 1 or 2 or 20)
                {
                    Assert.That(run.EventChoices,Is.EqualTo(4));
                    Assert.That(exit.transform.parent,Is.SameAs(page));
                    var card=(RectTransform)page.Find("EventOffer1");
                    var pass=(RectTransform)exit.transform;
                    Assert.That(pass.anchoredPosition.y+pass.rect.height/2,
                        Is.LessThan(card.anchoredPosition.y-card.rect.height/2),"exit overlaps selection");
                }
                for (int i=0;i<run.EventChoices;i++)
                {
                    var button=Find("EventChoice"+i);
                    Assert.That(button.IsInteractable(),Is.EqualTo(run.CanResolveEvent(i)),id+"/"+i);
                    Hit(button);
                }
                if (id is 1 or 2 or 10 or 20) Capture("Choice"+id);
                int selected=Enumerable.Range(0,run.EventChoices-1).First(run.CanResolveEvent);
                if (id==20) selected=1;
                Find("EventChoice"+selected).onClick.Invoke();
                Assert.That(run.HasPendingEvent,Is.False,"resolve "+id);
                yield return null;
                CheckPage(id);
                Assert.That(Find("EventChoice0"),Is.Null);
                Hit(Find("EventContinue"));
                if (id==20)
                {
                    yield return new WaitForSecondsRealtime(.6f);
                    Capture("Cups");
                }
                // The last action skips every encounter without a result modal or a new charge.
                run=Encounter(id);
                Show(run);
                int before=run.Mana;
                int owned=run.Relics.Count;
                Find("EventChoice"+(run.EventChoices-1)).onClick.Invoke();
                Assert.That(run.HasPendingEvent,Is.False);
                Assert.That(run.Mana,Is.EqualTo(before));
                Assert.That(run.Relics.Count,Is.EqualTo(owned));
                Assert.That(Find("EventContinue"),Is.Null);
                Assert.That(Find("Card0"),Is.Not.Null);
                Assert.That(run.Cards,Is.All.Null);
                yield return null;
            }
            Assert.That(cast.Count,Is.EqualTo(5));
        }

        [Test]
        public void AFullBagOffersAChanceAtManaAndAPaidGambleCanBeSkippedAtZero()
        {
            var full=Encounter(2);
            var slots=(SiegePotion[])typeof(SiegeRun).GetField("_potions",Private).GetValue(full);
            slots[1]=SiegePotion.Heal;
            slots[2]=SiegePotion.Joker;
            Show(full);
            Assert.That(full.EventChoices,Is.EqualTo(2));
            Assert.That(Find("EventChoice1").IsInteractable(),Is.True);
            int before=full.Mana;
            Find("EventChoice0").onClick.Invoke();
            Assert.That(full.Mana>before,Is.EqualTo(full.EventPositive));
            Assert.That(full.PotionAt(2),Is.EqualTo(SiegePotion.Joker));

            var empty=Encounter(13);
            typeof(SiegeRun).GetProperty("Mana").SetValue(empty,0);
            Show(empty);
            CheckPage(13);
            Assert.That(Find("EventChoice0").IsInteractable(),Is.False);
            Find("EventChoice0").onClick.Invoke();
            Assert.That(empty.HasPendingEvent,Is.True);
            Assert.That(Find("EventChoice1").IsInteractable(),Is.True);
            Find("EventChoice1").onClick.Invoke();
            Assert.That(empty.HasPendingEvent,Is.False);
            Assert.That(empty.Mana,Is.Zero);
            Assert.That(Find("EventContinue"),Is.Null);
            Assert.That(Find("Card0"),Is.Not.Null);
        }

        [Test]
        public void CardGiftsShowTheActualRollAndNeverPromiseARewardOnAMiss()
        {
            bool hit=false,miss=false;
            for (int seed=1;seed<=40 && (!hit || !miss);seed++)
            {
                var run=Encounter(2,seed);
                Show(run);
                var offered=run.EventCard(1);
                Assert.That(SiegeRun.IsSpecial(offered),Is.True);
                Find("EventChoice1").onClick.Invoke();
                var page=CheckPage(2);
                var labels=page.GetComponentsInChildren<TMP_Text>();
                Assert.That(labels.Any(t=>t.name=="NoPrize"),Is.EqualTo(!run.EventPositive));
                Assert.That(labels.Any(t=>t.name=="EventRewardDescription"),Is.EqualTo(run.EventPositive));
                Assert.That(run.PotionAt(1),Is.EqualTo(run.EventPositive ? offered : SiegePotion.None));
                hit|=run.EventPositive;
                miss|=!run.EventPositive;
            }
            Assert.That(hit && miss,Is.True);
        }

        [UnityTest]
        public IEnumerator AnActualCheckpointAndSettingsCannotRepeatTheGiftOrRevealCardsEarly()
        {
            SiegeRun run=null;
            for (int seed=1;seed<=48;seed++)
            {
                var next=SiegeRun.CreateForProfile(seed,_json,null,null,difficulty:0).EnableAdventures();
                next.Choose(next.Offer[0]);
                for (int wave=1;wave<next.EventWave(0);wave++)
                {
                    if (next.IsMarket) next.Choose(-1);
                    next.Reveal(-1);
                    next.Fight();
                    next.Tick(120);
                    if (next.Wave==wave) break;
                }
                if (!next.HasPendingEvent) continue;
                run=next;
                break;
            }
            Assert.That(run,Is.Not.Null);
            int id=run.PendingEvent;
            var checkpoint=run.CaptureProgress();
            Assert.That(SiegeRun.TryRestoreProgress(_json,checkpoint,out run),Is.True);
            Show(run);
            Assert.That(run.PendingEvent,Is.EqualTo(id));
            int choice=Enumerable.Range(0,run.EventChoices-1).First(run.CanResolveEvent);
            string name="EventChoice"+choice;
            Tap(Find(name),requireRaycast:false);
            Assert.That(run.HasPendingEvent,Is.True,"Old pointer must not pass through the new page.");
            Call("OpenSettings");
            Assert.That(Find(name),Is.Null);
            Call("CloseSettings");
            Assert.That(run.CaptureProgress(),Is.EqualTo(checkpoint));
            var button=Find(name);
            yield return new WaitForSecondsRealtime(.32f);
            Tap(button);
            Assert.That(run.HasPendingEvent,Is.False);
            var after=run.CaptureProgress();
            button.onClick.Invoke();
            Assert.That(run.CaptureProgress(),Is.EqualTo(after));
            Tap(Find("EventContinue"),requireRaycast:false);
            Assert.That(Find("EventContinue"),Is.Not.Null);
            Call("OpenSettings");
            Call("CloseSettings");
            yield return new WaitForSecondsRealtime(.32f);
            Tap(Find("EventContinue"));
            Assert.That(Find("EventContinue"),Is.Null);
            Assert.That(Find("Card0"),Is.Not.Null);
            Assert.That(run.Cards,Is.All.Null);
            Assert.That(SiegeRun.TryRestoreProgress(_json,run.CaptureProgress(),out var loaded),Is.True);
            Assert.That(loaded.HasPendingEvent,Is.False);
            Assert.That(loaded.CaptureProgress(),Is.EqualTo(after));
        }

        private void Capture(string stage)
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            int w=Touch ? 800 : 1920,h=Touch ? 360 : 1080;
            var camera=new GameObject("Encounter capture").AddComponent<Camera>();
            camera.enabled=false;
            var target=RenderTexture.GetTemporary(w,h,24);
            var previous=RenderTexture.active;
            var mode=_canvas.renderMode;
            var oldCamera=_canvas.worldCamera;
            float distance=_canvas.planeDistance;
            Texture2D frame=null;
            try
            {
                camera.orthographic=true;
                camera.orthographicSize=h/2f;
                camera.aspect=(float)w/h;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=Color.black;
                camera.targetTexture=target;
                _canvas.renderMode=RenderMode.ScreenSpaceCamera;
                _canvas.worldCamera=camera;
                _canvas.planeDistance=1;
                Call("FitViewport",new Rect(0,0,w,h),new Vector2(w,h));
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                frame=new Texture2D(w,h,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,w,h),0,0);
                frame.Apply();
                string stem=Touch ? "TouchAdventure-" : "Adventure-";
                File.WriteAllBytes(Path.Combine(UnityEngine.Application.dataPath,"../Logs",stem+stage+".png"),frame.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=null;
                _canvas.renderMode=mode;
                _canvas.worldCamera=oldCamera;
                _canvas.planeDistance=distance;
                RenderTexture.active=previous;
                if (frame) Object.Destroy(frame);
                Object.Destroy(camera.gameObject);
                RenderTexture.ReleaseTemporary(target);
                Call("Fit");
                Canvas.ForceUpdateCanvases();
            }
        }
    }
}
