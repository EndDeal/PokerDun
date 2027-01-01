using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeVolleyMarkerTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private SiegeScreen _screen;
        private RectTransform _root;
        private GraphicRaycaster _raycaster;
        private bool _touch;

        private void Set(string name,object value) => typeof(SiegeScreen).GetField(name,Private).SetValue(_screen,value);
        private T Read<T>(string name) => (T)typeof(SiegeScreen).GetField(name,Private).GetValue(_screen);
        private object Call(string name,params object[] args) => typeof(SiegeScreen).GetMethod(name,Private).Invoke(_screen,args);

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Isolate automatic saves.");
            var host=new GameObject("Volley grip");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            _screen=host.AddComponent<SiegeScreen>();
            _screen.enabled=false;
            _touch=UnityEngine.Application.isMobilePlatform || System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
            Set("_desktop",!_touch);
            Set("_coach",false);
            Call("Fit");
            _root=Read<RectTransform>("_root");
            _raycaster=host.GetComponentInChildren<GraphicRaycaster>();
        }

        [TearDown]
        public void Cleanup()
        {
            if (_screen) Object.DestroyImmediate(_screen.gameObject);
        }

        // Recreate the two v23 automatic deployments without a developer's save files.
        private SiegeRun Deployment(int target)
        {
            var picks=target==45 ? new[]{20,13,4,0,15,35,1,38,21,43,31,23,57,17} :
                new[]{1,15,57,13,8,7,17,37,2,43,38};
            int seed=target==45 ? 611786475 : 1224360612;
            var run=SiegeRun.CreateForProfile(seed,Read<string>("_json"),null,new SiegeCodex(),difficulty:0);
            run.Choose(picks[0]);
            for (int wave=1;wave<=target;wave++)
            {
                if (run.EliteReward) run.Choose(picks[run.Relics.Count]);
                Assert.That(run.Wave,Is.EqualTo(wave));
                if (run.IsMarket)
                {
                    int id=picks[run.Relics.Count];
                    if (!run.Offer.Contains(id)) Assert.That(run.TryReroll(),Is.True);
                    Assert.That(run.BuyRelic(id),Is.True,"Shop "+wave);
                    run.Choose(-1);
                }
                run.Reveal(-1);
                var army=run.Units.Where(u=>u.Ally).ToArray();
                if (army.Sum(u=>u.MaxHp-u.Hp)>40 && run.Mana>=run.HealCost) run.Heal();
                int clan=army.GroupBy(u=>u.Clan).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key).First().Key;
                if (run.Mana>=run.UpgradeCost(clan)+(wave%5==4 ? 70 : 0)) run.Upgrade(clan);
                if (wave==target) break;
                run.Fight();
                run.Tick(120);
                if (run.Phase=="prepare") { run.Fight(); run.Tick(120); }
            }
            Assert.That(run.VolleyActive,Is.True);
            Set("_run",run);
            Call("CaptureUnlockBaseline");
            Call("BeginProgress");
            Call("Redraw");
            Canvas.ForceUpdateCanvases();
            return run;
        }

        private Vector2 ScreenPoint(float x,float y,float lift=0)
        {
            var p=(Vector2)Call("PreparationPoint",x,y);
            return RectTransformUtility.WorldToScreenPoint(null,_root.TransformPoint(new Vector3(p.x-800,450-p.y+lift)));
        }

        private SiegeCombatTrim[] Marks() => _root.GetComponentsInChildren<SiegeCombatTrim>()
            .Where(t=>t.name=="AtRisk").ToArray();

        [UnityTest]
        public IEnumerator FourVolleyGripsPickTheirOwnAllies() => EveryVolleyGripPicksItsOwnAlly(35,17,4,268,54,55);

        [UnityTest]
        public IEnumerator NineteenVolleyGripsPickTheirOwnAllies() => EveryVolleyGripPicksItsOwnAlly(45,96,19,63,96,55);

        private IEnumerator EveryVolleyGripPicksItsOwnAlly(int wave,int army,int count,int moveId,int moveX,int moveY)
        {
            var run=Deployment(wave);
            // Newly created UnitInfo graphics need a rendered canvas before GraphicRaycaster
            // can see them. ForceUpdateCanvases alone does not guarantee a nonnegative depth.
            yield return null;
            Call("Fit");
            Canvas.ForceUpdateCanvases();
            yield return null;
            Assert.That(run.Units.Count(u=>u.Ally && u.Hp>0),Is.EqualTo(army));
            var marked=run.Units.Where(u=>u.Ally && u.Hp>0 && SiegeRun.InVolley(u.X,u.Y)).ToArray();
            Assert.That(marked.Length,Is.EqualTo(count));
            var marks=Marks();
            Assert.That(marks.Length,Is.EqualTo(count));
            var hits=new List<RaycastResult>();
            // Move one target last so every first press sees the same dense formation.
            foreach (var unit in marked.OrderBy(u=>u.Id==moveId))
            {
                var expected=ScreenPoint(unit.X,unit.Y,20);
                var mark=marks.Single(m=>Vector2.Distance(expected,m.transform.position)<.1f);
                Assert.That(mark.raycastTarget,Is.False);
                var e=new PointerEventData(EventSystem.current) {pointerId=_touch ? 0 : -1,button=PointerEventData.InputButton.Left};
                e.position=e.pressPosition=RectTransformUtility.WorldToScreenPoint(null,mark.transform.position);
                hits.Clear();
                _raycaster.Raycast(e,hits);
                if (hits.Count==0)
                {
                    var under=_root.GetComponentsInChildren<Image>().Where(img=>img.name=="UnitInfo" &&
                        RectTransformUtility.RectangleContainsScreenPoint(img.rectTransform,e.position));
                    string state=string.Join(", ",under.Select(img=>$"depth={img.depth} raycast={img.raycastTarget} culled={img.canvasRenderer.cull}"));
                    Assert.Fail($"No hit for {unit.Id} at {e.position} in {Screen.width}x{Screen.height}. UnitInfo [{state}]");
                }
                var target=hits[0].gameObject;
                Assert.That(target.name,Is.EqualTo("UnitInfo"));
                ExecuteEvents.Execute(target,e,ExecuteEvents.beginDragHandler);
                Assert.That(Read<int>("_picked"),Is.EqualTo(unit.Id));
                bool move=unit.Id==moveId;
                e.position=move ? ScreenPoint(moveX,moveY) : ScreenPoint(unit.X,unit.Y);
                ExecuteEvents.Execute(target,e,ExecuteEvents.dragHandler);
                ExecuteEvents.Execute(target,e,ExecuteEvents.endDragHandler);
                Assert.That(run.HasPlacements,Is.EqualTo(move));
                yield return null;
            }
            Assert.That(run.IsPlaced(moveId),Is.True);
            Assert.That(Marks().Length,Is.EqualTo(count-1));
            Call("RestoreFormation");
            Assert.That(Marks().Length,Is.EqualTo(count));
        }
    }
}
