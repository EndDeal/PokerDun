using System;

namespace PokerDungeon.Domain.Combat
{
    public enum RoomEffectKind { Direct, Burn, Poison, Curse, Clone, Explosion }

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
