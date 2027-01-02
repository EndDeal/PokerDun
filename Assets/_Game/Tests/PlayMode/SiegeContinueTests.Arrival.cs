using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed partial class SiegeContinueTests
    {
        [TestCase('h',8,.27f),TestCase('h',9,.27f)]
        [TestCase('c',8,.41f),TestCase('c',9,.41f)]
        [TestCase('d',8,.32f),TestCase('d',9,.32f)]
        [TestCase('s',8,.36f),TestCase('s',9,.36f)]
        public void V37ClanArrival(char suit,int rank,float impact)
        {
            var run=SiegeRun.Create(5,Get<string>("_json"));
            run.Choose(13);
            var hand=(rank==9 ? "TJQKA" : "6789T").Select(c=>c.ToString()+suit).ToArray();
            typeof(SiegeRun).GetField("_hand",Private).SetValue(run,hand);
            Set("_run",run);
            Call("Redraw");
            Call("Reveal",-1);
            string key=suit.ToString()+rank;
            Assert.That(run.Summons[0],Is.EqualTo(key));
            var army=run.Units.Select(u=>(u.Id,u.X,u.Y,u.Hp)).ToArray();
            Assert.That(Get<float>("_summonAt")-Get<float>("_arrivalStart"),Is.EqualTo(3.4f).Within(.005f));
            Assert.That(Get<float>("_finishAt"),Is.EqualTo(1.86f).Within(.005f));
            Call("DismissResult");
            var fx=Get<SiegeAscension>("_ascension");
            var crest=Get<RectTransform>("_arrivalCrest");
            var hero=Get<Image>("_hero");
            var origin=Get<RectTransform>("_stageSeal").anchoredPosition;
            var target=Get<RectTransform>("_field").Find(key+"/UnitInfo").GetComponent<Image>();
            Assert.That(fx.name,Is.EqualTo("Ascension"+key));
            Assert.That(fx.raycastTarget || hero.raycastTarget || target.raycastTarget,Is.False);
            Assert.That(crest.Find("CrownInlay")!=null,Is.EqualTo(rank==9));
            string symbol="Relics/Suit"+"hcds".IndexOf(suit);
            Assert.That(crest.Cast<Transform>().Count(t=>t.name==symbol),Is.EqualTo(5));
            Assert.That(crest.GetComponentsInChildren<Graphic>().Any(g=>g.raycastTarget),Is.False);
            Assert.That(hero.rectTransform.childCount,Is.Zero,"Keep the body silhouette free");

            Vector2 At(float age)
            {
                Set("_summonAt",Time.unscaledTime-.22f-age);
                Call("AdvanceSummon");
                Canvas.ForceUpdateCanvases();
                return hero.rectTransform.anchoredPosition-origin-Vector2.up*hero.rectTransform.sizeDelta.y*.5f;
            }

            var before=At(impact-.09f);
            Assert.That(hero.sprite.rect.x,Is.EqualTo(2*hero.sprite.rect.width));
            if (rank==9) Capture("V37Arrival-"+key+"-Windup");
            var after=At(impact+.075f);
            Assert.That(hero.sprite.rect.x,Is.EqualTo(3*hero.sprite.rect.width));
            Assert.That(hero.color.a,Is.GreaterThan(.95f));
            var mesh=fx.canvasRenderer.GetMesh();
            Assert.That(mesh.vertexCount,Is.InRange(104,1800));
            Assert.That(mesh.bounds.min.y,Is.GreaterThan(-55),"Keep the royal caption clear");
            Assert.That(mesh.bounds.max.y,Is.LessThan(crest.anchoredPosition.y-35));
            Assert.That(mesh.bounds.max.x,Is.LessThan(220));
            Assert.That(mesh.bounds.min.x,Is.GreaterThan(-220));
            switch (suit)
            {
                case 'h':
                    Assert.That(after.x-before.x,Is.GreaterThan(29));
                    Assert.That(before.y-after.y,Is.GreaterThan(18));
                    Assert.That(mesh.bounds.min.x,Is.Positive,"Rake in front of the leading paw");
                    break;
                case 'c':
                    Assert.That(after.y-before.y,Is.GreaterThan(6));
                    Assert.That(mesh.vertices.All(p=>Mathf.Abs(p.x)>48),Is.True,"Open space for the staff");
                    break;
                case 'd':
                    Assert.That(before.y-after.y,Is.GreaterThan(13));
                    Assert.That(mesh.bounds.min.y,Is.Negative);
                    Assert.That(mesh.bounds.max.y,Is.LessThan(100),"Fissures and stone chips stay low");
                    break;
                case 's':
                    Assert.That(before.y-after.y,Is.GreaterThan(14));
                    Assert.That(mesh.bounds.size.x,Is.GreaterThan(300));
                    Assert.That(mesh.colors32.All(c=>c.a<240),Is.True,"Translucent shadow");
                    break;
            }
            Capture("V37Arrival-"+key);
            At(.74f);
            Assert.That(fx.canvasRenderer.GetMesh()?.vertexCount ?? 0,Is.Zero,"Clear the floor before travel");
            At(1.15f);
            Assert.That(hero.enabled,Is.False);
            Assert.That(target.raycastTarget,Is.True);
            At(1.66f);
            Assert.That(fx.gameObject.activeInHierarchy || crest.gameObject.activeInHierarchy,Is.False);
            Assert.That(Find("전투 시작").IsInteractable(),Is.True);
            Assert.That(run.Phase,Is.EqualTo("prepare"));
            Assert.That(run.Units.Select(u=>(u.Id,u.X,u.Y,u.Hp)),Is.EqualTo(army));
        }
    }
}
