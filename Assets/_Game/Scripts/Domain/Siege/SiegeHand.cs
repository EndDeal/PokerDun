using System;
using System.Collections.Generic;
using System.Linq;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Poker;

namespace PokerDungeon.Domain.Siege
{
    // The prototype uses independent 32-bit LCG streams for offers, cards and combat.
    public sealed class SiegeRandom
    {
        private uint _state;
        public SiegeRandom(int seed) { _state = unchecked((uint)seed); }
        public int State => unchecked((int)_state);
        public SiegeRandom Copy() => new SiegeRandom(unchecked((int)_state));

        public double Next()
        {
            _state = unchecked(1664525u * _state + 1013904223u);
            return _state / 4294967296.0;
        }

        public int Pick(int count) => (int)(Next() * count);

        public T[] Shuffle<T>(T[] values)
        {
            for (int i = values.Length - 1; i > 0; i--)
            {
                int j = Pick(i + 1);
                var temp = values[i];
                values[i] = values[j];
                values[j] = temp;
            }
            return values;
        }
    }

    public static class SiegeHand
    {
        public const string Clans = "hcds";
        private const string Suits = "shcd";
        private const string Sequence = "A23456789TJQKA";
        private static readonly CardSuit[] CardSuits =
            { CardSuit.Hearts, CardSuit.Clubs, CardSuit.Diamonds, CardSuit.Spades };
        private static readonly string[] Groups =
            { "11111", "2111", "221", "311", "11111", "11111", "32", "41", "11111", "11111" };
        private static readonly string[] SuitRules = { "h", "c", "d", "s", "hd", "cs" };

        public static string[] Deal(SiegeRandom random, SiegeBalance balance, int wave, int cold,
            IReadOnlyList<int> relics) => Deal(random, balance, wave, cold, relics, out _, out _);

        public static string[] Deal(SiegeRandom random, SiegeBalance balance, int wave, int cold,
            IReadOnlyList<int> relics, out bool raisedRank, out int swappedRelic, IReadOnlyList<int> levels = null)
        {
            raisedRank = false;
            swappedRelic = -1;
            int rank = 2;
            if (wave > 1)
            {
                double roll = random.Next();
                rank = Array.FindIndex(balance.RankThresholds, threshold => roll < threshold);
                if (cold >= 2) rank = Math.Max(3, rank);
                if (relics.Contains(18) && wave % balance.DiceInterval == 0 && rank < 4)
                {
                    raisedRank = true;
                    rank = 4;
                }
            }
            string[] cards;
            do
            {
                cards = Generate(random, rank);
            } while (wave == 1 && cards.Select(c => c[1]).Distinct().Count() < 4);

            // Compare two legal deals within the same hand class. Preferred suits are applied afterwards.
            if (wave > 1 && rank != 9)
            {
                int charm = relics.FirstOrDefault(id => id is >= 48 and <= 51);
                if (charm != 0)
                {
                    var alternate = Generate(random, rank);
                    string target = charm is 48 or 51 ? "89T" : "JQK";
                    int delta = alternate.Count(c => target.IndexOf(c[0]) >= 0) - cards.Count(c => target.IndexOf(c[0]) >= 0);
                    if (charm <= 49 ? delta > 0 : delta < 0) cards = alternate;
                }
            }

            // Swap complete suits to favor the first summoning card without changing the hand.
            int priority = relics.FirstOrDefault(id => id is >= 40 and <= 47);
            int favored = priority == 0 ? -1 : priority % 4;
            // One quarter already favor this suit. Convert only the required fraction of the other three.
            if (favored >= 0 && random.Next() < (balance.FavoritePercent(priority, levels?[favored] ?? 0) - 25) / 75.0)
            {
                char from = Clans[Faction(cards)], to = Clans[favored];
                if (from != to)
                {
                    for (int i = 0; i < cards.Length; i++)
                    {
                        char suit = cards[i][1];
                        if (suit == from || suit == to)
                            cards[i] = cards[i].Substring(0, 1) + (suit == from ? to : from);
                    }
                    swappedRelic = priority;
                }
            }
            if (relics.Count >= 2) BiasSuits(random, balance, relics, cards, favored);
            return cards;
        }

