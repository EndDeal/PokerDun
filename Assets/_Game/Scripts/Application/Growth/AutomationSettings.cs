namespace PokerDungeon.Application.Growth
{
    public sealed class AutomationSettings
    {
        public bool StartNextRound { get; set; }
        public int PromoteRoom { get; set; }
        public int ReforgeRoom { get; set; }
        public string TargetCard { get; set; }
        public bool ChooseRelic { get; set; }
        public RelicEffect RelicPriority { get; set; } = RelicEffect.Attack;
        public int Speed { get; set; } = 1;
    }
}
