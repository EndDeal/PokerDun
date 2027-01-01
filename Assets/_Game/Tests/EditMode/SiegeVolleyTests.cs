using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeVolleyTests
    {
        private static string Json => File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        [Test]
        public void RedStripIsInclusiveAtTheFeetAndEndsBeforeTheFront()
        {
            foreach (double x in new[] { 44d, 96d, 136d })
            {
                Assert.That(SiegeRun.InVolley(x,58),Is.True);
                Assert.That(SiegeRun.InVolley(x,78),Is.True);
                Assert.That(SiegeRun.InVolley(x,57.99),Is.False);
                Assert.That(SiegeRun.InVolley(x,78.01),Is.False);
            }
            Assert.That(SiegeRun.InVolley(136.01,68),Is.False);
            Assert.That(SiegeRun.InVolley(double.NaN,68),Is.False);
        }

        [Test]
        public void EarlierRunKeepsItsRulesAndCarriesTheNewRetryHintAfterAnotherRestart()
        {
            var r=SiegeRun.CreateForProfile(20,Json,null,new SiegeCodex(),difficulty:12);
            // Reconstruct the previous header and body without private app data.
            var rules=typeof(SiegeRun).GetField("_volleyRules",BindingFlags.Instance|BindingFlags.NonPublic);
            rules.SetValue(r,false);
            var old=r.CaptureProgress();
            Assert.That(old[3],Is.EqualTo(2));
            Assert.That(SiegeRun.TryRestoreProgress(Json,old,out var run),Is.True);
            run.EnableMobileRewards();
            run.Choose(run.Offer[0]);
            for (int i=0;i<3;i++)
            {
                run.Reveal(-1);
                run.Fight();
                run.Tick(120);
            }
            Assert.That(run.TryMobileRevive(),Is.True);
            var id=run.LastBattle.FirstDeathId;
            var bytes=run.CaptureProgress();
            Assert.That(SiegeRun.TryRestoreProgress(Json,bytes,out var back),Is.True);
            Assert.That((bool)rules.GetValue(back),Is.False);
            Assert.That(back.MobileReviveUsed,Is.True);
            Assert.That(id,Is.Positive);
            Assert.That(back.LastBattle.FirstDeathId,Is.EqualTo(id));
            Assert.That(back.LastBattle.Allies.Select(u=>u.Id),Does.Contain(id));
            Assert.That(back.CaptureProgress(),Is.EqualTo(bytes));
        }
    }
}
