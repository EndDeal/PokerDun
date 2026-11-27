using System;

namespace PokerDungeon.Domain.Combat
{
    public static class CombatMath
    {
        public static int RoundAmount(decimal amount)
        {
            return checked((int)Math.Round(amount, MidpointRounding.AwayFromZero));
        }

        public static int RemainingHealth(int health, int damage)
        {
            return Math.Max(0, health - damage);
        }

        public static int AttackDamage(decimal baseDamage, decimal spadeMultiplier, decimal weaknessMultiplier)
        {
            return RoundAmount(baseDamage * spadeMultiplier * weaknessMultiplier);
        }

        public static int KillReward(int baseGold, int diamondCount, decimal diamondBonus, decimal goldMultiplier = 1m)
        {
            return RoundAmount(baseGold * (1 + diamondCount * diamondBonus) * goldMultiplier);
        }
    }
}
