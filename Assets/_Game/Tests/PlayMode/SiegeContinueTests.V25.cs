using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using TMPro;
using UnityEngine;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed partial class SiegeContinueTests
    {
        private const string PaidRoll = "다시 뽑기";
        private const string FreeRoll = "무료 다시 뽑기";

        private static TMP_Text VisibleLabel(Component root, string name)
        {
            var label = root.GetComponentsInChildren<TMP_Text>().Single(t => t.name == name);
            label.ForceMeshUpdate();
            Assert.That(label.isTextOverflowing || label.isTextTruncated, Is.False, label.text);
            return label;
        }

        private static void CheckRollLine(Component button, params string[] expected)
        {
            var labels = button.GetComponentsInChildren<TMP_Text>();
            Assert.That(labels.Select(label => label.text), Is.EquivalentTo(expected));
            var rect = (RectTransform)button.transform;
            foreach (var label in labels)
            {
                label.ForceMeshUpdate();
                Assert.That(label.isTextOverflowing || label.isTextTruncated, Is.False, label.text);
                var center = label.rectTransform.TransformPoint(label.rectTransform.rect.center);
                Assert.That(rect.InverseTransformPoint(center).y, Is.EqualTo(rect.rect.center.y).Within(1f), label.text);
            }
        }

        private void CheckRollControls()
        {
            var paid = Find(PaidRoll);
            if (Run.BoughtRelic) Assert.That(paid, Is.Null);
            else
            {
                Assert.That(paid.IsInteractable(), Is.EqualTo(Run.CanReroll));
                if (Run.Rerolled) CheckRollLine(paid,"다시 뽑기 완료");
                else
                {
                    Assert.That(paid.transform.Find("RerollArrows"), Is.Not.Null);
                    Assert.That(paid.transform.Find("RerollPrice"), Is.Not.Null);
                    Assert.That(VisibleLabel(paid,"ManaCost").text, Is.EqualTo(Run.RerollCost.ToString()));
                    CheckRollLine(paid,PaidRoll,Run.RerollCost.ToString());
                }
            }
            var free = Find(FreeRoll);
            if (!Touch) { Assert.That(free, Is.Null); return; }
            Assert.That(free.IsInteractable(), Is.EqualTo(Run.CanFreeReroll));
            Assert.That(free.transform.Find("FreeRerollTag"), Is.Not.Null);
            Assert.That(free.transform.Find("RerollArrows"), Is.Not.Null);
            Assert.That(free.GetComponentsInChildren<TMP_Text>().Any(t => t.name == "ManaCost"), Is.False);
            CheckRollLine(free,"무료",PaidRoll);
        }

        [Test]
        public void V25LastMerchantSpendsOnlyOneVisitAndRestoresIt()
        {
            var run = ToDeployment(49);
            run.Fight();
            run.Tick(120);
            Assert.That(run.IsMarket && run.Wave == 50, Is.True);
            BindCampaign(run);
            int mana = run.Mana;
            int left = run.FreeMarketLeft;
            CheckRollControls();
            var paid = Find(PaidRoll);
            Capture("V25LastMarket");
            if (Touch)
            {
                Assert.That(left, Is.EqualTo(2));
                Tap(FreeRoll);
                paid.onClick.Invoke();
            }
            else Tap(PaidRoll);
            CheckRollControls();
            Assert.That(run.Rerolled, Is.True);
            Assert.That(run.Mana, Is.EqualTo(Touch ? mana : mana - run.RerollCost));
            Assert.That(run.FreeMarketLeft, Is.EqualTo(Touch ? left - 1 : 0));
            var state = run.CaptureProgress();
            SaveTitle();
            var resume = VisibleLabel(Find("이어하기"),"ResumeDetails");
            Assert.That(resume.text, Does.Contain("쉬움").And.Contain("50라운드").And.Contain("보부상"));
            Assert.That(ColorUtility.ToHtmlStringRGB(resume.color), Is.EqualTo("28151A"));
            Capture("V25Continue");
            Tap("이어하기");
            CheckRollControls();
            Assert.That(Run.CaptureProgress(), Is.EqualTo(state));
            Assert.That(Find(PaidRoll).IsInteractable(), Is.False);
            if (Touch) Assert.That(Find(FreeRoll).IsInteractable(), Is.False);
            Capture("V25LastUsed");
        }

        [Test]
        public void V25InsufficientManaLeavesTheFreeChoiceAndFullBeltIndependent()
        {
            var run = ToShopOrReward(false);
            typeof(SiegeRun).GetProperty("Mana").SetValue(run,200);
            Assert.That(run.BuyPotion(0) && run.BuyPotion(1), Is.True);
            typeof(SiegeRun).GetProperty("Mana").SetValue(run,run.RerollCost - 1);
            BindCampaign(run);
            CheckRollControls();
            Assert.That(Find(PaidRoll).IsInteractable(), Is.False);
            Assert.That(ColorUtility.ToHtmlStringRGB(VisibleLabel(Find(PaidRoll),"ManaCost").color),
                Is.EqualTo("FFACA9"));
            var state = run.CaptureProgress();
            Find(PaidRoll).onClick.Invoke();
            Assert.That(run.CaptureProgress(), Is.EqualTo(state));
            Capture("V25FullBelt");
            if (!Touch) return;
            Assert.That(Find("물약 1병 받기").IsInteractable(), Is.False);
            Assert.That(VisibleLabel(Find("물약 1병 받기"),"RewardStatus").text, Does.Contain("가방 가득 참"));
            Assert.That(Find(FreeRoll).IsInteractable(), Is.True);
            Tap(FreeRoll);
            Assert.That(run.Mana, Is.EqualTo(run.RerollCost - 1));
            Assert.That(run.Potions, Is.EqualTo(3));
            CheckRollControls();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void V25PaidRerollKeepsFreeAllowanceAndPurchaseClosesBoth(bool exhausted)
        {
            var run = ToDeployment(14);
            run.Fight();
            run.Tick(120);
            Assert.That(run.IsMarket && run.Wave == 15, Is.True);
            typeof(SiegeRun).GetProperty("Mana").SetValue(run,200);
            if (Touch && exhausted)
                typeof(SiegeRun).GetField("_freeMarketUsed",Private).SetValue(run,2);
            BindCampaign(run);
            CheckRollControls();
            int left = run.FreeMarketLeft;
            int mana = run.Mana;
            if (Touch && exhausted)
            {
                Assert.That(Find(FreeRoll).IsInteractable(), Is.False);
                Capture("V25PaidOnly");
            }
            if (!exhausted) Capture("MerchantReroll");
            Tap(PaidRoll);
            CheckRollControls();
            Assert.That(run.Mana, Is.EqualTo(mana - run.RerollCost));
            Assert.That(run.FreeMarketLeft, Is.EqualTo(left));
            if (Touch) Find(FreeRoll).onClick.Invoke();
            Assert.That(run.FreeMarketLeft, Is.EqualTo(left));
            Tap("Relic0");
            CheckRollControls();
            if (Touch) Assert.That(Find(FreeRoll).IsInteractable(), Is.False);
        }

        [Test]
        public void V25DifficultyShowsActualThreeCardsAndPageCount()
        {
            Tap("게임 시작");
            string[] firstCards = { "쉬움", "지옥 1", "지옥 4", "지옥 7", "지옥 8" };
            for (int i=0;i<firstCards.Length;i++)
            {
                if (i>0) Tap("다음 난이도");
                var caption = VisibleLabel(_canvas,"DifficultyRange");
                Assert.That(caption.text, Is.EqualTo($"{i+1}/5쪽"));
                Assert.That(Find(firstCards[i]), Is.Not.Null);
                Assert.That(_canvas.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains("총 13단계")), Is.False);
                Assert.That(Find("다음 난이도").IsInteractable(), Is.EqualTo(i<4));
                if (i==0 || i==1 || i==4) Capture("V25Page"+(i+1));
            }
            Assert.That(Find("지옥 8").IsInteractable(), Is.False);
            Assert.That(Find("지옥 10").IsInteractable(), Is.False);
            Assert.That(Run, Is.Null);
        }
    }
}
