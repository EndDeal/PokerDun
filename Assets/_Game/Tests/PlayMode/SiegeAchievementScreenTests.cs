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
    public sealed class SiegeAchievementScreenTests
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

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_host) Object.Destroy(_host);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PagesTrackDiscoveryAndOpenTheActualLockedRelicWithoutGrantingIt()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Requires a non-persistent profile.");
            _host=new GameObject("Achievement book");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen=_host.AddComponent<SiegeScreen>();
            typeof(SiegeScreen).GetField("_desktop",Private).SetValue(_screen,!Touch);
            var book=(SiegeCodex)typeof(SiegeScreen).GetField("_codex",Private).GetValue(_screen);
            _canvas=_host.GetComponentInChildren<Canvas>();
            Invoke("Fit");
            Invoke("Redraw");
            yield return null;
            yield return Press("도감");
            yield return Press("업적");
            Assert.That(Text("Collection3"),Does.Contain("0 / 16"));
            Assert.That(Text("NextGoal"),Does.Contain("0 / 3"));
            Assert.That(Find("NextRelic48"),Is.Not.Null);
            for (int i=0;i<10;i++) book.DiscoverUnit("h"+i);
            book.DiscoverUnit("king");
            for (int i=0;i<17;i++) book.DiscoverRelic(i);
            book.AddTraits(0,30);
            book.AddTraits(1,4);
            book.CompleteDifficulty(0);
            yield return Press("업적");
            Assert.That(Text("Collection0"),Is.EqualTo("10 / 40"));
            Assert.That(Text("Collection1"),Is.EqualTo("1 / 9"));
            Assert.That(Text("Collection2"),Is.EqualTo("17 / 60"));
            Assert.That(Text("Collection3"),Does.Contain("3 / 16").And.Contain("18%"));
            yield return Press("몬스터");
            Assert.That(Text("Collection0"),Does.Contain("25%"));
            Assert.That(Text("Collection3"),Is.EqualTo("3 / 16"));
            yield return Press("침입자");
            Assert.That(Text("Collection1"),Does.Contain("11%"));
            yield return Press("유물");
            Assert.That(Text("Collection2"),Does.Contain("28%"));
            yield return Press("업적");
            Assert.That(Text("NextGoal"),Does.Contain("17 / 18"));
            Assert.That(Find("NextRelic54"),Is.Not.Null);
            Assert.That(Find("NextRelic59"),Is.Not.Null);
            Assert.That(Text("Status0"),Is.EqualTo("달성"));
            Assert.That(Text("TraitGoal0"),Is.EqualTo("해금 완료"));
            Assert.That(Text("TraitGoal1"),Is.EqualTo("4 / 5"));
            yield return Capture("Discoveries");
            yield return Press("다음 쪽");
            Assert.That(Text("Progress4"),Is.EqualTo("30 / 30"));
            Assert.That(Text("Progress5"),Is.EqualTo("4 / 5"));
            yield return Press("전투");
            Assert.That(Text("Progress8"),Is.EqualTo("1 / 3"));
            Assert.That(Text("Status9"),Is.EqualTo("달성"));
            Assert.That(Text("Status11"),Is.EqualTo("진행 중"));
            Assert.That(Find("다음 쪽").IsInteractable(),Is.True);
            yield return Capture("Battle");
            yield return Press("다음 쪽");
            Assert.That(Text("Progress12"),Is.EqualTo("0 / 10"));
            Assert.That(Text("Progress13"),Is.EqualTo("0 / 20"));
            Assert.That(Text("Progress14"),Is.EqualTo("0 / 30"));
            Assert.That(Text("Progress15"),Is.EqualTo("0 / 1"));
            Assert.That(Find("다음 쪽").IsInteractable(),Is.False);
            yield return Capture("Feats");
            yield return Press("이전 쪽");
            yield return Press("NextRelic59");
            Assert.That(Find("Entry59"),Is.Not.Null);
            var detail=_canvas.transform.Find("SafeArea/Overlay/Codex/CodexDetail");
            Assert.That(detail.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains("17 / 18")),Is.True);
            yield return Press("업적");
            yield return Press("TraitRelic45");
            Assert.That(Find("Entry45"),Is.Not.Null);
            Assert.That(_canvas.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains("4 / 5")),Is.True);
            book.DiscoverRelic(17);
            yield return Press("업적");
            Assert.That(Find("NextRelic54"),Is.Null);
            Assert.That(Find("NextRelic59"),Is.Null);
            Assert.That(Text("NextGoal"),Does.Contain("18 / 21"));
            Assert.That(book.DiscoveredRelics,Is.EqualTo(18));
            Assert.That(book.KnowsRelic(59) || book.KnowsRelic(45),Is.False);
            yield return Press("도감 닫기");
            Assert.That(Find("도감"),Is.Not.Null);
            Assert.That(typeof(SiegeScreen).GetField("_run",Private).GetValue(_screen),Is.Null);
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
                    camera=new GameObject("Achievement capture").AddComponent<Camera>();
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
                var lastRow=(RectTransform)Find("TraitRelic47").transform;
                var note=_canvas.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="RelicGoalHint").rectTransform;
                Assert.That(note.parent,Is.SameAs(lastRow.parent));
                float gap=(lastRow.anchoredPosition.y+lastRow.rect.yMin)-(note.anchoredPosition.y+note.rect.yMax);
                Assert.That(gap,Is.GreaterThanOrEqualTo(16f),"Last trait row covers the unlock note");
                var silhouettes=note.parent.GetComponentsInChildren<Image>().Where(i=>i.name=="GoalSilhouette").ToArray();
                Assert.That(silhouettes.Length,Is.EqualTo(6));
                Assert.That(silhouettes.All(i=>!i.raycastTarget && i.color.grayscale>.6f &&
                    !i.transform.parent.GetComponent<Mask>().showMaskGraphic),Is.True);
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
                    string name=(Touch ? "TouchAchievements-" : "Achievements-")+stage+".png";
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
