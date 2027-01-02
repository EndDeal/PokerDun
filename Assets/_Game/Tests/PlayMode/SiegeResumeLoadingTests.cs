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
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeResumeLoadingTests
    {
        private const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
        private SiegeScreen _screen;
        private Canvas _canvas;
        private string _folder;
        private static Type FieldType(string name) => typeof(SiegeScreen).GetField(name,Private).FieldType;
        private void Set(string name,object value) => typeof(SiegeScreen).GetField(name,Private).SetValue(_screen,value);
        private T Read<T>(string name) => (T)typeof(SiegeScreen).GetField(name,Private).GetValue(_screen);
        private object Call(string name,params object[] args) => typeof(SiegeScreen).GetMethod(name,Private).Invoke(_screen,args);
        private Button Find(string name) => _canvas.GetComponentsInChildren<Button>().Single(b=>b.name==name);

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_screen)
            {
                Set("_progressStore",null);
                Object.Destroy(_screen.gameObject);
            }
            yield return null;
            if (Directory.Exists(_folder))
            {
                foreach (string name in new[]{"SiegeDiagnostic.log","SiegeDiagnostic.log.previous","run","run.bak","run.tmp"})
                    File.Delete(Path.Combine(_folder,name));
                Directory.Delete(_folder);
            }
        }

        private SiegeRun Prepare()
        {
            var run=SiegeRun.CreateForProfile(678,Resources.Load<TextAsset>("SiegeBalance").text,null,null,difficulty:0)
                .EnableAdventures().EnableVeterans().EnableTactics();
            if (!Read<bool>("_desktop")) run.EnableMobileRewards();
            run.Choose(run.Offer[0]);
            typeof(SiegeRun).GetProperty("Wave").SetValue(run,45);
            typeof(SiegeRun).GetMethod("BeginWave",Private).Invoke(run,null);
            run.Choose(-1);
            if (run.HasPendingEvent) run.ResolveEvent(run.EventChoices-1);
            run.Reveal(-1);
            if (run.AwaitingSummon) run.ConfirmSummon();
            Assert.That(run.Phase,Is.EqualTo("prepare"));
            var spawn=typeof(SiegeRun).GetMethod("Spawn",Private);
            for (int i=run.Survivors;i<96;i++) spawn.Invoke(run,new object[]{i%2==0 ? "s2" : "s3",-1});
            typeof(SiegeRun).GetMethod("Deploy",Private).Invoke(run,null);
            Assert.That(run.Units.Count,Is.EqualTo(108));
            Set("_run",run);
            Call("CaptureUnlockBaseline");
            Set("_resumeSlot",Call("CaptureCheckpoint"));
            Set("_savedRun",run);
            Set("_run",null);
            Call("Redraw");
            return run;
        }

        [UnityTest]
        public IEnumerator Wave45FirstFrameHasAllActorsAndRegisteredInputs() => CheckResume(false);

        [UnityTest]
        public IEnumerator Wave45FirstFrameCanMoveTheRestoredAlly() => CheckResume(true);

        private void PressRiskControl(Button button,bool touch)
        {
            var center=RectTransformUtility.WorldToScreenPoint(null,button.transform.position);
            var point=new PointerEventData(EventSystem.current)
            {
                pointerId=touch ? 0 : -1, button=PointerEventData.InputButton.Left,
                position=center, pressPosition=center, eligibleForClick=true
            };
            var hits=new List<RaycastResult>();
            _canvas.GetComponent<GraphicRaycaster>().Raycast(point,hits);
            Assert.That(hits,Is.Not.Empty,button.name);
            Assert.That(hits[0].gameObject,Is.SameAs(button.gameObject),button.name);
            point.pointerPressRaycast=point.pointerCurrentRaycast=hits[0];
            point.pointerPress=point.rawPointerPress=hits[0].gameObject;
            ExecuteEvents.Execute(point.pointerPress,point,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(point.pointerPress,point,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(point.pointerPress,point,ExecuteEvents.pointerClickHandler);
        }

        private void DragAlly(SiegeRun run,PointerEventData point,RaycastResult hit,SiegeFormationInput expected)
        {
            Assert.That(hit.gameObject.GetComponent<SiegeFormationInput>(),Is.Not.Null,hit.gameObject.name);
            point.pointerPressRaycast=point.pointerCurrentRaycast=hit;
            point.pointerPress=point.rawPointerPress=hit.gameObject;
            point.pointerDrag=ExecuteEvents.GetEventHandler<IDragHandler>(hit.gameObject);
            ExecuteEvents.Execute(point.pointerPress,point,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(point.pointerDrag,point,ExecuteEvents.initializePotentialDrag);
            // The gap between the automatic ranks is empty even in this dense formation.
            var target=(Vector2)Call("PreparationPoint",149f,68f);
            point.position=RectTransformUtility.WorldToScreenPoint(null,
                Read<RectTransform>("_root").TransformPoint(new Vector3(target.x-800,450-target.y)));
            ExecuteEvents.Execute(point.pointerDrag,point,ExecuteEvents.beginDragHandler);
            int id=Read<int>("_picked");
            var picked=run.Units.Single(u=>u.Ally && u.Id==id);
            var actor=Read<IDictionary>("_actorById")[id];
            Assert.That(actor.GetType().GetField("HitArea").GetValue(actor),Is.SameAs(expected.GetComponent<Image>()));
            Assert.That(run.HasPlacements,Is.False);
            point.dragging=true;
            ExecuteEvents.Execute(point.pointerDrag,point,ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(point.pointerPress,point,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(point.pointerDrag,point,ExecuteEvents.endDragHandler);
            Assert.That(run.IsPlaced(id) && run.CanUndoFormation,Is.True);
            Assert.That(picked.X,Is.EqualTo(149).Within(.001));
            Assert.That(picked.Y,Is.EqualTo(68).Within(.001));
        }

        private IEnumerator CheckResume(bool move)
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Requires the isolated batch profile.");
            bool touch=UnityEngine.Application.isMobilePlatform || Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
            var host=new GameObject("Resume 45");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            _screen=host.AddComponent<SiegeScreen>();
            _screen.enabled=false;
            _canvas=host.GetComponentInChildren<Canvas>();
            Set("_desktop",!touch);
            Set("_practiceDone",true);
            Set("_learned",true);
            Set("_coach",false);
            Set("_music",false);
            Set("_sound",false);
            _folder=Path.Combine(UnityEngine.Application.temporaryCachePath,Guid.NewGuid()+".test-resume");
            Set("_diagnosticTiming",Activator.CreateInstance(FieldType("_diagnosticTiming")));
            Set("_diagnostics",Activator.CreateInstance(FieldType("_diagnostics"),new object[]{_folder}));
            Call("OpenProgress",Path.Combine(_folder,"run"));
            Call("Fit");
            var run=Prepare();
            byte[] before=run.CaptureProgress();
            yield return null;

            var field=Read<RectTransform>("_field");
            Assert.That(field.GetComponentsInChildren<SiegeLifeBar>(),Is.Empty);
            Find("이어하기").onClick.Invoke();
            // No yield, delayed actor creation or second redraw before these checks.
            Assert.That(Read<SiegeRun>("_run"),Is.SameAs(run));
            Assert.That(Read<bool>("_screenRecovery") || Read<bool>("_drawingResume"),Is.False);
            Assert.That(field.gameObject.activeInHierarchy,Is.True);
            Assert.That(run.CaptureProgress(),Is.EqualTo(before));
            Assert.That(Read<IDictionary>("_actorById").Count,Is.EqualTo(108));
            var bars=field.GetComponentsInChildren<SiegeLifeBar>();
            Assert.That(bars.Length,Is.EqualTo(108));
            Assert.That(field.GetComponentsInChildren<Image>().Count(img=>img.name.StartsWith("Units/",StringComparison.Ordinal)
                && img.sprite && img.isActiveAndEnabled),Is.EqualTo(108));
            var inputs=field.GetComponentsInChildren<SiegeFormationInput>();
            Assert.That(inputs.Length,Is.EqualTo(96));
            Assert.That(inputs.All(input=>input.isActiveAndEnabled && input.GetComponent<Image>().raycastTarget),Is.True);
            var registered=GraphicRegistry.GetRaycastableGraphicsForCanvas(_canvas);
            Assert.That(inputs.All(input=>registered.Contains(input.GetComponent<Image>())),Is.True);
            Call("ResumeProgress");
            Assert.That(field.GetComponentsInChildren<SiegeLifeBar>(),Is.EquivalentTo(bars));
            Call("TraceResumeCost");
            Assert.That(Read<bool>("_resumeTracePending"),Is.True,"Do not log before the next frame");

            // GraphicRaycaster excludes depth -1 until the native canvas has rendered.
            // Take exactly one render boundary, with SiegeScreen.Update still disabled.
            yield return null;
            Call("TraceResumeCost");
            Assert.That(Read<bool>("_resumeTracePending"),Is.False);
            Assert.That(inputs.All(input=>input.GetComponent<Image>().depth>=0),Is.True,"First rendered canvas");
            Assert.That(field.GetComponentsInChildren<SiegeLifeBar>(),Is.EquivalentTo(bars));
            var hits=new List<RaycastResult>();
            var origin=RectTransformUtility.WorldToScreenPoint(null,inputs[0].transform.position);
            var point=new PointerEventData(EventSystem.current)
            {
                pointerId=touch ? 0 : -1, button=PointerEventData.InputButton.Left,
                position=origin, pressPosition=origin, eligibleForClick=true
            };
            _canvas.GetComponent<GraphicRaycaster>().Raycast(point,hits);
            Assert.That(hits.Any(hit=>hit.gameObject==inputs[0].gameObject),Is.True,$"First restored drag target at {origin}");
            var risk=Find("위험 아군 선택");
            var riskRect=(RectTransform)risk.transform;
            Assert.That(RectTransformUtility.RectangleContainsScreenPoint(riskRect,origin),Is.False,
                "The opening warning must leave the first ally's centre accessible");
            Assert.That(hits[0].gameObject.GetComponent<SiegeFormationInput>(),Is.Not.Null,
                "A press on the upper rank must reach an ally before the HUD");
            Set("_progressStore",null);
            if (move)
            {
                // Also exercise the lower grip. Both taps must reach the real topmost UI.
                var area=(RectTransform)inputs[0].transform;
                var grip=RectTransformUtility.WorldToScreenPoint(null,
                    area.TransformPoint(new Vector3(0,area.rect.yMin+area.rect.height*.18f,0)));
                Assert.That(RectTransformUtility.RectangleContainsScreenPoint(riskRect,grip),Is.False);
                point.position=point.pressPosition=grip;
                hits.Clear();
                _canvas.GetComponent<GraphicRaycaster>().Raycast(point,hits);
                Assert.That(hits.Any(hit=>hit.gameObject==inputs[0].gameObject),Is.True,$"Grip at {grip}");
                DragAlly(run,point,hits[0],inputs[0]);
                // A deliberate placement rebuilds the army. Battle must reuse that new set.
                bars=field.GetComponentsInChildren<SiegeLifeBar>();
                inputs=field.GetComponentsInChildren<SiegeFormationInput>();
                Assert.That(bars.Length,Is.EqualTo(108));
                Assert.That(inputs.Length,Is.EqualTo(96));
            }
            string log=File.ReadAllLines(Path.Combine(_folder,"SiegeDiagnostic.log")).Single(line=>line.Contains("resume-cost"));
            StringAssert.Contains("wave=45 units=108",log);
            foreach (string fieldName in new[]{"read","build","enable","hud","hand","layout","redraw","total","next"})
                StringAssert.IsMatch(" "+fieldName+@"=\d+",log);
            yield return new WaitForSecondsRealtime(.27f);
            if (!move)
            {
                PressRiskControl(risk,touch);
                Assert.That(Read<SiegeUnit>("_riskTarget"),Is.SameAs(run.Units.First(run.ThreatensAlly)));
                Assert.That(run.HasPlacements,Is.False);
                yield return null;
                PressRiskControl(Find("선택 해제"),touch);
                Assert.That(Read<SiegeUnit>("_riskTarget"),Is.Null);
                Assert.That(run.CaptureProgress(),Is.EqualTo(before));
            }
            Find("전투 시작").onClick.Invoke();
            Assert.That(run.Phase,Is.EqualTo("battle"));
            Assert.That(Read<bool>("_screenRecovery"),Is.False);
            Assert.That(field.GetComponentsInChildren<SiegeLifeBar>(),Is.EquivalentTo(bars));
            Assert.That(inputs.Any(input=>input && input.isActiveAndEnabled),Is.False);
        }
    }
}
