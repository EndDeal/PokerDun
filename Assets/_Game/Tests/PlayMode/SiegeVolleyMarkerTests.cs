using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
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
        private SiegeRun Deployment(int target,bool archived=false)
        {
            var picks=target==45 ? new[]{20,13,4,0,15,35,1,38,21,43,31,23,57,17} :
                new[]{1,15,57,13,8,7,17,37,2,43,38};
            int seed=target==45 ? 611786475 : 1224360612;
            var json=Read<string>("_json");
            if (archived) json=SiegeFormationBenchmark.WithEasyPercent(json,78);
            var run=SiegeRun.CreateForProfile(seed,json,null,new SiegeCodex(),difficulty:0);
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

        private Image[] Marks() => _root.GetComponentsInChildren<Image>()
            .Where(img=>img.material.shader.name=="PokerDungeon/UI/SiegeDangerRim").ToArray();

        // The art animates independently of the feet and the input target.
        private Vector2 Grip(Image figure)
        {
            if (figure.name=="HeldUnit")
                return Read<Image>("_dropShadow").transform.TransformPoint(Vector3.up*20);
            var root=(RectTransform)figure.transform.parent;
            return root.TransformPoint(new Vector3(0,root.rect.yMin+20));
        }

        [UnityTest]
        public IEnumerator OnlyThreatenedBodiesPulseTogetherAndStopAtBattle()
        {
            var run=Deployment(45);
            yield return null;
            Assert.That(_root.GetComponentsInChildren<RectTransform>().Any(t=>t.name=="AtRisk"),Is.False);
            var ink=Read<Material>("_riskRim");
            Assert.That(ink.shader.isSupported,Is.True);
            foreach (var t in new [] { 0f, .5f, 1f, 1.5f, 2f })
            {
                Set("_fxTime",t);
                Call("Animate");
                var marks=Marks();
                Assert.That(marks.Length,Is.EqualTo(19));
                Assert.That(marks.All(m=>m.material==ink && !m.raycastTarget && m.name.StartsWith("Units/")),Is.True);
                Assert.That(ink.GetFloat("_Pulse"),Is.EqualTo(1-Mathf.Abs(1-t)).Within(.001f));
            }
            run.Fight();
            Call("Animate");
            Assert.That(Marks(),Is.Empty);
        }

        [UnityTest]
        public IEnumerator FourVolleyGripsPickTheirOwnAllies() => EveryVolleyGripPicksItsOwnAlly(35,17,4,268,54,55,archived:true);

        [UnityTest]
        public IEnumerator NineteenVolleyGripsPickTheirOwnAllies() => EveryVolleyGripPicksItsOwnAlly(45,96,19,63,96,55,archived:true);

        [UnityTest]
        public IEnumerator CurrentWave35GripsPickTheirOwnAllies() => EveryVolleyGripPicksItsOwnAlly(35,35,7,352,54,55);

        [UnityTest]
        public IEnumerator CurrentWave45GripsPickTheirOwnAllies() => EveryVolleyGripPicksItsOwnAlly(45,105,19,63,96,55);

        [UnityTest]
        public IEnumerator TouchThatCrossesAnotherImpBeforeUiUpdateKeepsTheFirstImp()
        {
            var run=Deployment(45);
            yield return null;
            yield return null;
            var first=run.Units.Single(u=>u.Id==84);
            var neighbour=run.Units.Single(u=>u.Id==594);
            var from=ScreenPoint(first.X,first.Y,20);
            var across=ScreenPoint(neighbour.X,neighbour.Y,20);
            var drop=ScreenPoint(171,27);
            Assert.That(run.CanPlaceUnit(first.Id,171,27),Is.True);
            var module=EventSystem.current.currentInputModule;
            Assert.That(module,Is.InstanceOf<UnityEngine.InputSystem.UI.InputSystemUIInputModule>());
            var settings=InputSystem.settings;
            var focus=settings.backgroundBehavior;
            var editor=settings.editorInputBehaviorInPlayMode;
            settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            var screen=InputSystem.AddDevice<Touchscreen>();
            void Feed(TouchPhase phase, Vector2 position) => InputSystem.QueueStateEvent(screen,
                new TouchState { touchId=7, phase=phase, position=position });
            void Process()
            {
                InputSystem.Update();
                module.Process();
            }
            try
            {
                // Both hardware reports arrive before the EventSystem gets its first turn.
                Feed(TouchPhase.Began,from);
                Feed(TouchPhase.Moved,across);
                Process();
                Assert.That(Vector2.Distance(screen.touches[0].startPosition.ReadValue(),from),Is.LessThan(.1f));
                Assert.That(Vector2.Distance(screen.touches[0].position.ReadValue(),across),Is.LessThan(.1f));
                Feed(TouchPhase.Moved,drop);
                Process();
                Assert.That(Read<int>("_picked"),Is.EqualTo(first.Id));
                Feed(TouchPhase.Ended,drop);
                Process();
                Assert.That(run.IsPlaced(first.Id),Is.True);
                Assert.That(run.IsPlaced(neighbour.Id),Is.False);
                Assert.That(first.X,Is.EqualTo(171).Within(.01f));
                Assert.That(first.Y,Is.EqualTo(27).Within(.01f));
                Assert.That(Read<int>("_picked"),Is.EqualTo(-1));
            }
            finally
            {
                InputSystem.RemoveDevice(screen);
                settings.backgroundBehavior=focus;
                settings.editorInputBehaviorInPlayMode=editor;
            }
        }

        [UnityTest]
        public IEnumerator VolleyPreviewTracksOnlyTheFingerAndRestoresOriginalRisk()
        {
            var run=Deployment(45,archived:true);
            yield return null;
            var first=run.Units.Single(u=>u.Id==84);
            var pointer=new PointerEventData(EventSystem.current)
            {
                pressPosition=ScreenPoint(first.X,first.Y,20), pointerId=7
            };
            pointer.position=pointer.pressPosition;
            Call("StartPlacement",pointer,first.Id);
            var move=(System.Action<PointerEventData>)typeof(SiegeScreen)
                .GetMethod("PreviewPlacement",Private).CreateDelegate(typeof(System.Action<PointerEventData>),_screen);
            var safe=ScreenPoint(170,49);
            var exposed=ScreenPoint(134,76);
            var occupied=ScreenPoint(79,65);
            var initial=ScreenPoint(first.X,first.Y,20);
            var lane=ScreenPoint(134,76,20);
            void Check(Vector2 goal,int count,Vector2 marker)
            {
                pointer.position=goal;
                move(pointer);
                var marks=Marks();
                Assert.That(marks.Length,Is.EqualTo(count));
                Assert.That(Read<int>("_eliteCount"),Is.EqualTo(count));
                if (marker!=default)
                    Assert.That(marks.Any(m=>Vector2.Distance(marker,Grip(m))<.1f),Is.True);
            }
            Check(safe,18,default);
            Check(exposed,19,lane);
            Check(occupied,19,initial);

            // Profile CPU work of the preview alone, without rendering or test assertions.
            var samples=new long[128];
            var path=new Vector2[48];
            for (int i=0;i<path.Length;i++)
                path[i]=Vector2.Lerp(safe,exposed,i/(float)(path.Length-1));
            void Sweep()
            {
                foreach (var point in path) { pointer.position=point; move(pointer); }
            }
            for (int i=0;i<8;i++) Sweep();
            var allocated=System.GC.GetAllocatedBytesForCurrentThread();
            for (int i=0;i<samples.Length;i++)
            {
                long start=System.Diagnostics.Stopwatch.GetTimestamp();
                Sweep();
                samples[i]=System.Diagnostics.Stopwatch.GetTimestamp()-start;
            }
            allocated=System.GC.GetAllocatedBytesForCurrentThread()-allocated;
            System.Array.Sort(samples);
            double scale=1000000d/(System.Diagnostics.Stopwatch.Frequency*path.Length);
            Debug.Log($"[FormationPreview] army=96 moves={samples.Length*path.Length} medianUs={samples[63]*scale:F3} p95Us={samples[121]*scale:F3} allocated={allocated}");
            Check(exposed,19,lane);
            Check(safe,18,default);
            Call("CloseFormation");
            Assert.That(Marks().Length,Is.EqualTo(19));
            Assert.That(run.HasPlacements,Is.False);
        }

        private IEnumerator EveryVolleyGripPicksItsOwnAlly(int wave,int army,int count,int moveId,int moveX,int moveY,bool archived=false)
        {
            var run=Deployment(wave,archived);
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
                var mark=marks.Single(m=>Vector2.Distance(expected,Grip(m))<.1f);
                Assert.That(mark.raycastTarget,Is.False);
                var e=new PointerEventData(EventSystem.current) {pointerId=_touch ? 0 : -1,button=PointerEventData.InputButton.Left};
                e.position=e.pressPosition=Grip(mark);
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
