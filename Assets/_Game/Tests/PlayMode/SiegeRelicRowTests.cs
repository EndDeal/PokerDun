using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeRelicRowTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;

        private static Rect Bounds(RectTransform transform)
        {
            var corners=new Vector3[4];
            transform.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x,corners[0].y,corners[2].x,corners[2].y);
        }

        private static void CheckLine(Image[] icons,int count)
        {
            Assert.That(icons.Length,Is.EqualTo(count));
            var first=Bounds(icons[0].rectTransform);
            float pitch=icons.Length>1 ? Bounds(icons[1].rectTransform).center.x-first.center.x : 0;
            for (int index=0;index<icons.Length;index++)
            {
                Image icon=icons[index];
                Assert.That(icon.sprite && icon.raycastTarget && icon.GetComponent<SiegePointer>(),Is.True,icon.name);
                var rect=Bounds(icon.rectTransform);
                Assert.That(rect.center.y,Is.EqualTo(first.center.y).Within(.1f),icon.name);
                Assert.That(rect.center.x,Is.EqualTo(first.center.x+pitch*index).Within(.1f),icon.name);
                if (index>0) Assert.That(pitch,Is.GreaterThan(rect.width),icon.name);
            }
        }

        [UnityTest]
        public IEnumerator InventoryAndSettlementKeepOneRowAcrossViewportChanges()
        {
            if (!UnityEngine.Application.isBatchMode)
                Assert.Ignore("Use batch mode to isolate the player's history.");
            var host=new GameObject("Relic row test");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            try
            {
                var screen=host.AddComponent<SiegeScreen>();
                void Set(string field,object value)=>typeof(SiegeScreen).GetField(field,Private).SetValue(screen,value);
                void Invoke(string method,params object[] args)=>typeof(SiegeScreen).GetMethod(method,Private).Invoke(screen,args);
                bool touch=UnityEngine.Application.isMobilePlatform ||
                    System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
                Set("_desktop",!touch);
                Set("_coach",false);
                yield return null;
                var canvas=host.GetComponentInChildren<Canvas>();
                var json=Resources.Load<TextAsset>("SiegeBalance").text;
                // Include three extra event rewards without moving the round header.
                foreach (int count in new[] { 1,8,9,15,16,17,18 })
                {
                    var run=SiegeRun.Create(26,json);
                    run.Choose(run.Offer[0]);
                    var relics=(List<int>)typeof(SiegeRun).GetField("_relics",Private).GetValue(run);
                    relics.Clear();
                    relics.AddRange(Enumerable.Range(0,count));
                    Set("_run",run);
                    Invoke("Redraw");
                    var controls=canvas.transform.Find("SafeArea/Controls");
                    var strip=controls.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="RelicStrip");
                    var icons=strip.GetComponentsInChildren<Image>().Where(i=>i.transform.parent==strip &&
                        i.name.StartsWith("Relics/")).ToArray();
                    var track=strip.Find("WaveTrack");
                    var bar=controls.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="StatusCrests");
                    var targets=track.GetComponentsInChildren<Image>().Concat(bar.GetComponentsInChildren<Image>())
                        .Where(i=>i.raycastTarget).ToArray();
                    Assert.That(targets.Length,Is.GreaterThan(10));
                    foreach (var size in new[] { new Vector2(1280,720), new Vector2(2400,1080), new Vector2(640,360) })
                    {
                        Invoke("FitViewport",new Rect(Vector2.zero,size),size);
                        Canvas.ForceUpdateCanvases();
                        CheckLine(icons,count);
                        Assert.That(Bounds((RectTransform)track).center.x,Is.EqualTo(Bounds(bar).center.x).Within(.1f));
                        Assert.That(track.GetComponentsInChildren<Image>().Count(i=>i.raycastTarget),Is.EqualTo(10));
                        for (int index=0;index<icons.Length;index++)
                        {
                            var icon=icons[index];
                            Assert.That(icon.rectTransform.sizeDelta,Is.EqualTo(new Vector2(52,52)));
                            Assert.That(icon.rectTransform.anchoredPosition,Is.EqualTo(new Vector2(40+60*index,-26)));
                            var bounds=Bounds(icon.rectTransform);
                            Assert.That(bounds.xMax,Is.LessThan(Bounds(strip).xMax));
                            foreach (var target in targets)
                                Assert.That(bounds.Overlaps(Bounds(target.rectTransform)),Is.False,
                                    icon.name+" overlaps "+target.name+" at "+size);
                        }
                    }
                    typeof(SiegeRun).GetProperty(nameof(SiegeRun.Phase)).SetValue(run,"lost");
                    Invoke("Redraw");
                    Canvas.ForceUpdateCanvases();
                    var result=canvas.GetComponentsInChildren<Image>().Where(i=>i.name.StartsWith("ResultRelic")).ToArray();
                    CheckLine(result,count);
                    var panel=Bounds((RectTransform)result[0].transform.parent);
                    Assert.That(Bounds(result[0].rectTransform).xMin,Is.GreaterThan(panel.xMin));
                    Assert.That(Bounds(result.Last().rectTransform).xMax,Is.LessThan(panel.xMax));
                }
            }
            finally { Object.Destroy(host); }
        }
    }
}
