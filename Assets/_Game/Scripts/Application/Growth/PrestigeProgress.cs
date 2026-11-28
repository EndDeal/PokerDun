using System;

namespace PokerDungeon.Application.Growth
{
    public enum PermanentUpgrade
    {
        StartingGold, RoomAttack, SuitBonus, StartingSlot, HandBonus, Automation
    }

    public readonly struct PrestigeBonuses
    {
        public PrestigeBonuses(int gold, int attack, decimal suits, int slots, decimal hand, bool automationUnlocked = false)
        {
            Gold = gold;
            Attack = attack;
            Suits = suits;
            Slots = slots;
            Hand = hand;
            AutomationUnlocked = automationUnlocked;
        }

        public int Gold { get; }
        public int Attack { get; }
        public decimal Suits { get; }
        public int Slots { get; }
        public decimal Hand { get; }
        public bool AutomationUnlocked { get; }
    }

    public sealed class PrestigeRules
    {
        public PrestigeRules(int roundsPerStone, int championReward, int killsPerStone, int basePrice, int priceStep,
            int goldStep, int attackStep, decimal suitStep, decimal handStep, int grandChampionReward = 0,
            int automationUnlockPrice = 20)
        {
            if (roundsPerStone <= 0 || championReward < 0 || grandChampionReward < 0 || killsPerStone <= 0 || basePrice <= 0 ||
                priceStep <= 0 || goldStep <= 0 || attackStep <= 0 || suitStep <= 0 || handStep <= 0 || automationUnlockPrice <= 0)
            {
                throw new ArgumentException("Invalid prestige reward or upgrade data.");
            }
            RoundsPerStone = roundsPerStone;
            ChampionReward = championReward;
            GrandChampionReward = grandChampionReward;
            KillsPerStone = killsPerStone;
            BasePrice = basePrice;
            PriceStep = priceStep;
            GoldStep = goldStep;
            AttackStep = attackStep;
            SuitStep = suitStep;
            HandStep = handStep;
            AutomationUnlockPrice = automationUnlockPrice;
        }

        private int RoundsPerStone { get; }
        private int ChampionReward { get; }
        private int GrandChampionReward { get; }
        private int KillsPerStone { get; }
        private int BasePrice { get; }
        private int PriceStep { get; }
        public int GoldStep { get; }
        public int AttackStep { get; }
        public decimal SuitStep { get; }
        public decimal HandStep { get; }
        public int AutomationUnlockPrice { get; }

        public long Reward(int round, int champions, int kills, int grandChampions = 0) =>
            round / RoundsPerStone + (long)champions * ChampionReward + GrandChampionBonus(grandChampions) +
            kills / KillsPerStone;

        internal long GrandChampionBonus(int kills) => (long)kills * GrandChampionReward;

        public long Price(int level) => BasePrice + (long)level * PriceStep;
    }

    public sealed class PrestigeProgress
    {
        private readonly int[] _levels;

        public PrestigeProgress(long stones = 0, int bestRound = 0, int[] levels = null, int completedRuns = 0)
        {
            var upgradeCount = Enum.GetValues(typeof(PermanentUpgrade)).Length;
            if (stones < 0 || bestRound < 0 || completedRuns < 0 ||
                (levels != null && ((levels.Length != upgradeCount && levels.Length != (int)PermanentUpgrade.Automation) ||
                    Array.Exists(levels, value => value < 0) ||
                    (levels.Length == upgradeCount && levels[(int)PermanentUpgrade.Automation] > 1))))
            {
                throw new ArgumentException("Invalid permanent progress.");
            }
            Stones = stones;
            BestRound = bestRound;
            CompletedRuns = completedRuns;
            _levels = new int[upgradeCount];
            if (levels != null) Array.Copy(levels, _levels, levels.Length);
        }

        public long Stones { get; private set; }
        public int BestRound { get; private set; }
        public int CompletedRuns { get; private set; }
        public bool AutomationUnlocked => GetLevel(PermanentUpgrade.Automation) != 0;
        public int GetLevel(PermanentUpgrade upgrade) => _levels[(int)upgrade];
        public int[] CopyLevels() => (int[])_levels.Clone();

        public void RecordRound(int round) => BestRound = Math.Max(BestRound, round);

        internal void CreditCollapse(int round, long reward)
        {
            RecordRound(round);
            CreditStones(reward);
            if (CompletedRuns < int.MaxValue) CompletedRuns++;
        }

        internal long CreditStones(long reward)
        {
            var credited = Math.Min(long.MaxValue - Stones, reward);
            Stones += credited;
            return credited;
        }

        public bool TryUpgrade(PermanentUpgrade upgrade, PrestigeRules rules, int slotCapacity)
        {
            var index = (int)upgrade;
            if (index < 0 || index >= _levels.Length)
                return false;
            var level = _levels[index];
            var price = upgrade == PermanentUpgrade.Automation ? rules.AutomationUnlockPrice : rules.Price(level);
            if ((upgrade == PermanentUpgrade.StartingSlot && level >= slotCapacity) ||
                (upgrade == PermanentUpgrade.Automation && level != 0) || level == int.MaxValue || Stones < price)
                return false;
            if ((upgrade == PermanentUpgrade.StartingGold && (long)rules.GoldStep * (level + 1) > int.MaxValue) ||
                (upgrade == PermanentUpgrade.RoomAttack && (long)rules.AttackStep * (level + 1) > int.MaxValue))
                return false;

            Stones -= price;
            _levels[index]++;
            return true;
        }

        public PrestigeBonuses GetBonuses(PrestigeRules rules) => new PrestigeBonuses(
            checked(GetLevel(PermanentUpgrade.StartingGold) * rules.GoldStep),
            checked(GetLevel(PermanentUpgrade.RoomAttack) * rules.AttackStep),
            GetLevel(PermanentUpgrade.SuitBonus) * rules.SuitStep, GetLevel(PermanentUpgrade.StartingSlot),
            GetLevel(PermanentUpgrade.HandBonus) * rules.HandStep, AutomationUnlocked);
    }
}
