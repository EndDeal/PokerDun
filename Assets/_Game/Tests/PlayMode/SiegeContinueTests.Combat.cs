using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed partial class SiegeContinueTests
    {
        private TMP_Text ValueOnRow(int index,string value)
        {
            var row=Get<RectTransform>("_contributionPanel").GetComponentsInChildren<RectTransform>()
                .Single(t=>t.name=="ContributionRow"+index);
            return row.Find(value).GetComponent<TMP_Text>();
        }

        [TestCase(10)]
        [TestCase(15)]
        public void V32ResumingAfterAnOpeningStrikeDoesNotReplayItsSound(int wave)
        {
            BindCampaign(ToDeployment(wave));
            Call("BeginBattle");
            Run.Tick(.1f);
            int state=Run.VolleyActive ? Run.VolleyState : Run.EliteStrikeState;
            Assert.That(state, Is.EqualTo(1));
            // This synchronous fixture normally disables the screen to control simulation time.
            // A disabled screen must drop pending impacts, so test the live audio path here.
            Assert.That(AudioListener.volume,Is.Zero);
            _screen.enabled=true;
            Set("_sound",true);
            Call("LateUpdate");
            string cue=wave==10 ? "FirstSlash" : "Bolt";
            Assert.That(Get<AudioSource[]>("_voices").Count(v=>v.clip && v.clip.name==cue),Is.EqualTo(1));
            string timer=wave==10 ? "_duckUntil" : "_nextCombatSound";
            Assert.That(Get<float>(timer),Is.Positive,"New battle still announces its opening");
            SaveTitle();
            Tap("이어하기");
            Assert.That(Get<bool>("_paused"),Is.True);
            Call("LateUpdate");
            Assert.That(Get<int>("_heardEliteStrike"),Is.EqualTo(state));
            Assert.That(Get<float>(timer),Is.Zero,"Restored opening must stay silent");
            Call("TogglePause");
            Call("LateUpdate");
            Assert.That(Get<float>(timer),Is.Zero,"First live frame must not repeat the opening either");
        }

        [Test]
        public void V29ContributionCountsActualDamageAndRestoresPausedBattle()
        {
            var run=ToDeployment(9);
            BindCampaign(run);
            var before=run.Participants.ToDictionary(u=>u.Id,u=>(u.DamageDealt,Tank:u.DamageTaken+u.DamageBlocked));
            Call("BeginBattle");
            for (int i=0;i<130 && run.Phase=="battle";i++)
            {
                run.Tick(1f/72);
                if (run.Participants.Any(u=>u.DamageDealt>before.GetValueOrDefault(u.Id).DamageDealt) &&
                    run.Participants.Any(u=>u.DamageTaken+u.DamageBlocked>before.GetValueOrDefault(u.Id).Tank)) break;
            }
            Assert.That(run.Phase,Is.EqualTo("battle"));
            int steps=run.BattleSteps;
            int atk=run.Participants.Max(u=>u.DamageDealt-before.GetValueOrDefault(u.Id).DamageDealt);
            int tank=run.Participants.Max(u=>u.DamageTaken+u.DamageBlocked-before.GetValueOrDefault(u.Id).Tank);
            Assert.That(atk,Is.Positive);
            Assert.That(tank,Is.Positive);
            Assert.That(Find("기여도"),Is.Null);
            Tap("일시정지");
            Tap("기여도");
            Assert.That(ValueOnRow(0,"AttackValue").text,Is.EqualTo(atk.ToString("N0")));
            Tap("받은 피해 + 막은 피해");
            Assert.That(ValueOnRow(0,"TankValue").text,Is.EqualTo(tank.ToString("N0")));
            Tap("이번 판");
            Assert.That(ValueOnRow(0,"TankValue").text,
                Is.EqualTo(run.Participants.Max(u=>u.DamageTaken+u.DamageBlocked).ToString("N0")));
            Tap("준 피해");
            Assert.That(ValueOnRow(0,"AttackValue").text,Is.EqualTo(run.Participants.Max(u=>u.DamageDealt).ToString("N0")));
            Capture("V29Contributions");
            var board=Get<RectTransform>("_contributionPanel");
            foreach (var text in board.GetComponentsInChildren<TMP_Text>())
            {
                text.ForceMeshUpdate();
                Assert.That(text.isTextOverflowing || text.isTextTruncated,Is.False,text.text);
            }
            Tap("다음");
            Assert.That(ValueOnRow(5,"AttackValue"),Is.Not.Null);
            Tap("이전");
            Tap("닫기");
            Assert.That(Get<bool>("_paused"),Is.True);
            Assert.That(Run.BattleSteps,Is.EqualTo(steps));
            Tap("1배속");
            Tap("2배속");
            Tap("3배속");
            SaveTitle();
            Tap("이어하기");
            Assert.That(Get<bool>("_paused"),Is.True);
            Assert.That(Get<int>("_speed"),Is.EqualTo(4));
            Assert.That(Run.BattleSteps,Is.EqualTo(steps));
            Tap("기여도");
            Assert.That(ValueOnRow(0,"AttackValue").text,Is.EqualTo(atk.ToString("N0")));
            Tap("기여도에서 전투 재개");
            Assert.That(Get<bool>("_paused"),Is.False);
            Tap("4배속");
            Assert.That(Get<int>("_speed"),Is.EqualTo(1));
            Assert.That(Run.BattleSteps,Is.EqualTo(steps));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void V29SpeedOnlyChangesTimeToTheSameBattleResult(int speed)
        {
            var reference=ToDeployment(9);
            var test=ToDeployment(9);
            BindCampaign(test);
            Call("BeginBattle");
            reference.Fight();
            for(int i=1;i<speed;i++) Tap(i+"배속");
            Assert.That(Get<int>("_speed"),Is.EqualTo(speed));
            reference.Tick(120);
            for(int i=0;i<8000 && test.Phase=="battle";i++) test.Tick(Get<int>("_speed")/60f);
            Assert.That((test.Phase,test.Wave,test.Mana),Is.EqualTo((reference.Phase,reference.Wave,reference.Mana)));
            Assert.That(test.Participants.Select(u=>(u.Key,u.Hp,u.DamageDealt,u.DamageTaken,u.DamageBlocked,u.Survived)),
                Is.EqualTo(reference.Participants.Select(u=>(u.Key,u.Hp,u.DamageDealt,u.DamageTaken,u.DamageBlocked,u.Survived))));
        }

        [TestCase('h',8)]
        [TestCase('c',8)]
        [TestCase('d',8)]
        [TestCase('s',8)]
        [TestCase('h',9)]
        [TestCase('c',9)]
        [TestCase('d',9)]
        [TestCase('s',9)]
        public void V29RareEntranceUsesTheSummonedClanAndCleansUp(char suit,int rank)
        {
            var run=SiegeRun.Create(5,Get<string>("_json"));
            run.Choose(13);
            var hand=(rank==9 ? "TJQKA" : "6789T").Select(c=>c.ToString()+suit).ToArray();
            typeof(SiegeRun).GetField("_hand",Private).SetValue(run,hand);
            Set("_run",run);
            Call("Redraw");
            Call("Reveal",-1);
            Assert.That(run.Rank,Is.EqualTo(rank));
            Assert.That(run.Summons[0],Is.EqualTo(suit.ToString()+rank));
            Set("_summonAt",Time.unscaledTime-.70f);
            Call("AdvanceSummon");
            var view=Get<RectTransform>("_conjureFloor").Find("SealLight/Ascension"+run.Summons[0]);
            Assert.That(view,Is.Not.Null);
            Assert.That(view.GetComponent<Graphic>().raycastTarget,Is.False);
            Assert.That(view.GetComponentInParent<CanvasGroup>().alpha,Is.GreaterThan(.9f));
            Canvas.ForceUpdateCanvases();
            Assert.That(view.GetComponent<CanvasRenderer>(),Is.Not.Null);
            Assert.That(view.GetComponent<CanvasRenderer>().GetMesh().vertexCount,Is.GreaterThan(100));
            Capture("V29Arrival-"+run.Summons[0]);
            Set("_summonAt",Time.unscaledTime-5);
            Call("AdvanceSummon");
            Assert.That(view.gameObject.activeInHierarchy,Is.False);
            Assert.That(run.Phase,Is.EqualTo("prepare"));
            Assert.That(Find("전투 시작").IsInteractable(),Is.True);
        }
    }
}