        // Active pairs replace, rather than stack with, the preceding tier.
        public static int SynergyTier(int count) => count >= 6 ? 6 : count >= 4 ? 4 : count >= 2 ? 2 : 0;
        public static int SynergyIndex(int count) => SynergyTier(count) / 2 - 1;

        public static int SynergyCount(SiegeBalance balance, IReadOnlyList<int> relics, int tag)
        {
            if ((uint)tag >= 8) throw new ArgumentOutOfRangeException(nameof(tag));
            int count = 0;
            for (int i = 0; i < relics.Count; i++)
            {
                var pair = balance.RelicSynergies[relics[i]];
                if (pair[0] == tag || pair[1] == tag) count++;
            }
            return count;
        }

        // All 24 whole-suit permutations preserve the rank, tie groups and distinct physical cards.
        private static readonly int[][] Permutations = (
            from a in Enumerable.Range(0,4)
            from b in Enumerable.Range(0,4) where b != a
            from c in Enumerable.Range(0,4) where c != a && c != b
            select new[] { a, b, c, 6-a-b-c }).ToArray();

        private static void BiasSuits(SiegeRandom random, SiegeBalance balance, IReadOnlyList<int> relics,
            string[] cards, int favored)
        {
            double Rate(int tag, double[] rates)
            {
                int count = SynergyCount(balance, relics, tag);
                return count < 2 ? 1 : rates[SynergyIndex(count)];
            }
            double red = Rate(4, balance.ColorWeight), black = Rate(5, balance.ColorWeight);
            var weights = new double[4];
            for (int i = 0; i < 4; i++)
                weights[i] = Rate(i, balance.ClanWeight) * (i % 2 == 0 ? red : black);
            if (weights.All(w => w == weights[0])) return;

            // Preserve an existing favored first pick. Other slots still benefit from both sets.
            int pinned = favored >= 0 && Faction(cards) == favored ? favored : -1;
            int[] suits = cards.Select(card => Clans.IndexOf(card[1])).ToArray();
            var totals = new double[Permutations.Length];
            double total = 0;
            for (int i = 0; i < totals.Length; i++)
            {
                var permutation = Permutations[i];
                double w = pinned >= 0 && permutation[pinned] != pinned ? 0 : 1;
                foreach (int suit in suits) w *= weights[permutation[suit]];
                totals[i] = total += w;
            }
            double roll = random.Next() * total;
            int[] map = Permutations[Array.FindIndex(totals, v => v > roll)];
            for (int i = 0; i < cards.Length; i++)
                cards[i] = cards[i].Substring(0, 1) + Clans[map[suits[i]]];
        }

        private static string[] Generate(SiegeRandom random, int rank)
        {
            bool run = rank == 4 || rank >= 8;
            bool flush = rank == 5 || rank >= 8;
            while (true)
            {
                var ranks = random.Shuffle("23456789TJQKA".ToCharArray());
                char common = random.Shuffle(Suits.ToCharArray())[0];
                int start = rank == 9 ? 9 : random.Pick(rank == 8 ? 9 : 10);
                if ((rank == 0 || rank == 5) && IsStraight(ranks)) continue;

                var cards = new string[5];
                int index = 0;
                for (int i = 0; i < Groups[rank].Length; i++)
                {
                    var suits = random.Shuffle(Suits.ToCharArray());
                    char face = run ? Sequence[start + i] : ranks[i];
                    for (int j = 0; j < Groups[rank][i] - '0'; j++)
                        cards[index++] = face.ToString() + (flush ? common : suits[j]);
                }
                if (!flush && cards.All(c => c[1] == cards[0][1])) continue;
                return run ? cards : random.Shuffle(cards);
            }
        }

        private static bool IsStraight(char[] ranks)
        {
            for (int start = 0; start < 10; start++)
                if (Sequence.Substring(start, 5).All(face => Array.IndexOf(ranks, face, 0, 5) >= 0))
                    return true;
            return false;
        }

        public static int Evaluate(string[] visible)
        {
            if (visible.Length == 0) return -1;
            if (visible.Length == 5)
            {
                var cards = visible.Select(c => new CardData(c, (CardRank)(Sequence.IndexOf(c[0]) + 1),
                    CardSuits[Clans.IndexOf(c[1])])).ToArray();
                return (int)PokerEvaluator.Evaluate(cards);
            }

            var counts = visible.GroupBy(c => c[0]).Select(g => g.Count()).ToArray();
            if (counts.Contains(4)) return (int)PokerHand.FourOfAKind;
            if (counts.Contains(3)) return (int)PokerHand.ThreeOfAKind;
            return counts.Count(n => n == 2);
        }

