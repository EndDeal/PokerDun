using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed partial class SiegeContinueTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static bool Touch => UnityEngine.Application.isMobilePlatform ||
            Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private GameObject _host;
        private SiegeScreen _screen;
        private string _path;
        private Canvas _canvas;
        private SiegeRun Run => Get<SiegeRun>("_run");

        private void Set(string key,object value) => typeof(SiegeScreen).GetField(key, Private).SetValue(_screen,value);
        private T Get<T>(string key) => (T)typeof(SiegeScreen).GetField(key, Private).GetValue(_screen);
        private object Call(string method,params object[] args) => typeof(SiegeScreen).GetMethod(method, Private).Invoke(_screen,args);
        private Button Find(string name) => _canvas.GetComponentsInChildren<Button>().SingleOrDefault(b=>b.name==name);

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Isolate automatic saves.");
            _path=Path.Combine(UnityEngine.Application.temporaryCachePath,Guid.NewGuid()+".test-run");
            Create();
        }

        private void Create()
        {
            _host = new GameObject("Resume test");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen=_host.AddComponent<SiegeScreen>();
            _screen.enabled=false;
            _canvas=_host.GetComponentInChildren<Canvas>();
            Set("_desktop",!Touch);
            Set("_practiceDone",true);
            Set("_learned",true);
            Call("OpenProgress",_path);
            Call("Fit");
            Call("Redraw");
        }

        private void Tap(string name)
        {
            var b=Find(name);
            Assert.That(b,Is.Not.Null,name);
            Assert.That(b.IsInteractable(),Is.True,name);
            b.onClick.Invoke();
            Assert.That(Get<bool>("_screenRecovery"),Is.False);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_host);
            yield return null;
            foreach(string suffix in new[]{"",".bak",".tmp"}) File.Delete(_path+suffix);
        }

        private void Start()
        {
            Tap("게임 시작");
            Call("StartDifficulty",0);
            Assert.That(Run.Phase,Is.EqualTo("offer"));
            Call("ChooseOffer",Run.Offer[0]);
        }

        private void SaveTitle()
        {
            Tap("설정");
            Tap("저장하고 타이틀로");
            Assert.That(Run,Is.Null);
            Assert.That(File.Exists(_path),Is.True);
            Assert.That(Find("이어하기"),Is.Not.Null);
        }

        [Test]
        public void BackOpensQuitFromTitleAndFreezesBattleUntilDismissed()
        {
            var settings=InputSystem.settings;
            var oldInput=settings.editorInputBehaviorInPlayMode;
            var oldBackground=settings.backgroundBehavior;
            settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard=InputSystem.AddDevice<Keyboard>();
            void Back(bool quick=false)
            {
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));
                if (quick) InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                InputSystem.Update();
                keyboard.MakeCurrent();
                Call("Update");
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                InputSystem.Update();
                Assert.That(Get<bool>("_screenRecovery"),Is.False);
            }
            try
            {
                // A newly connected Android keyboard can report both edges before the first Update.
                Back(true);
                Assert.That(Find("종료"),Is.Not.Null);
                Back(true);
                Assert.That(Find("게임 시작"),Is.Not.Null);
                Tap("게임 시작");
                Back();
                Assert.That(Find("게임 시작"),Is.Not.Null);
                Back();
                Assert.That(Find("종료").IsInteractable(),Is.True);
                Capture("QuitTitle");
                Back();
                Assert.That(Find("게임 시작"),Is.Not.Null);
                Start();
                Back();
                Assert.That(Find("게임 종료").IsInteractable(),Is.True);
                Back();
                Call("Reveal",-1);
                Call("EndSummon");
                Call("BeginBattle");
                Run.Tick(.47f);
                int steps=Run.BattleSteps;
                Back();
                Assert.That(Find("저장하고 타이틀로"),Is.Not.Null);
                Capture("ExitMenu");
                Tap("게임 종료");
                Assert.That(Get<bool>("_progressFailed"),Is.False);
                Assert.That(File.Exists(_path),Is.True);
                Assert.That(Find("종료").IsInteractable(),Is.True);
                Capture("QuitBattle");
                Back();
                Assert.That(Find("게임 종료"),Is.Not.Null);
                Back();
                Assert.That(Find("닫기"),Is.Null);
                Assert.That(Run.BattleSteps,Is.EqualTo(steps));
                Assert.That(Get<bool>("_paused"),Is.False);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                settings.editorInputBehaviorInPlayMode=oldInput;
                settings.backgroundBehavior=oldBackground;
            }
        }

        [Test]
        public void PartlyRevealedCardsSurvivePracticeAndCancelledReplacement()
        {
            Start();
            Call("Reveal",2);
            Call("Reveal",4);
            var bytes=Run.CaptureProgress();
            SaveTitle();
            Capture("Title");
            Tap("연습 전투");
            Assert.That(Run.IsPractice,Is.True);
            Call("OnApplicationPause",true);
            Call("ReturnToTitle");
            Tap("새 게임");
            Call("StartDifficulty",0);
            Assert.That(Run,Is.Null);
            Capture("Replace");
            Tap("취소");
            Call("CloseArchive");
            Tap("이어하기");
            Assert.That(Run.CaptureProgress(),Is.EqualTo(bytes));
            Assert.That(Run.Cards.Count(c=>c!=null),Is.EqualTo(2));
            Capture("Cards");
            SaveTitle();
            Tap("새 게임");
            Call("StartDifficulty",0);
            Tap("새로 시작");
            Assert.That(Run.Phase,Is.EqualTo("offer"));
            Assert.That(Get<SiegeHistory>("_history").Records,Is.Empty);
        }

        [UnityTest]
        public IEnumerator RelaunchRestoresUpgradeAndReservedBottleWithoutExtraDraw()
        {
            Start();
            Call("Reveal",-1);
            Call("EndSummon");
            Run.Upgrade(0);
            Call("PressBottle",0);
            Assert.That(Run.IsPotionReserved(0),Is.True);
            var bytes=Run.CaptureProgress();
            Call("OnApplicationPause",true);
            Assert.That(File.Exists(_path),Is.True);
            Object.Destroy(_host);
            yield return null;
            Create();
            Tap("이어하기");
            Assert.That(Run.CaptureProgress(),Is.EqualTo(bytes));
            Tap("설정");
            Capture("Settings");
            Tap("닫기");
            Call("BeginBattle");
            Assert.That(Run.PotionAt(0),Is.EqualTo(SiegePotion.None));
            Assert.That(Run.OpeningPotionAt(0),Is.EqualTo(SiegePotion.Guard));
            Assert.That(Run.EffectSecondsLeft(SiegePotion.Guard),Is.GreaterThan(0));
        }

        [Test]
        public void SavedCombatResumesPausedAtSameTickAndPotionCannotBeUsedTwice()
        {
            Start();
            Call("Reveal",-1);
            Call("EndSummon");
            Call("BeginBattle");
            Run.Tick(.47f);
            Call("PressBottle",0);
            Run.Tick(.91f);
            var before=Run;
            var remaining=Run.EffectSecondsLeft(SiegePotion.Guard);
            Assert.That(remaining,Is.GreaterThan(0));
            int[] counts=(int[])Get<int[]>("_honorRelics").Clone();
            SaveTitle();
            Tap("이어하기");
            Assert.That(Get<bool>("_paused"),Is.True);
            Assert.That(Run.BattleSteps,Is.EqualTo(before.BattleSteps));
            Assert.That(Run.BattleRemainder,Is.EqualTo(before.BattleRemainder));
            Assert.That(Run.EffectSecondsLeft(SiegePotion.Guard),Is.EqualTo(remaining));
            Assert.That(Run.PotionAt(0),Is.EqualTo(SiegePotion.None));
            Assert.That(Get<int[]>("_honorRelics"),Is.EqualTo(counts));
            Assert.That(Run.Units.Select(u=>(u.Id,u.Hp,u.X,u.Y)),Is.EqualTo(before.Units.Select(u=>(u.Id,u.Hp,u.X,u.Y))));
            Capture("Paused");
            SaveTitle();
            Tap("이어하기");
            Tap("전투 재개");
            Assert.That(Get<bool>("_paused"),Is.False);
            for (int i=0;i<500 && before.Phase=="battle";i++) { before.Tick(.1f); Run.Tick(.1f); }
            Assert.That(Run.Phase,Is.EqualTo(before.Phase).And.Not.EqualTo("battle"));
            Assert.That(Run.CaptureProgress(),Is.EqualTo(before.CaptureProgress()));
        }

        [Test]
        public void MobileForegroundReturnDoesNotChargeElapsedTimeOrReplayADrink()
        {
            Set("_desktop",false);
            Start();
            Call("Reveal",-1);
            Call("EndSummon");
            Call("BeginBattle");
            Call("PressBottle",0);
            Run.Tick(.23f);
            int step=Run.BattleSteps;
            double left=Run.EffectSecondsLeft(SiegePotion.Guard);
            Assert.That(left,Is.Positive);
            Call("OnApplicationPause",true);
            Call("OnApplicationPause",false);
            Call("Update");
            Assert.That(Get<bool>("_paused"),Is.True);
            Assert.That(Run.BattleSteps,Is.EqualTo(step));
            Assert.That(Run.EffectSecondsLeft(SiegePotion.Guard),Is.EqualTo(left));
            Tap("전투 재개");
            Assert.That(Get<bool>("_paused"),Is.False);
        }

        [Test]
        public void FinishedRunClearsPrimaryAndBackupEvenIfACardSaveWasQueued()
        {
            Start();
            Call("Reveal",-1);
            Call("EndSummon");
            Call("BeginBattle");
            typeof(SiegeRun).GetProperty("Phase").SetValue(Run,"lost");
            Call("Redraw");
            Call("Redraw");
            Assert.That(Get<SiegeHistory>("_history").Records,Has.Count.EqualTo(1));
            Call("ReturnToTitle");
            Assert.That(Find("이어하기"),Is.Null);
            Assert.That(File.Exists(_path),Is.False);
            Assert.That(File.Exists(_path+".bak"),Is.False);
        }

        [Test]
        public void OverlappingProfileTriggersDoNotDoubleWhenRestoredFromAnOlderSlot()
        {
            Start();
            Call("Reveal",-1);
            Call("EndSummon");
            int[] traits=(int[])typeof(SiegeRun).GetField("_traitCounts",Private).GetValue(Run);
            traits[0]=12;
            Call("CaptureCombatProgress");
            SaveTitle();
            var codex=Get<SiegeCodex>("_codex");
            Assert.That(codex.TraitTotal(0),Is.EqualTo(12));
            codex.AddTraits(0,2);
            Tap("이어하기");
            traits=(int[])typeof(SiegeRun).GetField("_traitCounts",Private).GetValue(Run);
            traits[0]=13;
            Call("CaptureCombatProgress");
            Assert.That(codex.TraitTotal(0),Is.EqualTo(14));
            traits[0]=15;
            Call("CaptureCombatProgress");
            Assert.That(codex.TraitTotal(0),Is.EqualTo(15));
        }

        private void BindCampaign(SiegeRun run)
        {
            Set("_run",run);
            Call("CaptureUnlockBaseline");
            Call("BeginProgress");
            Call("Redraw");
            Canvas.ForceUpdateCanvases();
        }

        private SiegeRun ToShopOrReward(bool elite)
        {
            var run=SiegeRun.Create(678,Get<string>("_json"),null,3);
            run.Choose(43);
            int through=elite ? 10 : 4;
            for(int wave=1;wave<=through;wave++)
            {
                if(run.IsMarket)
                {
                    Assert.That(run.BuyRelic(run.Offer[0]),Is.True);
                    run.Choose(-1);
                }
                run.Reveal(-1);
                if(run.Mana>=run.UpgradeCost(3)+(wave%5==4 ? 70 : 0)) run.Upgrade(3);
                run.Fight();
                run.Tick(120);
            }
            Assert.That(run.Phase,Is.EqualTo("offer"));
            Assert.That(run.EliteReward,Is.EqualTo(elite));
            return run;
        }

        [Test]
        public void RewardControlsRespectPlatformAndPractice()
        {
            Tap("게임 시작");
            Call("StartDifficulty",0);
            Assert.That(Run.MobileRewardsEnabled,Is.EqualTo(Touch));
            Capture("FreeOpening");
            if(Touch)
            {
                var opening=Run.Offer.ToArray();
                Tap("무료 다시 뽑기");
                Assert.That(Find("무료 다시 뽑기").IsInteractable(),Is.False);
                Assert.That(Run.Offer.Intersect(opening),Is.Empty);
                var replaced=Run.Offer.ToArray();
                SaveTitle();
                Tap("이어하기");
                Assert.That(Run.Offer,Is.EqualTo(replaced));
                Assert.That(Run.FreeOpeningLeft,Is.Zero);
            }
            else Assert.That(Find("무료 다시 뽑기"),Is.Null);
            SaveTitle();
            Tap("연습 전투");
            Assert.That(Run.IsPractice,Is.True);
            Assert.That(Find("무료 다시 뽑기"),Is.Null);
            Assert.That(Find("물약 1병 받기"),Is.Null);
        }

        [Test]
        public void ShopRewardsShareVisitAndRestoreStockWithoutCharging()
        {
            BindCampaign(ToShopOrReward(false));
            Capture("FreeMarket");
            if(!Touch)
            {
                Assert.That(Find("무료 다시 뽑기"),Is.Null);
                Assert.That(Find("물약 1병 받기"),Is.Null);
                Assert.That(Find("다시 뽑기").IsInteractable(),Is.True);
                return;
            }
            int mana=Run.Mana;
            var pot=Run.ShopPotionAt(1);
            var old=Run.Offer.ToArray();
            Tap("무료 다시 뽑기");
            Assert.That(Run.Offer.Intersect(old),Is.Empty);
            Assert.That(Find("다시 뽑기").IsInteractable(),Is.False);
            Tap("물약 1병 받기");
            Capture("FreePotion");
            Tap("무료 물약 취소");
            Assert.That(Run.FreePotionLeft,Is.EqualTo(1));
            Tap("물약 1병 받기");
            var stale=Find("무료 물약 선택 2");
            Tap("무료 물약 선택 2");
            stale.onClick.Invoke();
            Assert.That(Run.Mana,Is.EqualTo(mana));
            Assert.That(Run.PotionAt(1),Is.EqualTo(pot));
            Assert.That(Run.BoughtPotionAt(1),Is.True);
            Assert.That(Find("물약 1병 받기").IsInteractable(),Is.False);
            Capture("Claimed");
            byte[] saved=Run.CaptureProgress();
            SaveTitle();
            Tap("이어하기");
            Assert.That(Run.CaptureProgress(),Is.EqualTo(saved));
            Assert.That(Run.FreeMarketLeft,Is.EqualTo(1));
            Assert.That(Run.FreePotionLeft,Is.Zero);
        }

        [Test]
        public void EliteRerollDoesNotClaimASecondRelic()
        {
            BindCampaign(ToShopOrReward(true));
            Capture("FreeElite");
            if(!Touch)
            {
                Assert.That(Find("보상 다시 뽑기"),Is.Null);
                return;
            }
            var old=Run.Offer.ToArray();
            int count=Run.Relics.Count;
            Tap("보상 다시 뽑기");
            Assert.That(Run.Offer.Intersect(old),Is.Empty);
            Assert.That(Run.FreeEliteLeft,Is.Zero);
            Assert.That(Run.Relics.Count,Is.EqualTo(count));
            Tap("Relic0");
            Assert.That(Run.Relics.Count,Is.EqualTo(count+1));
            Assert.That(Run.Wave,Is.EqualTo(11));
        }

        private int ReachWipe()
        {
            // Seed 20 at Hell 10 wipes on wave 3 without spending mana. Prior
            // battles must survive both the declined loss and a completed retry.
            var run=SiegeRun.CreateForProfile(20,Get<string>("_json"),null,new SiegeCodex(),difficulty:12);
            run.Choose(run.Offer[0]);
            for(int wave=1;wave<3;wave++)
            {
                run.Reveal(-1);
                run.Fight();
                run.Tick(120);
                Assert.That(run.Phase,Is.EqualTo("draw"));
            }
            run.Reveal(-1);
            Assert.That(run.Wave,Is.EqualTo(3));
            BindCampaign(run);
            int previous=run.Participants.Sum(u=>u.DamageTaken+u.DamageDealt);
            Assert.That(previous,Is.Positive);
            Call("BeginBattle");
            Run.Tick(120);
            Call("CaptureCombatProgress");
            Call("FlushProgress");
            Call("Redraw");
            return previous;
        }

        [UnityTest]
        public IEnumerator DefeatWaitsAcrossRestartAndReviveCannotBeClaimedTwice()
        {
            int previous=ReachWipe();
            if(!Touch)
            {
                Assert.That(Run.Phase,Is.EqualTo("lost"));
                Assert.That(Find("이번 라운드 부활"),Is.Null);
                Assert.That(Get<SiegeHistory>("_history").Records,Has.Count.EqualTo(1));
                yield break;
            }
            Assert.That(Run.CanMobileRevive,Is.True);
            Assert.That(Get<SiegeHistory>("_history").Records,Is.Empty);
            Capture("Revive");
            var cards=Run.Cards.ToArray();
            Object.Destroy(_host);
            yield return null;
            Create();
            Tap("이어하기");
            Assert.That(Run.CanMobileRevive,Is.True);
            Assert.That(Get<SiegeHistory>("_history").Records,Is.Empty);
            Tap("이번 라운드 부활");
            Assert.That(Run.Phase,Is.EqualTo("prepare"));
            Assert.That(Run.Cards,Is.EqualTo(cards));
            Assert.That(Run.MobileReviveUsed,Is.True);
            Assert.That(Run.Participants.Sum(u=>u.DamageTaken+u.DamageDealt),Is.EqualTo(previous));
            Assert.That(_canvas.GetComponentsInChildren<RectTransform>().Any(t=>t.name=="RetryFoot"),Is.True);
            Capture("Retried");
            SaveTitle();
            Tap("이어하기");
            Assert.That(Run.MobileReviveUsed,Is.True);
            Call("BeginBattle");
            Run.Tick(120);
            Call("Redraw");
            Assert.That(Run.Phase,Is.EqualTo("lost"));
            Assert.That(Get<SiegeHistory>("_history").Records,Has.Count.EqualTo(1));
            Assert.That(File.Exists(_path),Is.False);
        }

        [Test]
        public void ConfirmingLossCommitsExactlyOneRecord()
        {
            Set("_desktop",false);
            ReachWipe();
            int damage=Run.Participants.Sum(u=>u.DamageTaken);
            Assert.That(damage,Is.Positive);
            Tap("패배 확정");
            Call("DeclineRevive");
            Call("Redraw");
            Assert.That(Run.Phase,Is.EqualTo("lost"));
            var records=Get<SiegeHistory>("_history").Records;
            Assert.That(records,Has.Count.EqualTo(1));
            Assert.That(records[0].Fighters.Sum(u=>u.Taken),Is.EqualTo(damage));
            Assert.That(Run.Participants,Is.Empty);
            Assert.That(File.Exists(_path+".bak"),Is.False);
        }

        [Test]
        public void FailedReviveCommitKeepsTheDecisionAndThePreviousScore()
        {
            Set("_desktop",false);
            int previous=ReachWipe();
            int attempted=Run.Participants.Sum(u=>u.DamageTaken+u.DamageDealt);
            Assert.That(attempted,Is.GreaterThan(previous));
            var pending=File.ReadAllBytes(_path);
            Directory.CreateDirectory(_path+".tmp");
            try
            {
                Tap("이번 라운드 부활");
                Assert.That(Run.CanMobileRevive,Is.True);
                Assert.That(Run.MobileReviveUsed,Is.False);
                Assert.That(Run.Participants.Sum(u=>u.DamageTaken+u.DamageDealt),Is.EqualTo(attempted));
                Assert.That(File.ReadAllBytes(_path),Is.EqualTo(pending));
                Assert.That(Get<SiegeHistory>("_history").Records,Is.Empty);
                Tap("확인");
            }
            finally { Directory.Delete(_path+".tmp"); }
            Tap("이번 라운드 부활");
            Assert.That(Run.MobileReviveUsed,Is.True);
            Assert.That(Run.Participants.Sum(u=>u.DamageTaken+u.DamageDealt),Is.EqualTo(previous));
            Assert.That(File.ReadAllBytes(_path+".bak"),Is.EqualTo(File.ReadAllBytes(_path)));
        }

        [Test]
        public void RejectedRewardWriteLeavesCandidatesAndAllowanceIntact()
        {
            Set("_desktop",false);
            Tap("게임 시작");
            Call("StartDifficulty",0);
            var old=Run.Offer.ToArray();
            Call("FinishProgressWrite");
            Directory.CreateDirectory(_path+".tmp");
            try
            {
                Tap("무료 다시 뽑기");
                Assert.That(Run.Offer,Is.EqualTo(old));
                Assert.That(Run.FreeOpeningLeft,Is.EqualTo(1));
                Tap("확인");
            }
            finally { Directory.Delete(_path+".tmp"); }
            Tap("무료 다시 뽑기");
            Assert.That(Run.FreeOpeningLeft,Is.Zero);
            Assert.That(File.ReadAllBytes(_path+".bak"),Is.EqualTo(File.ReadAllBytes(_path)));
        }

        private SiegeRun ToDeployment(int target,int seed=678,int difficulty=0)
        {
            var run=SiegeRun.CreateForProfile(seed,Get<string>("_json"),null,new SiegeCodex(),3,difficulty);
            run.Choose(43);
            for (int wave=1;wave<=target;wave++)
            {
                Assert.That(run.Wave,Is.EqualTo(wave),"campaign at "+wave);
                if (run.IsMarket)
                {
                    run.BuyRelic(run.Offer[0]);
                    run.Choose(-1);
                }
                run.Reveal(-1);
                if (run.Mana>=run.UpgradeCost(3)+(wave%5==4 ? 70 : 0)) run.Upgrade(3);
                Assert.That(run.Phase,Is.EqualTo("prepare"));
                if (wave==target) return run;
                run.Fight();
                run.Tick(120);
                if (run.EliteReward) run.Choose(run.Offer[0]);
            }
            throw new InvalidOperationException();
        }

        [TestCase(9)]
        [TestCase(29)]
        [TestCase(49)]
        public void BossShopResumesFromActualBattleAndAgainFromTheShop(int wave)
        {
            BindCampaign(ToDeployment(wave));
            Set("_speed",2);
            Call("BeginBattle");
            Run.Tick(.42f);
            Call("OnApplicationPause",true);
            Call("OnApplicationPause",false);
            Call("FlushProgress");
            Assert.That(File.Exists(_path),Is.True);
            if (Touch)
            {
                Directory.CreateDirectory("Logs/ReviewCampaign");
                File.Copy(_path,$"Logs/ReviewCampaign/Before{wave+1}.dat",true);
            }
            SaveTitle();
            Tap("이어하기");
            Assert.That(Run.Wave,Is.EqualTo(wave));
            Assert.That(Run.Phase,Is.EqualTo("battle"));
            Run.Tick(120);
            Assert.That(Run.Wave,Is.EqualTo(wave+1));
            Assert.That(Run.IsMarket,Is.True);
            Call("Redraw");
            Call("FlushProgress");
            Assert.That(Find("지나가기"),Is.Not.Null);
            SaveTitle();
            Tap("이어하기");
            Assert.That(Run.IsMarket,Is.True);
            Assert.That(Run.Wave,Is.EqualTo(wave+1));
            Capture("Shop"+(wave+1));
        }

        [TestCase(15)]
        [TestCase(25)]
        [TestCase(35)]
        [TestCase(45)]
        public void RearShotShowsTheExactOpeningZoneAndTheImpactOnce(int wave)
        {
            var run=ToDeployment(wave);
            Assert.That(run.VolleyActive,Is.True);
            var first=run.Units.First(u=>u.Ally);
            Assert.That(run.PlaceUnit(first.Id,68,68),Is.True);
            BindCampaign(run);
            int exposed=run.Units.Count(u=>u.Ally && SiegeRun.InVolley(u.X,u.Y));
            int Outlined() => _canvas.GetComponentsInChildren<Image>()
                .Count(img=>img.material.shader.name=="PokerDungeon/UI/SiegeDangerRim");
            Assert.That(Outlined(),Is.EqualTo(exposed));
            Assert.That(_canvas.GetComponentsInChildren<RectTransform>().Count(t=>t.name=="VolleyShooter"),Is.EqualTo(1));
            Assert.That(_canvas.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="EliteRisk").text,Does.Contain("후열 사격"));
            Call("FlushProgress");
            if (Touch && wave==15)
            {
                Directory.CreateDirectory("Logs/ReviewCampaign");
                File.Copy(_path,"Logs/ReviewCampaign/Volley15.dat",true);
            }
            Capture("Volley"+wave);
            Call("BeginBattle");
            run.Tick(.03f);
            Call("Redraw");
            Assert.That(run.VolleyState,Is.EqualTo(1));
            Assert.That(Outlined(),Is.Zero);
            Assert.That(run.VolleyHits,Is.EqualTo(exposed));
            Capture("VolleyHit"+wave);
            run.Tick(.2f);
            Assert.That(run.VolleyHits,Is.EqualTo(exposed));
        }

        [Test]
        public void LastBattleDistinguishesTheFallenUnitAndKeepsTheRankingPage()
        {
            ReachWipe();
            if (Touch)
            {
                Assert.That(_canvas.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="RetryAdvice"),Is.True);
                Directory.CreateDirectory("Logs/ReviewCampaign");
                File.Copy(_path,"Logs/ReviewCampaign/Wipe.dat",true);
                Tap("패배 확정");
            }
            var item=Get<SiegeHistory>("_history").Records.Single();
            Assert.That(item.LastBattle.FirstDeathId,Is.Positive);
            Call("ReturnToTitle");
            Call("OpenHistory");
            Tap("전적 1");
            Tap("마지막 전투");
            Assert.That(_canvas.GetComponentsInChildren<RectTransform>().Count(t=>t.name=="ReviewFirstDeath"),Is.EqualTo(1));
            Capture("ReviewLoss");
            Tap("돌아가기");
            Assert.That(Find("마지막 전투"),Is.Not.Null);
            Tap("목록");
            Assert.That(Find("전적 1"),Is.Not.Null);
        }

        [Test]
        public void DetailedHistoryKeepsTheLastOpeningAndWornColors()
        {
            // This hard campaign is defeated after taking the opening volley on wave 15.
            var run=ToDeployment(15,seed:21,difficulty:2);
            run.Fight();
            run.Tick(120);
            Assert.That(run.LastBattle.VolleyActive,Is.True);
            Assert.That(run.Phase,Is.EqualTo("lost"));
            var history=Get<SiegeHistory>("_history");
            Assert.That(run.LastBattle.DangerHits,Is.Positive);
            Assert.That(history.Add(run,DateTime.Now,0,1),Is.True);
            Call("OpenHistory");
            Tap("전적 1");
            Capture("ReviewTitle");
            Tap("마지막 전투");
            Assert.That(_canvas.GetComponentsInChildren<RectTransform>().Count(t=>t.name=="ReviewWarning"),Is.EqualTo(1));
            Capture("ReviewVolley");
        }

        private void Capture(string name)
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            int w=Touch ? (name.StartsWith("V25",StringComparison.Ordinal) ? 800 : 844) : 1920,h=Touch ? 390 : 1080;
            var camera=new GameObject("Resume preview").AddComponent<Camera>();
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
                Call("FitViewport",new Rect(0,0,w,h),new Vector2(w,h));
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                frame=new Texture2D(w,h,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,w,h),0,0);
                frame.Apply();
                File.WriteAllBytes(Path.Combine(UnityEngine.Application.dataPath,"../Logs",
                    (Touch ? "TouchResume-" : "Resume-")+name+".png"),frame.EncodeToPNG());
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
