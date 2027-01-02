using System.IO;
using System.Linq;
using NUnit.Framework;
using PokerDungeon.Domain.Siege;
using UnityEditor;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeCelebrationAssetTests
    {
        [TestCase("7s 7c 7d 7h Ah", 7)]
        [TestCase("5h 6h 7h 8h 9h", 8)]
        [TestCase("Tc Jc Qc Kc Ac", 9)]
        public void FeaturedHandsHaveOnePrimaryAndValidSuitArt(string hand, int rank)
        {
            string[] cards = hand.Split(' ');
            Assert.That(SiegeHand.Evaluate(cards), Is.EqualTo(rank));
            Assert.That(SiegeHand.Grade(rank), Is.GreaterThanOrEqualTo(4));
            Assert.That(SiegeHand.SummonCards(cards,rank), Has.Length.EqualTo(1));
            foreach (var suit in cards.Select(c => c[1]).Distinct())
            {
                int index = SiegeHand.Clans.IndexOf(suit);
                Assert.That(AssetImporter.GetAtPath($"Assets/_Game/Resources/SiegeArt/Relics/Suit{index}.png"),
                    Is.TypeOf<TextureImporter>());
            }
            if (rank == 9)
                Assert.That(AssetImporter.GetAtPath("Assets/_Game/Resources/SiegeArt/Relics/9.png"),
                    Is.TypeOf<TextureImporter>());
        }

        [Test]
        public void AcquiringOneRelicCanCompleteTwoDifferentSetsWithoutRepeatingAtSeven()
        {
            var data = SiegeBalance.Parse(File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json"));
            Assert.That(data.RelicSynergies.All(tags => tags.Length == 2 && tags[0] != tags[1]), Is.True);
            int[] relics = { 1, 20, 24, 25, 28, 2, 13, 37 };
            int Tier(int length, int tag) =>
                SiegeHand.SynergyTier(SiegeHand.SynergyCount(data, relics.Take(length).ToArray(), tag));
            Assert.That(Tier(6,3), Is.EqualTo(4));
            Assert.That(Tier(6,5), Is.Zero);
            Assert.That(Tier(7,3), Is.EqualTo(6));
            Assert.That(Tier(7,5), Is.EqualTo(2));
            Assert.That(Tier(8,3), Is.EqualTo(6));
        }

        [Test]
        public void LazyMusicPathsAndCelebrationClipsResolveWithoutPlayback()
        {
            const string root = "Assets/_Game/Resources/SiegeAudio/";
            foreach (string track in new[] { "Title","Table","Battle","Merchant","Elite","Lance","Emperor","Won","Lost" })
                Assert.That(AssetImporter.GetAtPath(root+"Music/"+track+".wav"), Is.TypeOf<AudioImporter>(), track);
            foreach (string fx in new[] { "Set2","Set4","Crown","ProcAlt","Seal","Hand7","Hand8","Hand9" })
                Assert.That(AssetImporter.GetAtPath(root+"Fx/"+fx+".wav"), Is.TypeOf<AudioImporter>(), fx);
        }
    }
}