        public static int Grade(int rank) => rank switch
        {
            0 => 0, 1 or 2 => 1, 3 or 4 => 2, 5 or 6 => 3, 7 => 4, 8 => 5, 9 => 6,
            _ => throw new ArgumentOutOfRangeException(nameof(rank))
        };

        public static int SummonCount(int rank) => rank is 2 or 4 or 6 ? 2 : 1;

        // Visible cards are in slot order, even when the player opens the rightmost card first.
        public static string[] SummonCards(string[] visible, int rank)
        {
            if (visible.Length == 0) return Array.Empty<string>();
            if (rank == 0 || rank == 4)
            {
                bool wheel = rank == 4 && visible.Any(c => c[0] == '2');
                return visible.OrderByDescending(c => wheel ? Sequence.IndexOf(c[0]) : Sequence.LastIndexOf(c[0]))
                    .Take(SummonCount(rank)).ToArray();
            }
            if (rank is 5 or 8 or 9) return new[] { visible[0] };
            // Equal-size groups keep their first slot order. A full house puts the triple first.
            return visible.GroupBy(c => c[0]).Where(g => g.Count() >= 2)
                .OrderByDescending(g => g.Count()).Select(g => g.First()).ToArray();
        }

        public static int Faction(string[] visible) => visible.Length == 0 ? -1 :
            Clans.IndexOf(SummonCards(visible, Evaluate(visible))[0][1]);

        private static int PromotedRank(int rank)
        {
            int next = rank;
            while (next < 9 && Grade(next) == Grade(rank)) next++;
            return next;
        }

        public static bool SuitMet(int relic, string[] cards)
        {
            string rule = SuitRules[relic - 10];
            return cards.Count(c => rule.IndexOf(c[1]) >= 0) >= (rule.Length == 1 ? 2 : 3);
        }

        public static void Plan(string[] visible, int rank, int clan, int retained,
            IReadOnlyList<int> relics, SiegeBalance balance, List<string> result)
        {
            Plan(visible, rank, clan, retained, relics, balance, result, null);
        }

        // Optional parallel list identifies actual spawns even when several sources grant the same key.
        public static void Plan(string[] visible, int rank, int clan, int retained,
            IReadOnlyList<int> relics, SiegeBalance balance, List<string> result, List<int> sources)
        {
            var picks = SummonCards(visible, rank);
            if (picks.Length == 0 || Clans.IndexOf(picks[0][1]) != clan)
                throw new ArgumentException("First summon and faction must match", nameof(clan));
            Plan(visible, rank, picks, retained, relics, balance, result, sources);
        }

        public static void Plan(string[] visible, int rank, IReadOnlyList<string> picks, int retained,
            IReadOnlyList<int> relics, SiegeBalance balance, List<string> result, List<int> sources)
        {
            void Add(string unit, int relic = -1)
            {
                result.Add(unit);
                sources?.Add(relic);
            }

            string suit = picks[0][1].ToString();
            bool promote = relics.Contains(30) && visible.Select(c => c[1]).Distinct().Count() == 4;
            string first = suit + (promote ? PromotedRank(rank) : rank);
            Add(first, promote ? 30 : -1);
            for (int i = 1; i < picks.Count; i++) Add(picks[i][1].ToString() + rank);

            // Extras never displace a summoning card. A mirror copies the promoted first monster.
            if (rank <= 1 && relics.Contains(0)) Add(suit + "3", 0);
            if (relics.Contains(1)) Add(first, 1);
            for (int i = 0; i < Clans.Length; i++)
                if (relics.Contains(10 + i) && SuitMet(10 + i, visible)) Add(Clans[i] + "3", 10 + i);
            if (relics.Contains(15) && SuitMet(15, visible)) Add("s2", 15);
            var low = visible.FirstOrDefault(c => c[0] == 'A' || c[0] == '2');
            if (low != null && relics.Contains(17)) Add(low[1] + "3", 17);
            if (retained <= balance.HornThreshold && relics.Contains(29)) Add("d3", 29);
        }
    }
}
