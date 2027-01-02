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
    public sealed class SiegeHudArtTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private SiegeScreen _screen;
        private Canvas _canvas;
        private SiegeRun _run;
        private bool _touch;
        private void Set(string field,object value)=>typeof(SiegeScreen).GetField(field,Private).SetValue(_screen,value);
        private T Get<T>(string field)=>(T)typeof(SiegeScreen).GetField(field,Private).GetValue(_screen);
        private void Call(string method,params object[] args)=>typeof(SiegeScreen).GetMethod(method,Private).Invoke(_screen,args);
        private static void SetHp(SiegeUnit unit,int hp)=>typeof(SiegeUnit).GetProperty(nameof(SiegeUnit.Hp)).SetValue(unit,hp);
        private void SetMana(int mana)=>typeof(SiegeRun).GetProperty(nameof(SiegeRun.Mana)).SetValue(_run,mana);
        private void Refresh()
        {
            Set("_refreshAt",0f);
            Call("Stats");
            Canvas.ForceUpdateCanvases();
        }

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Use an isolated profile.");
            var host=new GameObject("HUD art test");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            _screen=host.AddComponent<SiegeScreen>();
            _screen.enabled=false;
            _touch=UnityEngine.Application.isMobilePlatform ||
                System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
            Set("_desktop",!_touch);
            Set("_coach",false);
            Set("_sound",false);
            Set("_music",false);
            _canvas=host.GetComponentInChildren<Canvas>();
            _run=SiegeRun.Create(5,Get<string>("_json"));
            _run.Choose(13);
            _run.Reveal(-1);
            Set("_run",_run);
            Call("Fit");
        }

        [TearDown]
        public void Cleanup()
        {
            if (_screen) Object.DestroyImmediate(_screen.gameObject);
        }

        private void CheckArmy(int count,int percent,float ratio)
        {
            Refresh();
            var bar=Get<RectTransform>("_topBar");
            TMP_Text Label(string name)=>bar.GetComponentsInChildren<TMP_Text>().Single(t=>t.name==name);
            Assert.That(_run.Survivors,Is.EqualTo(count));
            Assert.That(bar.GetComponentsInChildren<RectTransform>(true).Any(t=>t.name=="Survivors"),Is.False);
            Assert.That(Label("ArmyHeart").text,Is.EqualTo("♥"));
            Assert.That(Label("ArmyPercent").text,Is.EqualTo(percent+"%"));
            var heart=Label("ArmyHeart").rectTransform;
            var value=Label("ArmyPercent").rectTransform;
            var fill=Get<RectTransform>("_armyHealth");
            var track=(RectTransform)fill.parent;
            Assert.That(fill.localScale.x,Is.EqualTo(ratio).Within(.0001f));
            foreach (var part in new[]{heart,track,value})
            {
                Assert.That(part.parent,Is.SameAs(heart.parent));
                Assert.That(part.anchoredPosition.y,Is.EqualTo(0).Within(.01f));
            }
            float Left(RectTransform part)=>part.anchoredPosition.x+part.rect.xMin;
            float Right(RectTransform part)=>part.anchoredPosition.x+part.rect.xMax;
            Assert.That(Left(heart)+Right(value),Is.EqualTo(0).Within(.01f));
            Assert.That(Right(heart),Is.LessThan(Left(track)));
            Assert.That(Right(track),Is.LessThan(Left(value)));
            Assert.That(Left(track)-Right(heart),Is.EqualTo(Left(value)-Right(track)).Within(.01f));
            Assert.That(bar.GetComponentsInChildren<TMP_Text>().Any(t=>t.raycastTarget),Is.False);
        }

        [Test]
        public void HealthUsesOnlyLivingAlliesAndUpdatesWithoutChangingTheHeader()
        {
            Set("_battleStart",_run.Mana);
            _run.Fight();
            var allies=_run.Units.Where(u=>u.Ally).ToArray();
            Assert.That(allies.Length,Is.GreaterThanOrEqualTo(2));
            for(int i=2;i<allies.Length;i++) SetHp(allies[i],0);
            typeof(SiegeUnit).GetProperty(nameof(SiegeUnit.MaxHp)).SetValue(allies[0],300);
            typeof(SiegeUnit).GetProperty(nameof(SiegeUnit.MaxHp)).SetValue(allies[1],100);
            SetHp(allies[0],150);
            SetHp(allies[1],100);
            Call("Redraw");
            var bar=Get<RectTransform>("_topBar");
            CheckArmy(2,63,.625f);
            Capture("Battle",_touch ? 800 : 1920,_touch ? 360 : 1080);
            SetHp(allies[1],0);
            CheckArmy(1,50,.5f);
            SetHp(allies[0],299);
            CheckArmy(1,99,299f/300);
            SetHp(allies[0],300);
            CheckArmy(1,100,1);
            SetHp(allies[0],1);
            CheckArmy(1,1,1f/300);
            SetHp(allies[0],0);
            CheckArmy(0,0,0);
            SetHp(allies[1],100);
            CheckArmy(1,100,1);
            Assert.That(Get<RectTransform>("_topBar"),Is.SameAs(bar));
        }

        [Test]
        public void FullInventoryAndVariableManaKeepAllTenWaveTargetsAvailable()
        {
            var relics=(List<int>)typeof(SiegeRun).GetField("_relics",Private).GetValue(_run);
            relics.Clear();
            relics.AddRange(Enumerable.Range(0,18));
            var ally=_run.Units.First(u=>u.Ally);
            SetHp(ally,ally.MaxHp/2);
            SetMana(320);
            Call("Redraw");
            var purse=Get<RectTransform>("_topBar").Find("Purse");
            Assert.That(purse.Find("Label").GetComponent<TMP_Text>().text,Is.EqualTo("마력"));
            foreach (int amount in new[]{0,9,10,100,9999,320})
            {
                SetMana(amount);
                Refresh();
                var number=purse.Find("ManaBalance").GetComponent<TMP_Text>();
                var title=purse.Find("Label").GetComponent<TMP_Text>();
                var gem=(RectTransform)purse.Find("Mana");
                Assert.That(number.text,Is.EqualTo(amount.ToString()));
                float left=title.rectTransform.anchoredPosition.x-title.rectTransform.rect.width*.5f;
                float right=number.rectTransform.anchoredPosition.x+number.rectTransform.rect.width*.5f;
                Assert.That(left+right,Is.EqualTo(0).Within(.1f));
                Assert.That(right,Is.LessThanOrEqualTo(125));
                Assert.That(gem.anchoredPosition.x+gem.rect.xMax,Is.LessThan(right-number.rectTransform.rect.width));
                Assert.That(gem.anchoredPosition.x+gem.rect.xMin,Is.GreaterThan(left+title.rectTransform.rect.width));
            }
            CheckServices(true,true);
            Capture("Combined",_touch ? 800 : 1920,_touch ? 360 : 1080);
            SetMana(_run.HealCost);
            Assert.That(_run.Mana,Is.LessThan(_run.UpgradeCost(0)));
            Call("Redraw");
            CheckServices(false,true);
            Capture("Mixed",_touch ? 1280 : 1600,_touch ? 592 : 900);
            SetHp(ally,ally.MaxHp);
            SetMana(0);
            Call("Redraw");
            CheckServices(false,false);
        }

        private void CheckServices(bool allEnabled,bool wounded)
        {
            var names=new[]{"♥ 야수","♣ 언데드","♦ 골렘","♠ 악마","전체 회복"};
            var panels=new[]{"3D1D2D","12342F","3E2C20","2D2045","12303C"};
            var faces=new[]{"BA4160","197958","9C6020","7C4FB3","13747B"};
            var buttons=_canvas.GetComponentsInChildren<Button>();
            for(int i=0;i<names.Length;i++)
            {
                var button=buttons.Single(b=>b.name==names[i]);
                var band=button.transform.Find("ServicePrice").GetComponent<SiegeInlay>();
                var cost=button.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="ManaCost");
                bool can=i==4 ? wounded && _run.Mana>=_run.HealCost : _run.Mana>=_run.UpgradeCost(i);
                if (allEnabled) Assert.That(can,Is.True);
                Assert.That(button.IsInteractable(),Is.EqualTo(can),names[i]);
                Assert.That(ColorUtility.ToHtmlStringRGB(button.GetComponent<Image>().color),Is.EqualTo(panels[i]));
                Assert.That(ColorUtility.ToHtmlStringRGB(band.color),Is.EqualTo(can ? faces[i] : "211B2D"));
                string expected=can ? "C7FBFF" : i==4 && !wounded ? "BEB0CD" : "FFACA9";
                Assert.That(ColorUtility.ToHtmlStringRGB(cost.color),Is.EqualTo(expected));
            }
        }

        private void ValidateHeader(string stage)
        {
            var bar=Get<RectTransform>("_topBar");
            var strip=Get<RectTransform>("_strip");
            var track=strip.Find("WaveTrack");
            Assert.That(track.position.x,Is.EqualTo(bar.position.x).Within(.1f));
            var crests=bar.Cast<RectTransform>().Where(t=>t.name=="Crest").ToArray();
            Assert.That(crests.Length,Is.EqualTo(4));
            foreach(var crest in crests)
            {
                Assert.That(crest.sizeDelta.y,Is.EqualTo(77));
                Assert.That(crest.position.y,Is.EqualTo(bar.position.y).Within(.1f));
            }
            var icons=strip.Cast<RectTransform>().Where(t=>t.name.StartsWith("Relics/")).ToArray();
            Assert.That(icons.Length,Is.EqualTo(_run.Relics.Count));
            var steps=track.Cast<RectTransform>().Where(t=>t.name.StartsWith("WaveInfo")).ToArray();
            Assert.That(steps.Length,Is.EqualTo(10));
            var cursor=new PointerEventData(EventSystem.current);
            var hits=new List<RaycastResult>();
            var raycaster=_canvas.GetComponent<GraphicRaycaster>();
            var top=bar.GetComponentsInChildren<Image>().Where(t=>t.raycastTarget).Select(t=>t.rectTransform);
            foreach(var target in steps.Concat(icons).Concat(top))
            {
                hits.Clear();
                cursor.position=RectTransformUtility.WorldToScreenPoint(_canvas.worldCamera,target.position);
                raycaster.Raycast(cursor,hits);
                Assert.That(hits,Is.Not.Empty,stage+" "+target.name);
                Assert.That(hits[0].gameObject,Is.SameAs(target.gameObject),stage+" "+target.name);
            }
            foreach(var text in bar.GetComponentsInChildren<TMP_Text>())
                Assert.That(text.isTextOverflowing || text.isTextTruncated,Is.False,stage+" "+text.text);
        }

        private void Capture(string name,int w,int h)
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;

            var camera=new GameObject("HUD check").AddComponent<Camera>();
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
                int inset=_touch ? 32 : 0;
                Call("FitViewport",new Rect(inset,0,w-2*inset,h),new Vector2(w,h));
                Canvas.ForceUpdateCanvases();
                camera.Render();
                ValidateHeader(name);
                RenderTexture.active=target;
                frame=new Texture2D(w,h,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,w,h),0,0);
                frame.Apply();
                File.WriteAllBytes(Path.Combine(UnityEngine.Application.dataPath,"../Logs",(_touch ? "TouchHudArt-" : "HudArt-")+name+".png"),frame.EncodeToPNG());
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
