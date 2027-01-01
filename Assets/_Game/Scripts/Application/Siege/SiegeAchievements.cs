using System;
using System.Collections.Generic;
using System.Linq;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    // A read-only view of the persisted facts. Neither browsing nor reloading awards progress.
    public sealed class SiegeAchievements
    {
        public readonly struct Progress
        {
            public readonly int Value, Goal;
            public bool Complete => Value == Goal;
            public int Percent => 100 * Value / Goal;

            public Progress(int value, int goal)
            {
                if (goal <= 0 || value < 0) throw new ArgumentOutOfRangeException();
                Value = Math.Min(value, goal);
                Goal = goal;
            }
        }

        public const int Count = 12;
        private readonly Progress[] _progress = new Progress[Count];
        public Progress this[int index] => _progress[index];
        public int Completed => _progress.Count(p => p.Complete);
        public IReadOnlyList<int> NextRelics { get; }
        public int NextGoal { get; }
        public int DiscoveryUnlocks { get; }

        public SiegeAchievements(SiegeCodex book, SiegeBalance balance)
        {
            // Four entries per chapter, ordered as in the book.
            _progress[0] = new Progress(book.DiscoveredMonsters, 1);
            _progress[1] = new Progress(book.DiscoveredMonsters, 40);
            _progress[2] = new Progress(book.DiscoveredInvaders, 9);
            _progress[3] = new Progress(book.DiscoveredRelics, SiegeBalance.RelicCount);
            for (int clan = 0; clan < 4; clan++)
                _progress[4 + clan] = new Progress(book.TraitTotal(clan), balance.TraitGoals[clan]);
            int kings = (book.KnowsUnit("king") ? 1 : 0) + (book.KnowsUnit("midboss") ? 1 : 0)
                + (book.KnowsUnit("finalboss") ? 1 : 0);
            _progress[8] = new Progress(kings, 3);
            // The last unlocked difficulty is evidence of the previous win, not a victory on that tier.
            _progress[9] = new Progress(book.HighestDifficulty, 1);
            _progress[10] = new Progress(book.HighestDifficulty, 3);
            _progress[11] = new Progress(book.HighestDifficulty, 12);

            // Preserve data order on tied thresholds and omit discoveries carried from older versions.
            var locked = balance.DiscoveryRelics.Where(id => !book.CanOfferRelic(id, balance)).ToArray();
            DiscoveryUnlocks = balance.DiscoveryRelics.Length - locked.Length;
            NextGoal = locked.Length == 0 ? 0 : locked.Min(balance.DiscoveryGoal);
            NextRelics = Array.AsReadOnly(locked.Where(id => balance.DiscoveryGoal(id) == NextGoal).ToArray());
        }
    }
}
