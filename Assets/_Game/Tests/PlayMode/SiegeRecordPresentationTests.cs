using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Json;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeRecordPresentationTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static bool Touch => UnityEngine.Application.isMobilePlatform ||
            System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private SiegeScreen _screen;
        private Canvas _canvas;
        private SiegeRun _run;
        private void Set(string key,object value) => typeof(SiegeScreen).GetField(key,Private).SetValue(_screen,value);
        private T Get<T>(string key) => (T)typeof(SiegeScreen).GetField(key,Private).GetValue(_screen);
        private void Call(string key,params object[] args) => typeof(SiegeScreen).GetMethod(key,Private).Invoke(_screen,args);
        private object Sim(string key,params object[] args) => typeof(SiegeRun).GetMethod(key,Private).Invoke(_run,args);
        private static void Assign(object item,string key,object value) =>
            item.GetType().GetProperty(key,Private|BindingFlags.Public).SetValue(item,value);
        private static void Total(SiegeUnit ally,string name,int value) =>
            typeof(SiegeUnit).GetField(name,Private).SetValue(ally,value);
        private SiegeUnit Spawn(string key) => (SiegeUnit)Sim("Spawn",key,-1);
        private RectTransform Find(string name) =>
            _canvas.GetComponentsInChildren<RectTransform>().Single(r=>r.name==name);
        private string Text(string name) => Find(name).GetComponent<TMP_Text>().text;
        private void Press(string name) => Find(name).GetComponent<Button>().onClick.Invoke();
        private void Capture(string panel,string name) =>
            SiegeVeteranReportTests.CapturePanel(_screen,_canvas,Find(panel),"Records32-"+name);

        [SetUp]
        public void Start()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Isolate player saves and external sharing.");
            var host=new GameObject("Result and archive fixture");
            if (!Object.FindAnyObjectByType<AudioListener>()) host.AddComponent<AudioListener>();
            _screen=host.AddComponent<SiegeScreen>();
            _canvas=host.GetComponentInChildren<Canvas>();
            Set("_desktop",!Touch);
            Set("_coach",false);
            Set("_sound",false);
            Set("_music",false);
            Call("Fit");
            _run=SiegeRun.Create(7,Get<string>("_json")).EnableAdventures().EnableVeterans();
            _run.Choose(_run.Offer[0]);
        }

        [TearDown]
        public void Stop()
        {
            if (_screen) Object.DestroyImmediate(_screen.gameObject);
        }

        private static SiegeHistory Reload(SiegeHistory history)
        {
            Assert.That(history.IsValid(),Is.True);
            var serializer=new DataContractJsonSerializer(typeof(SiegeHistory));
            using var stream=new MemoryStream();
            serializer.WriteObject(stream,history);
            stream.Position=0;
            var copy=(SiegeHistory)serializer.ReadObject(stream);
            Assert.That(copy.IsValid(),Is.True);
            return copy;
        }

        [TestCase(26,"전체 회복 가능")]
        [TestCase(27,"사용 예약 가능")]
        [TestCase(28,"사용 예약 가능")]
        [TestCase(29,"위치를 바꿀 수 있어요")]
        public void ReviewUsesTheActualCasualtyAndOnlyAvailablePreparationActions(int wave,string expected)
        {
            Assign(_run,"Wave",wave);
            Sim("BeginWave");
            _run.Reveal(-1);
            Assert.That(_run.Phase,Is.EqualTo("prepare"));
            ((List<int>)_run.Relics).Clear();
            ((List<SiegeUnit>)_run.Units).Clear();
            ((List<SiegeUnit>)_run.Participants).Clear();
            var twin=Spawn("h0");
            var fallen=Spawn("h0");
            var mage=Spawn("mage");
            Assign(twin,"Hp",2);
            Assign(twin,"PosX",89d);
            Assign(twin,"PosY",24d);
            Assign(fallen,"PosX",196d);
            Assign(fallen,"PosY",105d);
            if (wave!=29) Assign(fallen,"Hp",1);
            Assign(mage,"PosX",364d);
            Assign(mage,"PosY",68d);
            Assign(mage,"Damage",20000d);
            Assign(_run,"Mana",_run.HealCost-(wave==27 ? 1 : 0));
            if (wave==28) typeof(SiegeRun).GetField("_healLockUntil",Private).SetValue(_run,wave);
            if (wave==29) Assert.That(_run.TogglePotionReservation(0),Is.True);
            int startingHp=fallen.Hp;
            _run.Fight();
            Sim("Strike",mage,fallen);
            Sim("Strike",mage,twin);
            Assign(_run,"Mana",152); // Later mana cannot buy a heal before the battle.
            Sim("FinishWave");
            Assert.That(_run.Phase,Is.EqualTo("lost"));
            Assert.That(_run.LastBattle.FirstDeathId,Is.EqualTo(fallen.Id));
            Assert.That(_run.LastBattle.CanHeal,Is.EqualTo(wave==26 || wave==29));
            Set("_run",_run);
            Call("Redraw");
            string facts=$"시작 체력 {startingHp:N0}/{fallen.MaxHp:N0}     왕실 마법사의 공격";
            Assert.That(Text("DefeatAdvice"),Does.Contain(facts).And.Contain(expected));
            Assert.That(Text("DefeatAdvice"),Does.Not.Contain("·"));
            if (wave==26) Capture("ResultHonors","Loss");
            var history=Reload(Get<SiegeHistory>("_history"));
            Call("ReturnToTitle");
            Set("_history",history);
            Call("OpenHistory");
            Press("전적 1");
            Press("마지막 전투");
            Assert.That(Text("ReviewFirstHit"),Is.EqualTo(facts));
            Assert.That(Text("ReviewPotions"),Does.EndWith(wave==29 ? "1병" : "0병"));
            Assert.That(Text("ReviewSummary"),Does.Contain(expected));
            Assert.That(Text("ReviewSummary").Contains("전체 회복"),Is.EqualTo(wave==26));
            Capture("Archive","Loss"+wave);
            Assert.That(Find("ReviewFirstHit").GetComponent<TMP_Text>().textInfo.lineCount,Is.EqualTo(1));
        }

        [Test]
        public void ReviveFitsTheLongestFighterNameAndFourDigitStartingHp()
        {
            _run.EnableMobileRewards();
            _run.Reveal(-1);
            ((List<int>)_run.Relics).Clear();
            ((List<SiegeUnit>)_run.Units).Clear();
            ((List<SiegeUnit>)_run.Participants).Clear();
            var dragon=Spawn("c7");
            var mage=Spawn("mage");
            Assign(dragon,"MaxHp",9999);
            Assign(dragon,"Hp",9988);
            Assign(dragon,"PosX",132d);
            Assign(dragon,"PosY",68d);
            Assign(mage,"PosX",355d);
            Assign(mage,"PosY",68d);
            Assign(mage,"Damage",100000d);
            _run.Fight();
            Assign(dragon,"Revived",true);
            Sim("Strike",mage,dragon);
            Sim("FinishWave");
            Assert.That(_run.CanMobileRevive,Is.True);
            Set("_run",_run);
            Call("Redraw");
            Capture("MobileRevive","Revive");
            Assert.That(Text("FirstLoss"),Does.Contain("언데드 드래곤").And.Contain("시작 체력 9988/9999")
                .And.Contain("왕실 마법사 공격"));
            Assert.That(Find("FirstLoss").GetComponent<TMP_Text>().textInfo.lineCount,Is.EqualTo(1));
            Assert.That(Get<SiegeHistory>("_history").Records,Is.Empty);
        }

        [TestCase(1,1,false)]
        [TestCase(2,2,false)]
        [TestCase(2,2,true)]
        [TestCase(4,4,false)]
        [TestCase(100,4,true)]
        public void ResultAndShareKeepOnePortraitPerWinningIndividual(int army,int portraits,bool trigger)
        {
            var first=Spawn("c7");
            Total(first,"Dealt",61001);
            Total(first,"Taken",300);
            Total(first,"Blocked",300);
            Assign(first,"BestSurvival",army==1 ? 50 : 20);
            if (army>=2)
            {
                var twin=Spawn("c7");
                Total(twin,"Dealt",61001);
                Total(twin,"Taken",600);
                Assign(twin,"BestSurvival",48);
            }
            if (army>=4)
            {
                Total(Spawn("s9"),"Dealt",61201);
                Total(Spawn("d9"),"Blocked",54321);
                for (int i=4;i<army;i++) Spawn("h0");
            }
            var relics=(List<int>)_run.Relics;
            relics.Clear();
            relics.AddRange(Enumerable.Range(0,15));
            Assign(_run,"Wave",50);
            Assign(_run,"Phase","won");
            Assign(_run,"BestHandRank",9);
            Set("_run",_run);
            var counts=new int[60];
            if (trigger) counts[2]=counts[5]=3;
            Call("RestoreHonorRelics",counts);
            Call("Redraw");
            Call("Redraw");
            var history=Get<SiegeHistory>("_history");
            var record=history.Records.Single();
            Assert.That(record.Survivors,Is.EqualTo(army));
            Assert.That(record.Mvp.Id,Is.EqualTo(first.Id));
            var panel=Find("ResultHonors");
            Assert.That(panel.Find("ResultTreasure")!=null,Is.EqualTo(trigger));
            if (trigger) Assert.That(panel.Find("ResultTreasure/HonorName").GetComponent<TMP_Text>().text,
                Is.EqualTo("회귀의 모래시계"));
            string name="Win"+army+(trigger ? "Relic" : "");
            Capture("ResultHonors",name);
            void Check(Transform root)
            {
                var children=root.GetComponentsInChildren<RectTransform>();
                Assert.That(children.Count(t=>t.name.StartsWith("Units/")),Is.EqualTo(portraits));
                Assert.That(children.Count(t=>t.name=="Units/c7"),Is.EqualTo(army==1 ? 1 : 2));
                Assert.That(children.Count(t=>t.name.EndsWith("Medal")),Is.EqualTo(4));
                var hero=root.Find("JourneyMvp");
                Assert.That(hero.Find("JourneySurvivorMedal")!=null,Is.EqualTo(army==1));
                Assert.That(hero.Find("ResultAttackMedal")!=null,Is.EqualTo(army<=2));
                Assert.That(hero.Find("ResultTankMedal")!=null,Is.EqualTo(army<=2));
                var labels=root.GetComponentsInChildren<TMP_Text>();
                foreach (var text in labels)
                {
                    text.ForceMeshUpdate();
                    Assert.That(text.isTextOverflowing || text.isTextTruncated,Is.False,text.name+" "+text.text);
                }
                var lines=labels.Select(t=>t.text).ToArray();
                Assert.That(lines,Has.Member($"기여도 {61601:N0}"));
                Assert.That(lines,Has.Member($"준 피해 {(army<=2 ? 61001 : 61201):N0}"));
                bool narrow=trigger && portraits==4 && root==panel;
                Assert.That(lines,Has.Member((narrow ? "합계 " : "피격 + 방어 ")+(army<=2 ? 600 : 54321).ToString("N0")));
                Assert.That(lines,Has.Member((army==1 ? 50 : 48)+"라운드"));
                Assert.That(lines.Any(line=>line.Contains("연속 생존")),Is.False);
                Assert.That(lines.All(t=>!t.Contains("기록 없음")),Is.True);
            }
            Check(panel);
            var card=(RectTransform)new GameObject("Result card",typeof(RectTransform)).transform;
            card.SetParent(_canvas.transform,false);
            card.sizeDelta=new Vector2(1280,720);
            Call("DrawShareCard",card,Reload(history).Records.Single());
            Canvas.ForceUpdateCanvases();
            Check(card.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="ShareHonors"));
            card.gameObject.SetActive(false);
            Press("결과 공유");
            if (SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
            {
                var frame=Get<Texture2D>("_shareImage");
                Assert.That(frame,Is.Not.Null);
                File.WriteAllBytes(Path.Combine(UnityEngine.Application.dataPath,"../Logs",
                    (Touch ? "Touch" : "")+"Records32-Card"+name+".png"),frame.EncodeToPNG());
            }
            Press("닫기");
            Assert.That(history.Records.Single(),Is.SameAs(record));
            if (army!=1) return;
            Press("타이틀");
            Call("OpenHistory");
            Press("전적 1");
            Press("모험 기록");
            Assert.That(Find("Archive").GetComponentsInChildren<RectTransform>().Count(t=>t.name=="Units/c7"),
                Is.EqualTo(1));
            Capture("Archive","SingleJourney");
        }

        [Test]
        public void ReloadedFiftyRecordsKeepChoicesAndOnlyHighlightTheActualChange()
        {
            const string old="{\"EndedTicks\":1,\"Difficulty\":0,\"Won\":false,\"Wave\":2,\"CastleHp\":0,"+
                "\"PotionDamage\":0,\"Relics\":[],\"Fighters\":[]}";
            string rows="{\"Version\":1,\"Records\":["+string.Join(",",Enumerable.Repeat(old,50))+"]}";
            using var input=new MemoryStream(System.Text.Encoding.UTF8.GetBytes(rows));
            var history=(SiegeHistory)new DataContractJsonSerializer(typeof(SiegeHistory)).ReadObject(input);
            var ids=(int[])typeof(SiegeRun).GetField("_eventIds",Private).GetValue(_run);
            new[]{2,20,7,10,9}.CopyTo(ids,0);
            for (int i=0;i<ids.Length;i++)
            {
                Assign(_run,"Wave",_run.EventWave(i));
                Assert.That(_run.ResolveEvent(i==1 ? 3 : 0),Is.True);
            }
            Assign(_run,"Wave",50);
            Assign(_run,"Phase","won");
            Assign(_run,"BestHandRank",9);
            _run.MagicUses[0]=10;
            Spawn("c7");
            Assert.That(history.Add(_run,System.DateTime.Now),Is.True);
            history=Reload(history);
            Assert.That(history.Records.Count,Is.EqualTo(50));
            Assert.That(history.Records.Skip(1).All(r=>!r.HasJourney && r.LastBattle==null),Is.True);
            Set("_history",history);
            Call("OpenHistory");
            Press("전적 1");
            Press("모험 기록");
            Capture("Archive","Reload");
            var visits=history.Records[0].Visits;
            Assert.That(visits[1].Passed,Is.True);
            var passed=Find("JourneyVisit1").GetComponentsInChildren<TMP_Text>();
            CollectionAssert.AreEqual(new[]{"19라운드","고블린의 야바위","지나침"},passed.Select(t=>t.text));
            Assert.That(passed.Select(t=>t.rectTransform.anchoredPosition.y).Distinct().Count(),Is.EqualTo(1));
            Assert.That(visits[1].Option,Is.EqualTo("지나가기"));
            Assert.That(visits[1].Result,Is.EqualTo("지나감"));
            string Outcome(int i) => Find("JourneyVisit"+i).Find("VisitResult").GetComponent<TMP_Text>().text;
            Assert.That(Outcome(2),Does.Contain("<color=#FFAD9C>+1</color>"));
            Assert.That(Outcome(3),Does.Contain("<color=#8EEAC1>+30</color>"));
            Assert.That(Outcome(4),Does.StartWith("49라운드").And.Contain("<color=#FFAD9C>+20</color>"));
            Assert.That(Text("JourneyCard0"),Does.EndWith("10회"));
            Press("돌아가기");
            Press("목록");
            Press("전적 2");
            Assert.That(Find("Archive").Find("모험 기록"),Is.Null);
            Assert.That(Find("Archive").Find("마지막 전투"),Is.Null);
        }
    }
}
