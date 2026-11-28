using System;

namespace PokerDungeon.Domain.Combat
{
    public enum RoomEffectKind { Direct = 0, Burn = 1, Poison = 2, Curse = 3, Explosion = 5 }

    public readonly struct RoomEffect
    {
        public RoomEffect(RoomEffectKind kind, decimal amount)
        {
            if (!Enum.IsDefined(typeof(RoomEffectKind), kind) || amount < 0 ||
                ((kind == RoomEffectKind.Burn || kind == RoomEffectKind.Poison ||
                  kind == RoomEffectKind.Curse || kind == RoomEffectKind.Explosion) && amount == 0))
                throw new ArgumentException($"Invalid room effect '{kind}'.");
            Kind = kind;
            Amount = amount;
        }

        public RoomEffectKind Kind { get; }
        public decimal Amount { get; }

        public RoomEffect Scale(decimal multiplier) => new RoomEffect(Kind, Amount * multiplier);
    }
}
