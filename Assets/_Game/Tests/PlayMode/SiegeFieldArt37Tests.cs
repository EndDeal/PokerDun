using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeFieldArt37Tests : SiegeFieldArtFixture
    {
        private T Part<T>(SiegeUnit unit,string name)
        {
            var actor=Get<IDictionary>("_actorById")[unit.Id];
            return (T)actor.GetType().GetField(name).GetValue(actor);
        }

        private void Snapshot(string name) => Capture(name,_touch ? 800 : 1920,_touch ? 360 : 1080,"Field37");

        private static List<UIVertex> Vertices(Graphic graphic)
        {
            Assert.That(graphic.isActiveAndEnabled && !graphic.raycastTarget,Is.True,graphic.name);
            using var mesh=new VertexHelper();
            graphic.GetType().GetMethod("OnPopulateMesh",Private,null,new[]{typeof(VertexHelper)},null)
                .Invoke(graphic,new object[]{mesh});
            var result=new List<UIVertex>();
            mesh.GetUIVertexStream(result);
            Assert.That(result.Count,Is.Positive);
            return result;
        }

        [Test]
        public void CrowdedPreparationKeepsWoundsTheHeldAllyAndOpponentsThroughFocusAndCancel()
        {
            var held=Spawn("d9",57,18);
            var hurt=Spawn("h5",85,18);
            Stat(hurt,"Hp",hurt.MaxHp/2);
            var enemy=Spawn("knight",330,68);
            for (int i=2;i<38;i++) Spawn("h1",57+19*(i%10),18+18*(i/10));
            Draw();
            bool Visible(SiegeUnit u) => Part<SiegeLifeBar>(u,"Bar").isActiveAndEnabled &&
                Part<CanvasGroup>(u,"TrackFade").alpha>0;
            Assert.That(_run.Units.Count,Is.EqualTo(39));
            Assert.That(_run.Units.All(Visible),Is.True);
            Spawn("s2",213,115);
            Draw();
            void Check(params SiegeUnit[] visible) =>
                Assert.That(_run.Units.Where(Visible).Select(u=>u.Id),Is.EquivalentTo(visible.Select(u=>u.Id)));
            Check(hurt,enemy);
            Call("SetFocus",4);
            Call("Animate");
            Check(hurt,enemy);
            Assert.That(Get<RectTransform>("_focusLayer").Find("FocusMark_"+hurt.Id),Is.Not.Null);
            Call("SetFocus",-1);
            Call("Animate");
            Check(hurt,enemy);
            var hit=Part<Image>(held,"HitArea").gameObject;
            var e=new PointerEventData(EventSystem.current) { pointerId=_touch ? 0 : -1,
                position=ScreenAt(held.X,held.Y,20),button=PointerEventData.InputButton.Left };
            e.pressPosition=e.position;
            ExecuteEvents.Execute(hit,e,ExecuteEvents.pointerDownHandler);
            Check(hurt,held,enemy);
            Assert.That(Get<SiegeTactic>("_heldTactic").Count,Is.EqualTo(39));
            e.position=ScreenAt(102,106);
            ExecuteEvents.Execute(hit,e,ExecuteEvents.beginDragHandler);
            ExecuteEvents.Execute(hit,e,ExecuteEvents.dragHandler);
            Check(hurt,held,enemy);
            var origin=Get<RectTransform>("_placementOrigin");
            Assert.That(origin.anchoredPosition,Is.EqualTo(Local(held.X,held.Y)));
            Assert.That(Part<Vector2>(held,"BarPoint"),Is.EqualTo(origin.anchoredPosition));
            var gap=Part<Vector2>(hurt,"BarPoint")-origin.anchoredPosition;
            Assert.That(Mathf.Abs(gap.x)>=55 || gap.y>=22 || gap.y<=-31,Is.True,"Wound under the origin");
            Assert.That(Vertices(origin.GetComponent<SiegePlacementMark>()).All(v=>Mathf.Abs(v.position.y)<=16),Is.True);
            Assert.That(Get<RectTransform>("_placementHint").gameObject.activeSelf,Is.False);
            Snapshot("Heal");
            Call("CloseFormation");
            Check(hurt,enemy);
            Assert.That(origin.gameObject.activeSelf,Is.False);
            Assert.That(_run.HasPlacements,Is.False);
            _run.Fight();
            Assert.That((bool)Call("ReusePreparedArmy"),Is.True);
            Assert.That(_run.Units.All(u=>Part<SiegeLifeBar>(u,"Bar").enabled),Is.True);
            Assert.That(Visible(hurt),Is.True);
        }

        [TestCase(10)]
        [TestCase(20)]
        [TestCase(40)]
        public void BatWingsAndCrownHaveSpaceBelowTheWarning(int wave)
        {
            Stat(_run,"Wave",wave);
            var bat=Spawn("s2",92,32);
            var fire=Spawn("s5",160,104);
            var king=Spawn("king",301,68);
            Draw();
            var speech=Get<RectTransform>("_eliteSpeech");
            var tail=(RectTransform)speech.Find("EliteSpeechTail");
            var root=Get<RectTransform>("_root");
            float tailBottom=root.InverseTransformPoint(tail.TransformPoint(Vector2.down*(tail.rect.height/2))).y;
            var crown=Part<Image>(king,"Figure").rectTransform;
            // In all four original idle cells, the highest crown pixel starts at row 12 of 64.
            float crownTop=root.InverseTransformPoint(crown.TransformPoint(Vector2.up*(crown.rect.height*52/64))).y;
            Assert.That(tailBottom-crownTop,Is.GreaterThan(16),"Space above the king's crown");
            Assert.That(speech.anchoredPosition.y+speech.rect.yMax,Is.LessThan(450-196));
            foreach (var unit in new[]{bat,fire})
            {
                var body=Part<Image>(unit,"Figure").rectTransform;
                var actor=Part<RectTransform>(unit,"Root");
                var hit=Part<Image>(unit,"HitArea").rectTransform;
                Assert.That(body.localScale.x,Is.GreaterThan(unit==bat ? 1.3f : 1.2f));
                Assert.That(body.pivot,Is.EqualTo(new Vector2(.5f,0)));
                Assert.That(hit.sizeDelta.x,Is.EqualTo(actor.sizeDelta.x*.86f).Within(.01f));
                Assert.That(hit.sizeDelta.y,Is.EqualTo(actor.sizeDelta.y*.9f).Within(.01f));
                Assert.That(actor.anchoredPosition.y-actor.sizeDelta.y/2,Is.EqualTo(Local(unit.X,unit.Y).y).Within(.01f));
            }
            Snapshot("King"+wave);
            Set("_fxTime",4f);
            Call("Animate");
            Assert.That(speech.gameObject.activeSelf,Is.False);
        }

        [Test]
        public void AlliedFlameOutlinesTheRealTargetsAcrossTheFilledEnemyFan()
        {
            Stat(_run,"Wave",20);
            var dragon=Spawn("s7",91,68);
            Spawn("s2",177,106);
            Spawn("king",301,68);
            Spawn("knight",326,58);
            Spawn("mage",349,73);
            Spawn("guard",344,120);
            Draw();
            var hit=Part<Image>(dragon,"HitArea").gameObject;
            var p=ScreenAt(dragon.X,dragon.Y,20);
            var input=new PointerEventData(EventSystem.current) { pointerId=_touch ? 0 : -1,
                position=p,pressPosition=p,button=PointerEventData.InputButton.Left };
            var speech=Get<RectTransform>("_eliteSpeech");
            float started=Get<float>("_speechStart");
            Assert.That(speech.gameObject.activeSelf,Is.True);
            ExecuteEvents.Execute(hit,input,ExecuteEvents.pointerDownHandler);
            Assert.That(speech.gameObject.activeSelf,Is.False);
            Call("Animate");
            Assert.That(speech.gameObject.activeSelf,Is.False);
            var plan=Get<SiegeTactic>("_heldTactic");
            Assert.That(plan.Count,Is.GreaterThan(0));
            var enemy=Get<SiegeVeteranZone>("_veteranPreview");
            var outline=Get<SiegeTacticGlyph>("_tacticGround");
            var targets=Get<SiegeTacticGlyph>("_tacticMarks");
            Assert.That(Vertices(enemy).Any(v=>v.color.r>200 && v.color.g<50 && v.color.a<150),Is.True);
            Assert.That(outline.transform.parent.GetSiblingIndex(),Is.GreaterThan(enemy.transform.parent.GetSiblingIndex()));
            Assert.That(outline.transform.parent.GetSiblingIndex(),Is.LessThan(Get<RectTransform>("_field").GetSiblingIndex()));
            var rim=Vertices(outline);
            Assert.That(rim.All(v=>v.color.a>=54),Is.True,"Unexpected translucent flame fill");
            var marks=Vertices(targets);
            var gold=new Color32(255,211,111,255);
            Assert.That(marks.Count(v=>v.color.Equals(gold)),Is.EqualTo(6*plan.Count));
            Assert.That(marks.Count,Is.EqualTo(18*plan.Count),"Only one three-layer diamond per target");
            var spots=Glyph<Vector2[]>(outline,"_spots");
            for (int i=0;i<plan.Count;i++)
                Assert.That(spots[i],Is.EqualTo(Local(plan.TargetX(i),plan.TargetY(i))));
            Snapshot("CrossedFans");
            ExecuteEvents.Execute(hit,input,ExecuteEvents.pointerUpHandler);
            Assert.That(outline.isActiveAndEnabled || targets.isActiveAndEnabled,Is.False);
            Call("Animate");
            Assert.That(speech.gameObject.activeSelf,Is.True);
            Assert.That(Get<float>("_speechStart"),Is.EqualTo(started));
        }
    }
}
