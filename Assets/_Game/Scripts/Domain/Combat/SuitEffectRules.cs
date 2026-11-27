using System;
using PokerDungeon.Domain.Cards;

namespace PokerDungeon.Domain.Combat
{
    public sealed class SuitEffectRules
    {
        public const int FullChanceBasisPoints = 10_000;

        public SuitEffectRules(decimal spadeBonus, decimal diamondBonus, decimal heartWeakness, int cloverChanceBasisPoints)
        {
            if (spadeBonus < 0 || diamondBonus < 0 || heartWeakness < 0)
            {
                throw new ArgumentException("Suit bonuses cannot be negative.");
            }
            if (cloverChanceBasisPoints < 0 || cloverChanceBasisPoints > FullChanceBasisPoints)
            {
                throw new ArgumentOutOfRangeException(nameof(cloverChanceBasisPoints), "Clover chance must be in 0–10000 basis points.");
            }

            SpadeBonus = spadeBonus;
            DiamondBonus = diamondBonus;
            HeartWeakness = heartWeakness;
            CloverChanceBasisPoints = cloverChanceBasisPoints;
        }

        public decimal SpadeBonus { get; }
        public decimal DiamondBonus { get; }
        public decimal HeartWeakness { get; }
        public int CloverChanceBasisPoints { get; }

        public decimal GetRoomSpadeMultiplier(CardSuit suit) => suit == CardSuit.Spades ? 1 + SpadeBonus : 1;
        public decimal GetZoneSpadeMultiplier(int spadeCount) => 1 + spadeCount * SpadeBonus;
        public decimal GetWeaknessMultiplier(int heartCount) => 1 + heartCount * HeartWeakness;
        public int GetCloverChance(int cloverCount) => Math.Min(FullChanceBasisPoints, cloverCount * CloverChanceBasisPoints);

        public bool RollClover(int cloverCount, IRandomSource random)
        {
            var chance = GetCloverChance(cloverCount);
            return chance > 0 && random.NextInt(FullChanceBasisPoints) < chance;
        }
    }

    public readonly struct ZoneSuitCounts
    {
        private ZoneSuitCounts(int spades, int diamonds, int hearts, int clovers)
        {
            Spades = spades;
            Diamonds = diamonds;
            Hearts = hearts;
            Clovers = clovers;
        }

        public int Spades { get; }
        public int Diamonds { get; }
        public int Hearts { get; }
        public int Clovers { get; }

        public ZoneSuitCounts WithCard(CardSuit suit) => suit switch
        {
            CardSuit.Spades => new ZoneSuitCounts(Spades + 1, Diamonds, Hearts, Clovers),
            CardSuit.Diamonds => new ZoneSuitCounts(Spades, Diamonds + 1, Hearts, Clovers),
            CardSuit.Hearts => new ZoneSuitCounts(Spades, Diamonds, Hearts + 1, Clovers),
            CardSuit.Clubs => new ZoneSuitCounts(Spades, Diamonds, Hearts, Clovers + 1),
            _ => this
        };
    }
}
