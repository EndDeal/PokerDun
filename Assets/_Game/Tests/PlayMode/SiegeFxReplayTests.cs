using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PokerDungeon.Tests.PlayMode
{
    // Opt-in recording of real PlayMode frames. Kept out of the normal regression suite.
    public sealed class SiegeFxReplayTests
    {
        private string _json, _directory;
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;

        private SiegeRun SelectWave(int seed,int wave)
        {
            int openingSeed=seed switch { 0=>32, 1=>2, _=>3 };
            var run=SiegeRun.Create(seed,_json,null,openingSeed);
            run.Choose(seed switch { 0=>27, 1=>41, _=>43 });
            for (int n=1;n<=wave;n++)
            {
                Assert.That(run.Wave,Is.EqualTo(n));
                if (run.IsMarket)
                {
                    if (seed==678 && (wave==30 && n==25 || wave==50 && n==45))
                    {
                        Assert.That(run.BuyPotion(0),Is.True);
                        Assert.That(run.BuyPotion(2),Is.True);
                    }
                    run.Choose(run.RelicPrice(run.Offer[0])<=run.Mana ? run.Offer[0] : -1);
                }
                if (n==wave) return run;
                Battle(run,seed);
                run.Tick(120);
                if (run.EliteReward) run.Choose(run.Offer[0]);
            }
            throw new InvalidOperationException();
        }

        private static void Battle(SiegeRun run,int seed)
        {
            run.Reveal(-1);
            if ((seed==678 || seed==32) && (run.Wave%5!=4 || run.Mana>=run.UpgradeCost(3)+70)) run.Upgrade(3);
            run.Fight();
        }

        [UnityTest, Explicit("Records a local sequence of 800x450 PNGs. Requires a graphics device.")]
        public IEnumerator Record()
        {
            _json=Resources.Load<TextAsset>("SiegeBalance").text;
            _directory=Path.GetFullPath("Logs/SiegeReel-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(_directory);
            int previous=Time.captureFramerate;
            try
            {
                Time.captureFramerate=25;
                // Optional v37 comparison. Pin only the five drawn cards, then let
                // the game rank the hand, summon the actor and animate its landing.
                if (Environment.GetCommandLineArgs().Contains("-siegeClanClip"))
                {
                    foreach (char suit in "hcds")
                        yield return Shot(5,1,"clan-"+suit,2.04f,clan:suit);
                    if (!Environment.GetCommandLineArgs().Contains("-siegeOpeningClip"))
                    {
                        Debug.Log("[SiegeReel] "+_directory);
                        yield break;
                    }
                }
                if (Environment.GetCommandLineArgs().Contains("-siegeOpeningClip"))
                {
                    // Use local, unwrapped CaptureProgress() fixtures from the balance runner.
                    // Record the exact same board before moving, after moving and at impact.
                    foreach (int wave in new[] { 40, 20, 30 })
                    {
                        var bytes=File.ReadAllBytes($"Logs/SiegeShowcase/Opening{wave}.dat");
                        Assert.That(SiegeRun.TryRestoreProgress(_json,bytes,out var run),Is.True);
                        Assert.That(run.Wave,Is.EqualTo(wave));
                        Assert.That(run.Phase,Is.EqualTo("prepare"));
                        Assert.That(run.OpeningHpPercent,Is.Positive);
                        yield return Shot(0,wave,"opening"+wave,5.2f,replay:run);
                    }
                    yield return Shot(902,2,"royal",5.68f);
                    Debug.Log("[SiegeReel] "+_directory);
                    yield break;
                }
                if (Environment.GetCommandLineArgs().Contains("-siegeArtClip"))
                {
                    // Ordinary seeded fights bookend isolated first strikes. No player profile.
                    yield return Shot(13,1,"00-hit",3.15f,.65f);
                    foreach (string key in new[]{"h8","d8","s8","c7","s9"})
                        yield return Shot(678,1,"01-"+key,2.5f,0,key);
                    yield return Shot(678,10,"02-king",5.9f);
                    Debug.Log("[SiegeReel] "+_directory);
                    yield break;
                }
                if (Environment.GetCommandLineArgs().Contains("-siegeImpactClip"))
                {
                    yield return Shot(678,10,"01-king",6.0f);
                    yield return Shot(678,40,"02-cross",6.0f);
                    yield return Shot(13,1,"03-hit",3.0f,1.3f);
                    Debug.Log("[SiegeReel] "+_directory);
                    yield break;
                }
                if (Environment.GetCommandLineArgs().Contains("-siegeRankClip"))
                {
                    yield return Shot(2,1,"09-normal",3.12f);
                    yield return Shot(902,2,"10-royal",5.65f);
                    yield break;
                }
                if (Environment.GetCommandLineArgs().Contains("-siegeBossClip"))
                {
                    yield return Shot(678,30,"07-lance",5.15f,0);
                    yield return Shot(678,50,"08-sun",5.15f,0);
                    yield break;
                }
                yield return Shot(13,1,"00-deal",14f);
                if (Environment.GetCommandLineArgs().Contains("-siegeDealClip")) yield break;
                yield return Shot(2,1,"01-suit",6.45f);
                yield return Shot(0,2,"02-fiend",4.86f);
                yield return Shot(902,2,"03-royal",5.68f);
                yield return Shot(1,4,"04-revive",1.95f,2.72f);
                yield return Shot(13,1,"05-impact",2.57f,1.43f);
                yield return Shot(678,7,"05-towers",1.13f,0);
                var probe=SelectWave(32,20);
                Battle(probe,32);
                int ticks=0;
                while (!probe.CrownActive && probe.Phase=="battle" && ticks<2400) { probe.Tick(1/60f); ticks++; }
                Assert.That(probe.CrownActive,Is.True);
                yield return Shot(32,20,"06-crown",2.41f,Mathf.Max(0,ticks/60f-1.32f));
                Debug.Log("[SiegeReel] "+_directory);
            }
            finally { Time.captureFramerate=previous; }
        }

        private static void StageFirstStrike(SiegeRun run,string key)
        {
            ((List<SiegeUnit>)run.Units).Clear();
            var spawn=typeof(SiegeRun).GetMethod("Spawn",Private);
            void Add(string code,double x,double y)
            {
                var unit=(SiegeUnit)spawn.Invoke(run,new object[]{code,-1});
                typeof(SiegeUnit).GetProperty("PosX",Private).SetValue(unit,x);
                typeof(SiegeUnit).GetProperty("PosY",Private).SetValue(unit,y);
            }
            Add(key,key=="c7" ? 119 : key=="s9" ? 144 : 179,81);
            Add("guard",280,80);
            Add("knight",288,106);
            Add("mage",317,64);
        }

        private static void MoveOut(SiegeRun run,SiegeUnit unit)
        {
            double best=double.PositiveInfinity,bx=0,by=0;
            for (int y=10;y<=126;y+=4)
            for (int x=44;x<=240;x+=4)
            {
                double dx=unit.X-x,dy=unit.Y-y,cost=dx*dx+dy*dy;
                if (cost>=best || run.InOpeningAttack(x,y) || !run.CanPlaceUnit(unit.Id,x,y)) continue;
                best=cost;
                bx=x;
                by=y;
            }
            Assert.That(double.IsInfinity(best),Is.False);
            Assert.That(run.PlaceUnit(unit.Id,bx,by),Is.True);
        }

        private IEnumerator Shot(int seed,int wave,string name,float duration,float start=-1,
            string signature=null,SiegeRun replay=null,char clan=default)
        {
            var run=replay ?? (clan==default ? SelectWave(seed,wave) : SiegeRun.Create(seed,_json));
            if (clan!=default)
            {
                run.Choose(13);
                var hand="TJQKA".Select(rank=>rank.ToString()+clan).ToArray();
                typeof(SiegeRun).GetField("_hand",Private).SetValue(run,hand);
            }
            var risk=replay?.Units.Where(u=>u.Ally && u.Hp>0 && run.InOpeningAttack(u.X,u.Y))
                .OrderBy(u=>u.Id).ToArray();
            if (risk!=null) Assert.That(risk,Is.Not.Empty);
            int funds=run.Mana;
            if (start>=0)
            {
                Battle(run,seed);
                funds=run.Mana;
                if (signature!=null) StageFirstStrike(run,signature);
                run.Tick(start);
            }
            else if (replay==null && (wave==10 || wave==40)) run.Reveal(-1);
            else if (seed==2) for(int i=0;i<4;i++) run.Reveal(i);

            var host=new GameObject("Siege capture");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            var screen=host.AddComponent<SiegeScreen>();
            var type=typeof(SiegeScreen);
            type.GetField("_run",Private).SetValue(screen,run);
            if (signature!=null || replay!=null || clan!=default) type.GetField("_coach",Private).SetValue(screen,false);
            if (replay!=null || clan!=default)
            {
                type.GetField("_sound",Private).SetValue(screen,false);
                type.GetField("_music",Private).SetValue(screen,false);
            }
            type.GetField("_battleStart",Private).SetValue(screen,funds);
            type.GetMethod("Redraw",Private).Invoke(screen,null);
            var canvas=host.GetComponentInChildren<Canvas>();
            var camera=new GameObject("Capture camera").AddComponent<Camera>();
            camera.enabled=false;
            var rt=RenderTexture.GetTemporary(800,450,24);
            var pixels=new Texture2D(800,450,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;
            try
            {
                camera.targetTexture=rt;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=Color.black;
                canvas.renderMode=RenderMode.ScreenSpaceCamera;
                canvas.worldCamera=camera;
                canvas.planeDistance=1;
                canvas.transform.Find("SafeArea").localScale=Vector3.one*.5f;
                // Let the first shader/font upload settle before timing the card reveal.
                if (seed==2 || replay!=null || clan!=default)
                {
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    yield return null;
                    yield return null;
                }
                if (clan!=default)
                {
                    type.GetMethod("Reveal",Private).Invoke(screen,new object[]{-1});
                    Assert.That(run.Summons[0],Is.EqualTo(clan.ToString()+"9"));
                    type.GetMethod("DismissResult",Private).Invoke(screen,null);
                }
                float from=Time.unscaledTime;
                int index=0;
                bool focused=false;
                int used=0;
                if (replay==null && (wave==30 || wave==50))
                {
                    Assert.That(run.Potions,Is.EqualTo(3));
                    Assert.That(run.PotionAt(2),Is.EqualTo(wave==30 ? SiegePotion.Lightning : SiegePotion.Frost));
                }
                while (Time.unscaledTime-from<duration && index<Mathf.CeilToInt(duration*120))
                {
                    if (replay!=null)
                    {
                        float time=Mathf.Min(index*.04f,Time.unscaledTime-from);
                        while (used<risk.Length && time>=.56f+used*1.12f/risk.Length)
                        {
                            MoveOut(run,risk[used++]);
                            type.GetField("_formationDirty",Private).SetValue(screen,true);
                        }
                        if (time>=2 && run.Phase=="prepare" && !focused)
                        {
                            Assert.That(used,Is.EqualTo(risk.Length));
                            type.GetMethod("BeginBattle",Private).Invoke(screen,null);
                            focused=true;
                        }
                    }
                    else if (wave==30 || wave==50)
                    {
                        float elapsed=Time.unscaledTime-from;
                        int slot=wave==30 ? (used==0 ? 0 : 2) : (used==0 ? 2 : 1);
                        if (used<2 && run.Phase=="battle" && elapsed>(used==0 ? .45f : wave==30 ? 1.66f : 2.83f))
                        {
                            var button=canvas.GetComponentsInChildren<SiegeButton>().Single(b=>b.name=="PotionSlot"+slot);
                            button.onClick.Invoke();
                            Assert.That(run.PotionAt(slot),Is.EqualTo(SiegePotion.None));
                            used++;
                        }
                    }
                    else if (wave==10 || wave==40)
                    {
                        if (run.Phase=="prepare" && Time.unscaledTime-from>1.95f)
                            type.GetMethod("BeginBattle",Private).Invoke(screen,null);
                    }
                    else if (name=="00-deal")
                    {
                        float elapsed=Time.unscaledTime-from;
                        if (run.Phase=="draw" && !focused)
                        {
                            int next=run.Cards.Count(card=>card!=null);
                            if (next<5 && elapsed>=.95f+next*.37f)
                                type.GetMethod("Reveal",Private).Invoke(screen,new object[]{ next });
                        }
                        if (run.Phase=="prepare" && !focused && elapsed>8f)
                        {
                            canvas.GetComponentsInChildren<SiegeButton>().First(b=>b.name=="♠ 악마").onClick.Invoke();
                            focused=true;
                        }
                        if (run.Phase=="prepare" && focused && elapsed>9.5f)
                            type.GetMethod("BeginBattle",Private).Invoke(screen,null);
                    }
                    else if (run.Phase=="draw" && Time.unscaledTime-from>(seed==2 ? .39f : .19f))
                        type.GetMethod("Reveal",Private).Invoke(screen,new object[]{ seed==2 ? 4 : -1 });
                    if (seed==2 && run.Phase=="prepare" && !focused && Time.unscaledTime-from>5.36f)
                    {
                        var anchor=canvas.GetComponentsInChildren<SiegeButton>().First(b=>b.name=="♠ 악마");
                        var inspect=anchor.GetComponentsInChildren<SiegePointer>().First(p=>p.transform!=anchor.transform);
                        var data=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                        {
                            position=RectTransformUtility.WorldToScreenPoint(camera,inspect.transform.position)
                        };
                        inspect.OnPointerDown(data);
                        inspect.OnPointerClick(data);
                        focused=true;
                    }
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    RenderTexture.active=rt;
                    pixels.ReadPixels(new Rect(0,0,800,450),0,0,false);
                    RenderTexture.active=previous;
                    int ms=Mathf.RoundToInt((Time.unscaledTime-from)*1000);
                    string file=$"{name}-{index:D3}-{ms:D4}.png";
                    File.WriteAllBytes(Path.Combine(_directory,file),pixels.EncodeToPNG());
                    index++;
                    yield return null;
                }
                Debug.Log($"[SiegeReel] {name} {index} frames");
                if (name=="00-deal")
                {
                    Assert.That(run.Levels[3],Is.EqualTo(1));
                    Assert.That(run.Phase,Is.Not.EqualTo("prepare"));
                }
                if (replay!=null) Assert.That(run.OpeningMissed,Is.True);
                else if (wave==30 || wave==50) Assert.That(used,Is.EqualTo(2));
                else if (wave==20) Assert.That(run.Relics,Does.Contain(9));
            }
            finally
            {
                camera.targetTexture=null;
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(pixels);
                Object.Destroy(camera.gameObject);
                Object.Destroy(host);
            }
            yield return null;
        }
    }
}
