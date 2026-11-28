using System;
using System.Globalization;

namespace PokerDungeon.Domain.Combat
{
    public static class CombatMath
    {
        private static readonly string[] CompactSuffixes = { "", "K", "M", "B", "T" };

        public static long RoundAmount(decimal amount)
        {
            return checked((long)Math.Round(amount, MidpointRounding.AwayFromZero));
        }

        public static long RemainingHealth(long health, long damage)
        {
            return Math.Max(0, health - damage);
        }

        public static long AttackDamage(decimal baseDamage, decimal spadeMultiplier, decimal weaknessMultiplier)
        {
            return RoundAmount(baseDamage * spadeMultiplier * weaknessMultiplier);
        }

        public static long KillReward(long baseGold, int diamondCount, decimal diamondBonus, decimal goldMultiplier = 1m)
        {
            return RoundAmount(baseGold * (1 + diamondCount * diamondBonus) * goldMultiplier);
        }

        public static string FormatCompact(long value) => FormatCompact((decimal)value);

        public static string FormatCompact(decimal value)
        {
            var abs = Math.Abs(value);
            if (abs < 1000m)
            {
                return value.ToString("0.##", CultureInfo.InvariantCulture);
            }

            var unit = 0;
            var scaled = abs;
            while (scaled >= 1000m && unit + 1 < CompactSuffixes.Length)
            {
                scaled /= 1000m;
                unit++;
            }

            var rounded = Math.Round(scaled, 2, MidpointRounding.AwayFromZero);
            if (rounded >= 1000m && unit + 1 < CompactSuffixes.Length)
            {
                rounded = Math.Round(rounded / 1000m, 2, MidpointRounding.AwayFromZero);
                unit++;
            }

            var sign = value < 0 ? "-" : "";
            return $"{sign}{rounded.ToString("0.##", CultureInfo.InvariantCulture)}{CompactSuffixes[unit]}";
        }
    }
}
