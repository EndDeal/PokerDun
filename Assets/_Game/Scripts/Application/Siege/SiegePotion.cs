using System;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    public enum SiegePotion
    {
        None, Guard, Heal, Fire, Lightning, Acid, Frost, Rage, Regen,
        Glove, Copy, Redraw, RedInk, BlackInk, Stone, Oracle, Joker
    }

    public sealed partial class SiegeRun
    {
        private readonly int[] _traitCounts = new int[4];
        private readonly SiegePotion[] _potions;
        private readonly SiegePotion[] _openingPotions = new SiegePotion[ShopPotionCount];
        private int _reservedPotions;
        private readonly SiegePotion[] _potionStock;
        private readonly SiegeUnit[] _lightningTargets;
        private int _potionTicks;
        private int _frostTicks;
        private int _rageTicks, _regenTicks;
        private bool _firstPotionUsed;
        private const int TicksPerSecond = (int)(1 / Step);
        public const int ShopPotionCount = 3;
        private SiegePotion[] _shopPotions;
        private int _soldPotions;

        public int TraitCount(int clan)
        {
            if ((uint)clan >= _traitCounts.Length) throw new ArgumentOutOfRangeException(nameof(clan));
            return _traitCounts[clan];
        }

        // Eight visits cover every kind. The shop never advances the card, combat or relic streams.
        private static SiegePotion[] PotionStock(int seed)
        {
            var random = new SiegeRandom(seed ^ 0x506F746E);
            random.Next();
            random.Next();
            return random.Shuffle(new[]
            {
                SiegePotion.Guard, SiegePotion.Heal, SiegePotion.Fire,
                SiegePotion.Lightning, SiegePotion.Acid, SiegePotion.Frost,
                SiegePotion.Rage, SiegePotion.Regen
            });
        }

        private void StockShopPotions()
        {
            _soldPotions = 0;
            // Rotate through all eight kinds in slot zero. Shuffle the other
            // choices independently, then swap the guaranteed bottle to the front.
            var first = _potionStock[(Wave / 5 - 1) % _potionStock.Length];
            _shopPotions = PotionStock(unchecked(_seed ^ Wave * 13007));
            int index = Array.IndexOf(_shopPotions, first);
            _shopPotions[index] = _shopPotions[0];
            _shopPotions[0] = first;
            if (Adventures && !IsPractice) _shopPotions[2] = ShopSpecial();
        }

        public SiegePotion ShopPotion => ShopPotionAt(0);

        public SiegePotion ShopPotionAt(int slot) =>
            IsMarket && (uint)slot < ShopPotionCount ? _shopPotions[slot] : SiegePotion.None;

        private int ItemBasePrice(SiegePotion item) => IsSpecial(item)
            ? _balance.SpecialPrices[(int)item - (int)SiegePotion.Glove] : _balance.PotionPrice;

        public int StockBasePrice(int slot) => ItemBasePrice(ShopPotionAt(slot));

        public int PotionPriceAt(int slot) => (uint)slot < ShopPotionCount
            ? PriceForSlot(_offer.Count + slot, StockBasePrice(slot)) : _balance.PotionPrice;

        public SiegePotion PotionAt(int slot) =>
            (uint)slot < _potions.Length ? _potions[slot] : SiegePotion.None;

        public bool IsPotionReserved(int slot) => Phase == "prepare" && (uint)slot < _potions.Length &&
            (_reservedPotions & (1 << slot)) != 0;

        public bool TogglePotionReservation(int slot)
        {
            var item = PotionAt(slot);
            if (Phase != "prepare" || item == SiegePotion.None || IsSpecial(item)) return false;
            _reservedPotions ^= 1 << slot;
            return true;
        }

        public SiegePotion OpeningPotionAt(int slot) =>
            Phase == "battle" && (uint)slot < _openingPotions.Length ? _openingPotions[slot] : SiegePotion.None;

        private void UseOpeningPotions()
        {
            int selected = _reservedPotions;
            _reservedPotions = 0;
            // Recheck after each bottle. A previous slot may already have healed the army,
            // activated the same timed effect, or defeated the final enemy.
            for (int slot = 0; slot < _potions.Length; slot++)
            {
                var kind = _potions[slot];
                _openingPotions[slot] = (selected & (1 << slot)) != 0 && UsePotion(slot)
                    ? kind : SiegePotion.None;
            }
        }

        // The shop counts occupied slots. Combat and the review count only bottles.
        public int Potions
        {
            get
            {
                int count = 0;
                foreach (var item in _potions)
                    if (item != SiegePotion.None) count++;
                return count;
            }
        }

        public double PotionSecondsLeft => _potionTicks * Step;
        public double FrostSecondsLeft => _frostTicks * Step;
        public double RageSecondsLeft => _rageTicks * Step;
        public double RegenSecondsLeft => _regenTicks * Step;

        public double EffectSecondsLeft(SiegePotion potion) => potion switch
        {
            SiegePotion.Guard => PotionSecondsLeft,
            SiegePotion.Frost => FrostSecondsLeft,
            SiegePotion.Rage => RageSecondsLeft,
            SiegePotion.Regen => RegenSecondsLeft,
            _ => 0
        };

        public bool BoughtPotion => IsMarket && _soldPotions != 0;
        public bool BoughtPotionAt(int slot) => IsMarket && (uint)slot < ShopPotionCount &&
            (_soldPotions & (1 << slot)) != 0;

        public bool CanBuyPotion => CanBuyPotionAt(0);
        private bool HasPotionStockAndSpace(int slot) => ShopPotionAt(slot) != SiegePotion.None &&
            !BoughtPotionAt(slot) && Potions < _potions.Length;

        public bool CanBuyPotionAt(int slot) => HasPotionStockAndSpace(slot) &&
            (!IsPractice || BoughtRelic && !BoughtPotion) && Mana >= PotionPriceAt(slot);

        public bool BuyPotion() => BuyPotion(0);

        public bool BuyPotion(int slot)
        {
            if (!CanBuyPotionAt(slot)) return false;
            TakeShopPotion(slot);
            Mana -= PotionPriceAt(slot);
            return true;
        }

        private void TakeShopPotion(int slot)
        {
            int empty = Array.IndexOf(_potions, SiegePotion.None);
            _potions[empty] = _shopPotions[slot];
            _soldPotions |= 1 << slot;
        }

        // Selling addresses the belt, not the stall. Keep the gap and the sold-out marker.
        public int PotionSellPriceAt(int slot)
        {
            var item = PotionAt(slot);
            if (!IsMarket || item == SiegePotion.None) return 0;
            return IsSpecial(item) ? ItemBasePrice(item) / 2 : _balance.PotionSellPrice;
        }

        public bool CanSellPotionAt(int slot)
        {
            int refund = PotionSellPriceAt(slot);
            return (!IsPractice || BoughtPotion) && refund > 0 && Mana <= int.MaxValue - refund;
        }

        public bool SellPotion(int slot)
        {
            if (!CanSellPotionAt(slot)) return false;
            Mana += PotionSellPriceAt(slot);
            _potions[slot] = SiegePotion.None;
            return true;
        }

        public bool CanUsePotionAt(int slot)
        {
            var item = PotionAt(slot);
            if (item == SiegePotion.None || IsSpecial(item) || Phase != "battle" || _endDelay > 0) return false;
            if (EffectSecondsLeft(item) > 0) return false;

            // A potion can kill the last enemy between two simulation steps.
            bool hasEnemy = false, hasRecipient = false;
            bool kingPresent = Wave % 10 != 0 || _kingDefeated;
            foreach (var unit in _units)
            {
                if (unit.Hp <= 0) continue;
                if (unit.Ally) hasRecipient |= item != SiegePotion.Heal || unit.Hp < unit.MaxHp;
                else
                {
                    hasEnemy = true;
                    if (unit.Key == "king") kingPresent = true;
                }
                if (hasRecipient && hasEnemy && kingPresent) return true;
            }
            return false;
        }

        private int FirstUsablePotion()
        {
            for (int slot = 0; slot < _potions.Length; slot++)
                if (CanUsePotionAt(slot)) return slot;
            return -1;
        }

        public bool CanUsePotion => FirstUsablePotion() >= 0;
        public bool UsePotion() => UsePotion(FirstUsablePotion());

        public bool UsePotion(int slot)
        {
            if (!CanUsePotionAt(slot)) return false;
            var item = _potions[slot];
            _potions[slot] = SiegePotion.None;
            CheckEmptyBelt();
            switch (item)
            {
                case SiegePotion.Guard:
                    _potionTicks = Math.Max(1, Round(_balance.PotionSeconds / Step));
                    break;
                case SiegePotion.Heal:
                    HealFromPotion(_balance.PotionHeal);
                    break;
                case SiegePotion.Rage:
                    _rageTicks = _balance.RageSeconds * TicksPerSecond;
                    break;
                case SiegePotion.Regen:
                    _regenTicks = _balance.RegenSeconds * TicksPerSecond;
                    break;
                case SiegePotion.Frost:
                    _frostTicks = Math.Max(1, Round(_balance.FrostSeconds / Step));
                    CancelFrozenAmbush();
                    foreach (var enemy in _units)
                        if (!enemy.Ally && enemy.Hp > 0)
                            Cue?.Invoke(new SiegeCue("potionFrost", enemy, enemy));
                    break;
                case SiegePotion.Fire:
                    SiegeUnit strongest = null;
                    foreach (var enemy in _units)
                        if (!enemy.Ally && enemy.Hp > 0 && (strongest == null || enemy.MaxHp > strongest.MaxHp))
                            strongest = enemy;
                    DamageWithPotion(strongest, _balance.PotionFire, "potionFire");
                    break;
                case SiegePotion.Lightning:
                    CastLightning();
                    break;
                case SiegePotion.Acid:
                    foreach (var enemy in _units)
                        if (!enemy.Ally && enemy.Hp > 0)
                            DamageWithPotion(enemy, _balance.PotionAcid, "potionAcid");
                    break;
            }
            if (!_firstPotionUsed)
            {
                _firstPotionUsed = true;
                if (Has(58)) TeamHeal(_balance.FirstPotionHeal, 58);
            }
            // Resolve a wipe between ticks before the hourglass can heal after combat.
            if (item is SiegePotion.Fire or SiegePotion.Lightning or SiegePotion.Acid &&
                !_units.Exists(u => !u.Ally && u.Hp > 0))
            {
                _units.RemoveAll(u => u.Hp <= 0);
                BeginEndDelay();
            }
            return true;
        }

        private void CastLightning()
        {
            // Rank before dealing damage so a high-HP target can only be hit once. Ties keep spawn order.
            int count = 0;
            foreach (var enemy in _units)
            {
                if (enemy.Ally || enemy.Hp <= 0) continue;
                int i = count;
                while (i > 0 && enemy.Hp > _lightningTargets[i - 1].Hp)
                {
                    if (i < _lightningTargets.Length) _lightningTargets[i] = _lightningTargets[i - 1];
                    i--;
                }
                if (i == _lightningTargets.Length) continue;
                _lightningTargets[i] = enemy;
                if (count < _lightningTargets.Length) count++;
            }
            for (int i = 0; i < count; i++)
            {
                DamageWithPotion(_lightningTargets[i], _balance.PotionLightning, "potionLightning");
                _lightningTargets[i] = null;
            }
        }

        private void DamageWithPotion(SiegeUnit enemy, double fraction, string effect)
        {
            if (enemy.Key == "king") fraction *= _balance.PotionBossScale;
            int amount = Math.Min(enemy.Hp, Math.Max(1, Round(enemy.MaxHp * fraction)));
            enemy.Hp -= amount;
            _potionDamage += amount;
            Cue?.Invoke(new SiegeCue(effect, enemy, enemy, amount));
            if (enemy.Hp == 0) Fallen(null, enemy);
        }

        private bool Frozen(SiegeUnit unit) => _frostTicks > 0 && !unit.Ally;

        private void HealFromPotion(double ratio)
        {
            foreach (var ally in _units)
            {
                if (!ally.Ally || ally.Hp <= 0) continue;
                int before = ally.Hp;
                if (ally.Heal(ratio))
                    Cue?.Invoke(new SiegeCue("potionHeal", ally, ally, ally.Hp - before));
            }
        }

        private void AdvancePotionEffects()
        {
            if (_potionTicks > 0) _potionTicks--;
            if (_frostTicks > 0) _frostTicks--;
            if (_rageTicks > 0) _rageTicks--;
            if (_regenTicks > 0 && --_regenTicks % TicksPerSecond == 0)
                HealFromPotion(_balance.RegenHeal);
        }

        private void ClearPotionEffects() => _potionTicks = _frostTicks = _rageTicks = _regenTicks = 0;
    }
}
