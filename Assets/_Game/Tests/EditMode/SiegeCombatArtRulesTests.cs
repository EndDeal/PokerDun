using System;
using System.Reflection;
using NUnit.Framework;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeCombatArtRulesTests
    {
        // Keep the rules assembly free of a compile-time presentation dependency.
        private static T Policy<T>(string type,string method) where T : Delegate =>
            (T)Type.GetType("PokerDungeon.Presentation.Siege."+type+", PokerDungeon.Presentation",true)
                .GetMethod(method,BindingFlags.NonPublic|BindingFlags.Static).CreateDelegate(typeof(T));

        [Test]
        public void CompletedRoundsSetTheThreeDecorationThresholds()
        {
            var tier=Policy<Func<int,int>>("SiegeCombatTrim","SurvivalTier");
            for (int i=0;i<=50;i++) Assert.That(tier(i),Is.EqualTo(Math.Min(3,i/10)),"round "+i);
        }

        [Test]
        public void PackedLanesProtectBothEndsOfTheDamagePathWithoutScratchAllocations()
        {
            var mask=Policy<Func<float,float,uint>>("SiegeScreen","LaneMask");
            Assert.That(mask(-100,2000),Is.EqualTo(uint.MaxValue));
            Assert.That(mask(31,32),Is.EqualTo(3u));
            Assert.That(mask(32,63),Is.EqualTo(2u));
            Assert.That(mask(215,322)&mask(322,351),Is.Not.Zero);
            Assert.That(mask(215,322)&mask(352,390),Is.Zero);
            var counter=typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread",Type.EmptyTypes);
            if (counter==null) return;
            var bytes=(Func<long>)counter.CreateDelegate(typeof(Func<long>));
            long before=bytes();
            uint result=0;
            for (int i=0;i<10000;i++) result|=mask(i%799,i%799+72);
            long allocated=bytes()-before;
            Assert.That(result,Is.Not.Zero);
            Assert.That(allocated,Is.Zero);
        }
    }
}
