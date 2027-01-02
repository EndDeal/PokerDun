using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeCelebrationTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private SiegeScreen _screen;
        private bool _touch;
        private T Read<T>(string name) => (T)typeof(SiegeScreen).GetField(name,Private).GetValue(_screen);
        private void Set(string name,object value) => typeof(SiegeScreen).GetField(name,Private).SetValue(_screen,value);
        private object Call(string name,params object[] args) => typeof(SiegeScreen).GetMethod(name,Private).Invoke(_screen,args);
        private string[] Cues() => Read<AudioSource[]>("_voices").Where(v=>v.clip).Select(v=>v.clip.name).ToArray();

        [SetUp]
        public void SetUp()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Isolate local saves and audio.");
            Assert.That(AudioListener.volume,Is.Zero);
            var host=new GameObject("Siege v28 celebrations");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            _screen=host.AddComponent<SiegeScreen>();
            _touch=UnityEngine.Application.isMobilePlatform || System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
            Set("_desktop",!_touch);
            Set("_coach",false);
            Call("Fit");
        }

        [TearDown]
        public void Cleanup()
        {
            if (_screen) Object.DestroyImmediate(_screen.gameObject);
        }

        private SiegeRun Opening()
        {
            var run=SiegeRun.Create(5,Read<string>("_json"));
            Assert.That(run.Offer,Does.Contain(13));
            Set("_run",run);
            return run;
        }

        [TestCase("7s 7h 7d 2s 2h",6)]
        [TestCase("7s 7c 7d 7h Ah",7)]
        [TestCase("5h 6h 7h 8h 9h",8)]
        [TestCase("Tc Jc Qc Kc Ac",9)]
        public void OnlyTheDealtRankGetsAnArrivalCrest(string cards,int rank)
        {
            var run=Opening();
            run.Choose(13);
            typeof(SiegeRun).GetField("_hand",Private).SetValue(run,cards.Split(' '));
            Call("Redraw");
            Call("Reveal",-1);
            Assert.That(run.Rank,Is.EqualTo(rank));
            foreach (float t in new[]{.40f,.73f,1.06f})
            {
                Set("_arrivalStart",Time.unscaledTime-t);
                Call("AdvanceSummon");
            }
            Assert.That(Cues().Count(c=>c=="Crown"),Is.EqualTo(rank==9 ? 1 : 0));
            Call("DismissResult");
            Set("_summonAt",Time.unscaledTime-.64f);
            Call("AdvanceSummon");
            var crest=Read<RectTransform>("_arrivalCrest");
            if (rank==6) { Assert.That(crest,Is.Null); return; }
            Assert.That(crest.name,Is.EqualTo(rank==9 ? "RoyalCrest" : "HandCrest"+rank));
            Assert.That(crest.GetComponentsInChildren<Graphic>().Any(g=>g.raycastTarget),Is.False);
            Assert.That(crest.Cast<Transform>().Count(t=>t.name.StartsWith("Relics/Suit")),Is.EqualTo(rank==7 ? 4 : 5));
            Assert.That(crest.Find("CrownInlay")!=null,Is.EqualTo(rank==9));
            Assert.That(Read<RectTransform>("_announcement").gameObject.activeSelf,Is.False);
            Capture("Arrival-"+rank);
            Call("Redraw");
            Assert.That(Read<RectTransform>("_arrivalCrest"),Is.Null);
            Assert.That(crest.gameObject.activeInHierarchy,Is.False);
            Assert.That(run.Phase,Is.EqualTo("prepare"));
        }

        [TestCase(2,"Set2")]
        [TestCase(3,"Relic")]
        [TestCase(4,"Set4")]
        [TestCase(6,"Crown")]
        [TestCase(7,"Relic")]
        public void OnlyNewTiersSoundAndTheHighestWins(int count,string sound)
        {
            var run=Opening();
            var relics=(List<int>)typeof(SiegeRun).GetField("_relics",Private).GetValue(run);
            relics.AddRange(new[]{1,20,24,25,28,37}.Take(count-1));
            if (count==6) relics.Add(2); // also reaches black moon 2
            Call("ChooseOffer",13);
            Call("LateUpdate");
            Assert.That(Cues(),Is.EqualTo(new[]{sound}));
            var rail=Read<RectTransform>("_synergyRail");
            var marks=rail.GetComponentsInChildren<CanvasGroup>().Where(g=>g.name.StartsWith("SetAchieved")).ToArray();
            Assert.That(marks.Length,Is.EqualTo(count==6 ? 2 : count==3 || count==7 ? 0 : 1));
            foreach (var mark in marks)
            {
                Assert.That(mark.blocksRaycasts,Is.False);
                Assert.That(mark.GetComponentsInChildren<Graphic>().Any(g=>g.raycastTarget),Is.False);
                mark.alpha=1; // sample the plateau without depending on the test machine's frame rate
            }
            if (marks.Length>0) Capture("Sets-"+count);
            foreach (var voice in Read<AudioSource[]>("_voices")) { voice.Stop(); voice.clip=null; }
            Call("Redraw");
            Call("LateUpdate");
            Assert.That(Cues(),Is.Empty);
            Assert.That(Read<RectTransform>("_synergyRail").GetComponentsInChildren<CanvasGroup>()
                .Any(g=>g.name.StartsWith("SetAchieved")),Is.False);
        }

        [Test]
        public void ShopUsesThePurchasedTagAndRespectsMutedEffects()
        {
            var run=SiegeRun.Create(26,Read<string>("_json"));
            run.Choose(run.Offer[0]);
            for (int i=1;i<5;i++) { run.Reveal(-1); run.Fight(); run.Tick(120); }
            Assert.That(run.IsMarket,Is.True);
            void Arrange(string field,params int[] ids)
            {
                var list=(List<int>)typeof(SiegeRun).GetField(field,Private).GetValue(run);
                list.Clear();
                list.AddRange(ids);
            }
            Arrange("_relics",1,20,24);
            Arrange("_offer",13,14,15);
            typeof(SiegeRun).GetProperty("Mana").SetValue(run,500);
            Set("_run",run);
            Set("_sound",false);
            Call("Redraw");
            Call("ChooseOffer",13);
            Call("LateUpdate");
            Assert.That(run.BoughtRelic,Is.True);
            Assert.That(Cues(),Is.Empty);
            var mark=Read<RectTransform>("_modal").GetComponentsInChildren<CanvasGroup>()
                .Single(g=>g.name=="SetAchieved4");
            Assert.That(mark.transform.parent.name,Is.EqualTo("SynergyTag0"));
            mark.alpha=1;
            Capture("MarketSet");
            Set("_sound",true);
            Call("Redraw");
            Call("LateUpdate");
            Assert.That(Cues(),Is.Empty);
            Assert.That(mark.gameObject.activeInHierarchy,Is.False);
        }

        private SiegeRun OpenRelicEvent(int seed)
        {
            var run=SiegeRun.Create(seed,Read<string>("_json")).EnableAdventures();
            Set("_run",run);
            Assert.That(run.Offer,Does.Contain(13));
            run.Choose(13);
            int[] Numbers(string key) => (int[])typeof(SiegeRun).GetField(key,Private).GetValue(run);
            Numbers("_eventIds")[0]=1;
            Numbers("_eventWaves")[0]=1;
            // Any of the three candidates completes the same two sets as relic 13.
            int[] pool=Numbers("_eligibleRelics");
            for (int i=0;i<pool.Length;i++) pool[i]=i==0 ? 15 : i==1 ? 35 : i==2 ? 43 : 9;
            Call("Redraw");
            return run;
        }

        [Test]
        public void EventMissNeverCelebratesThePreviewedSets()
        {
            var run=OpenRelicEvent(5);
            Assert.That(run.EventRelic(0),Is.EqualTo(35));
            Call("LateUpdate");
            Call("ChooseAdventureEvent",0);
            Assert.That(run.HasPendingEvent,Is.False);
            Assert.That(run.EventPositive,Is.False);
            Assert.That(run.EventRewardRelic,Is.EqualTo(-1));
            Assert.That(run.Relics,Is.EqualTo(new[]{13}));
            for (int pass=0;pass<2;pass++)
            {
                if (pass==1) Call("Redraw");
                Call("LateUpdate");
                Assert.That(Read<RectTransform>("_modal").GetComponentsInChildren<CanvasGroup>()
                    .Any(g=>g.name.StartsWith("SetAchieved")),Is.False);
                var cues=Cues();
                Assert.That(cues.Any(c=>c is "Set2" or "Set4" or "Crown"),Is.False);
                Assert.That(cues.Count(c=>c=="Dismiss"),Is.EqualTo(1));
            }
        }

        [Test]
        public void EventGiftDecoratesTheNewPageOnlyOnce()
        {
            var run=OpenRelicEvent(13);
            Call("ChooseAdventureEvent",0);
            Assert.That(run.EventRewardRelic,Is.EqualTo(35));
            Call("LateUpdate");
            var modal=Read<RectTransform>("_modal");
            var marks=modal.GetComponentsInChildren<CanvasGroup>().Where(g=>g.name=="SetAchieved2").ToArray();
            Assert.That(marks.Length,Is.EqualTo(2));
            Assert.That(Cues().Count(c=>c=="Set2"),Is.EqualTo(1));
            foreach (var mark in marks) mark.alpha=1;
            Capture("EventSets");
            Call("Redraw");
            Call("LateUpdate");
            Assert.That(modal.GetComponentsInChildren<CanvasGroup>().Any(g=>g.name=="SetAchieved2"),Is.False);
            Assert.That(Cues().Count(c=>c=="Set2"),Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator AStaleLoadCannotStartMusicAfterMute()
        {
            var tracks=Read<Dictionary<string,AudioSource>>("_score");
            // SetUp and the first iterator step can be a frame apart. A cached title
            // may already be playing, but no other piece should have been requested.
            var loading=Read<HashSet<string>>("_loadingPieces");
            Assert.That(tracks.Where(pair=>pair.Value.clip).Select(pair=>pair.Key).Concat(loading),
                Is.EquivalentTo(new[]{"Title"}));
            Call("SelectMusic","Lance");
            Call("ToggleMusic");
            Call("LateUpdate");
            float limit=Time.realtimeSinceStartup+20;
            while ((loading.Count>0 || tracks["Title"].isPlaying) && Time.realtimeSinceStartup<limit)
                yield return null;
            Assert.That(tracks["Lance"].clip,Is.Not.Null);
            Assert.That(tracks["Title"].clip,Is.Not.Null);
            Assert.That(Read<string>("_mixPiece"),Is.Null);
            Assert.That(Read<string>("_requestedPiece"),Is.Null);
            Assert.That(tracks.Values.Any(v=>v.isPlaying),Is.False);
            Assert.That(tracks.Values.Count(v=>v.clip),Is.EqualTo(2));
            Call("ToggleMusic");
            Assert.That(Read<string>("_mixPiece"),Is.EqualTo("Title"));
        }

        private void Capture(string stage)
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            int w=_touch ? 844 : 1600, h=_touch ? 390 : 900;
            var canvas=_screen.GetComponentInChildren<Canvas>();
            var previous=RenderTexture.active;
            var camera=new GameObject("v28 capture").AddComponent<Camera>();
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
                string directory=Path.Combine(UnityEngine.Application.dataPath,"../Logs/QA-20270101-Release28/05");
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory,(_touch ? "Touch-" : "PC-")+stage+".png"),image.EncodeToPNG());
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
            }
        }
    }
}
