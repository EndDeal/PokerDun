using System.Collections;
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
    public sealed class SiegeShareTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static bool Touch => UnityEngine.Application.isMobilePlatform ||
            System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private GameObject _host;
        private SiegeScreen _screen;
        private Canvas _canvas;
        private static string Log(string stage) => Path.Combine(UnityEngine.Application.dataPath,"../Logs",
            (Touch ? "TouchShare-" : "Share-")+stage+".png");
        private void Set(string key,object value) => typeof(SiegeScreen).GetField(key,Private).SetValue(_screen,value);
        private T Read<T>(string key) => (T)typeof(SiegeScreen).GetField(key,Private).GetValue(_screen);
        private void Show(string name,params object[] args) =>
            typeof(SiegeScreen).GetMethod(name,Private).Invoke(_screen,args);
        private Button Find(string name) =>
            _canvas.GetComponentsInChildren<Button>().SingleOrDefault(b=>b.name==name);
        private void Press(string name)
        {
            var button=Find(name);
            Assert.That(button && button.IsInteractable(),Is.True,name);
            button.onClick.Invoke();
        }

        [SetUp]
        public void Start()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Keep player saves and system services untouched.");
            _host=new GameObject("Result image fixture");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen=_host.AddComponent<SiegeScreen>();
            _canvas=_host.GetComponentInChildren<Canvas>();
            Set("_desktop",!Touch);
            Set("_coach",false);
            Set("_sound",false);
            Set("_music",false);
            Show("Fit");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_host) Object.Destroy(_host);
            yield return null;
        }

        private SiegeRecord Finish(bool win)
        {
            string json=Resources.Load<TextAsset>("SiegeBalance").text;
            var run=SiegeRun.CreateForProfile(678,json,null,null,difficulty:win ? 12 : 0);
            if (win) run.EnableAdventures().EnableVeterans();
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            Set("_run",run);
            Show("Redraw");
            if (win)
            {
                var spawn=typeof(SiegeRun).GetMethod("Spawn",Private);
                var mvp=(SiegeUnit)spawn.Invoke(run,new object[]{"c7",-1});
                var survivor=(SiegeUnit)spawn.Invoke(run,new object[]{"s9",-1});
                typeof(SiegeUnit).GetField("Dealt",Private).SetValue(mvp,72018);
                typeof(SiegeUnit).GetField("Taken",Private).SetValue(mvp,1100);
                typeof(SiegeUnit).GetProperty("BestSurvival").SetValue(survivor,48);
                typeof(SiegeRun).GetProperty("BestHandRank").SetValue(run,8);
            }
            typeof(SiegeRun).GetProperty("Wave").SetValue(run,win ? 50 : 1);
            typeof(SiegeRun).GetProperty("Phase").SetValue(run,win ? "won" : "lost");
            Show("Redraw");
            return Read<SiegeHistory>("_history").Records.Single();
        }

        private void CheckCard(SiegeRecord record)
        {
            var card=(RectTransform)new GameObject("Record contents",typeof(RectTransform)).transform;
            card.SetParent(_canvas.transform,false);
            card.sizeDelta=new Vector2(1280,720);
            try
            {
                Show("DrawShareCard",card,record);
                Canvas.ForceUpdateCanvases();
                Assert.That(card.GetComponentsInChildren<Button>(),Is.Empty);
                Assert.That(card.GetComponentsInChildren<Graphic>().Any(g=>g.raycastTarget),Is.False);
                var labels=card.GetComponentsInChildren<TMP_Text>();
                foreach (var label in labels)
                {
                    label.ForceMeshUpdate();
                    Assert.That(label.isTextTruncated || label.isTextOverflowing,Is.False,label.text);
                }
                string[] expected={"POKER DUNGEON",record.Won ? "승리" : "패배",
                    record.Won ? "지옥 10     50라운드" : "쉬움     1라운드",
                    "소환",record.Fighters.Length+"마리","유물",record.Relics.Length+"개"};
                // Allow only these strings. Never include time, seeds, profile paths, IDs or enemy names.
                var details=record.Won
                    ? new[]{"MVP","언데드 드래곤","1라운드 소환",$"기여도 {73118:N0}","공격 1위",$"준 피해 {72018:N0}",
                        "탱킹 1위",$"피격 + 방어 {1100:N0}","최장 생존","심연의 군주","1라운드 소환",
                        "48라운드 연속 생존","최고 족보","스트레이트 플러시"}
                    : System.Array.Empty<string>();
                CollectionAssert.AreEquivalent(expected.Concat(details),labels.Select(t=>t.text));
            }
            finally { card.gameObject.SetActive(false); Object.Destroy(card.gameObject); }
        }

        [UnityTest]
        public IEnumerator VictoryCardIsIndependentOfScreenAndOpeningItCannotSendOrSave()
        {
            var record=Finish(true);
            CheckCard(record);
            var previous=RenderTexture.active;
            Press("결과 공유");
            Assert.That(RenderTexture.active,Is.SameAs(previous));
            Assert.That(Find("다시 도전"),Is.Null);
            Assert.That(Find("닫기"),Is.Not.Null);
            if (SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
            {
                var image=Read<Texture2D>("_shareImage");
                CheckPng(image,"Win");
                var preview=_canvas.GetComponentsInChildren<RawImage>().Single(t=>t.name=="SharePreview");
                Assert.That(preview.texture,Is.SameAs(image));
                CapturePreview();
                Press("그림 저장");
                Press(Touch ? "공유" : "그림 복사");
                Show("Redraw");
                Assert.That(Read<Texture2D>("_shareImage"),Is.SameAs(image));
                Assert.That(Read<string>("_shareLocation"),Is.Null);
                if (!Touch) Assert.That(Find("저장 위치").IsInteractable(),Is.False);
            }
            var texture=Read<Texture2D>("_shareImage");
            Press("닫기");
            yield return null;
            Assert.That(texture==null,Is.True);
            Assert.That(Read<SiegeRecord>("_shareRecord"),Is.Null);
            Assert.That(Read<SiegeHistory>("_history").Records.Single(),Is.SameAs(record));
            Assert.That(Find("다시 도전"),Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator DefeatCardOmitsUnknownStatsAndBackingOutNeverDuplicatesTheRecord()
        {
            var record=Finish(false);
            CheckCard(record);
            Press("결과 공유");
            if (SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
                CheckPng(Read<Texture2D>("_shareImage"),"Loss");
            Show("CloseShare");
            Show("CloseShare");
            yield return null;
            Assert.That(Find("결과 공유").IsInteractable(),Is.True);
            Assert.That(Read<SiegeHistory>("_history").Records.Single(),Is.SameAs(record));
            Assert.That(Read<string>("_shareLocation"),Is.Null);
        }

        [Test]
        public void ClipboardBitmapIsBottomUpBgrWithPaddedRowsWithoutOpeningTheClipboard()
        {
            var image=new Texture2D(1,2,TextureFormat.RGB24,false);
            try
            {
                image.LoadRawTextureData(new byte[]{1,2,3,4,5,6});
                var helper=typeof(SiegeScreen).Assembly.GetType("PokerDungeon.Presentation.Siege.SiegeResultImage");
                var method=helper.GetMethod("Bitmap",BindingFlags.Static|BindingFlags.NonPublic);
                byte[] bytes=(byte[])method.Invoke(null,new object[]{image});
                Assert.That(System.BitConverter.ToInt32(bytes,0),Is.EqualTo(40));
                Assert.That(System.BitConverter.ToInt32(bytes,8),Is.EqualTo(2));
                CollectionAssert.AreEqual(new byte[]{3,2,1,0,6,5,4,0},bytes.Skip(40));
            }
            finally { Object.Destroy(image); }
        }

        private static void CheckPng(Texture2D image,string stage)
        {
            Assert.That(image,Is.Not.Null);
            Assert.That(image.width,Is.EqualTo(1280));
            Assert.That(image.height,Is.EqualTo(720));
            Assert.That(image.format,Is.EqualTo(TextureFormat.RGB24));
            var raw=image.GetRawTextureData();
            Assert.That(raw.Count(x=>x>175),Is.GreaterThan(10000),"Blank result card");
            byte[] encoded=image.EncodeToPNG();
            CollectionAssert.AreEqual(new byte[]{137,80,78,71,13,10,26,10},encoded.Take(8));
            File.WriteAllBytes(Log(stage),encoded);
        }

        private void CapturePreview()
        {
            int w=Touch ? 800 : 1920,h=Touch ? 360 : 1080,inset=Touch ? 32 : 0;
            var active=RenderTexture.active;
            var camera=new GameObject("Result preview capture").AddComponent<Camera>();
            var target=RenderTexture.GetTemporary(w,h,24);
            var frame=new Texture2D(w,h,TextureFormat.RGB24,false);
            var distance=_canvas.planeDistance;
            try
            {
                camera.enabled=false;
                camera.orthographic=true;
                camera.orthographicSize=h*.5f;
                camera.targetTexture=target;
                _canvas.renderMode=RenderMode.ScreenSpaceCamera;
                _canvas.worldCamera=camera;
                _canvas.planeDistance=1;
                Show("FitViewport",new Rect(inset,0,w-2*inset,h),new Vector2(w,h));
                Canvas.ForceUpdateCanvases();
                var panel=_canvas.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="ResultShare");
                var corners=new Vector3[4];
                panel.GetWorldCorners(corners);
                foreach (var point in corners)
                {
                    var p=RectTransformUtility.WorldToScreenPoint(camera,point);
                    Assert.That(p.x,Is.InRange(inset-1f,w-inset+1f));
                    Assert.That(p.y,Is.InRange(-1f,h+1f));
                }
                foreach (var label in panel.GetComponentsInChildren<TMP_Text>())
                {
                    label.ForceMeshUpdate();
                    Assert.That(label.isTextTruncated || label.isTextOverflowing,Is.False,label.text);
                }
                camera.Render();
                RenderTexture.active=target;
                frame.ReadPixels(new Rect(0,0,w,h),0,0);
                frame.Apply();
                File.WriteAllBytes(Log("Preview"),frame.EncodeToPNG());
            }
            finally
            {
                _canvas.renderMode=RenderMode.ScreenSpaceOverlay;
                _canvas.worldCamera=null;
                _canvas.planeDistance=distance;
                camera.targetTexture=null;
                RenderTexture.active=active;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(frame);
                Object.Destroy(camera.gameObject);
                Show("Fit");
            }
        }
    }
}
