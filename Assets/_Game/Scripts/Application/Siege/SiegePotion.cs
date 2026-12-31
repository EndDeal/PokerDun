using System;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    public enum SiegePotion { None, Guard, Heal, Fire, Lightning, Acid, Frost }

    public sealed partial class SiegeRun
    {
        private readonly int[] _traitCounts = new int[4];
        private readonly SiegePotion[] _potions;
        private readonly SiegePotion[] _potionStock;
        private readonly SiegeUnit[] _lightningTargets;
        private int _potionTicks;
        private int _frostTicks;
        private int _potionShopWave;

        public int TraitCount(int clan)
        {
            if ((uint)clan >= _traitCounts.Length) throw new ArgumentOutOfRangeException(nameof(clan));
            return _traitCounts[clan];
        }

        // Six visits cover every kind. The shop never advances the card, combat or relic streams.
        private static SiegePotion[] PotionStock(int seed)
        {
            var random = new SiegeRandom(seed ^ 0x506F746E);
            random.Next();
            random.Next();
            return random.Shuffle(new[]
            {
                SiegePotion.Guard, SiegePotion.Heal, SiegePotion.Fire,
                SiegePotion.Lightning, SiegePotion.Acid, SiegePotion.Frost
            });
        }

        public SiegePotion ShopPotion => IsMarket
            ? _potionStock[(Wave / 5 - 1) % _potionStock.Length] : SiegePotion.None;

        public SiegePotion PotionAt(int slot) =>
            (uint)slot < _potions.Length ? _potions[slot] : SiegePotion.None;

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

        public bool BoughtPotion => IsMarket && _potionShopWave == Wave;
        public bool CanBuyPotion => IsMarket && !BoughtPotion &&
            Potions < _potions.Length && Mana >= CurrentPotionPrice;

        public bool BuyPotion()
        {
            if (!CanBuyPotion) return false;
            int slot = Array.IndexOf(_potions, SiegePotion.None);
            _potions[slot] = ShopPotion;
            Mana -= CurrentPotionPrice;
            _potionShopWave = Wave;
            return true;
        }

        public bool CanUsePotionAt(int slot)
        {
            var item = PotionAt(slot);
            if (item == SiegePotion.None || Phase != "battle" || _endDelay > 0 || CastleHp <= 0) return false;
            if (item == SiegePotion.Guard && _potionTicks > 0 || item == SiegePotion.Frost && _frostTicks > 0)
                return false;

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
            switch (item)
            {
                case SiegePotion.Guard:
                    _potionTicks = Math.Max(1, Round(_balance.PotionSeconds / Step));
                    break;
                case SiegePotion.Heal:
                    foreach (var ally in _units)
                    {
                        if (!ally.Ally) continue;
                        int before = ally.Hp;
                        if (ally.Heal(_balance.PotionHeal))
                            Cue?.Invoke(new SiegeCue("potionHeal", ally, ally, ally.Hp - before));
                    }
                    break;
                case SiegePotion.Frost:
                    _frostTicks = Math.Max(1, Round(_balance.FrostSeconds / Step));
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
            Cue?.Invoke(new SiegeCue(effect, enemy, enemy, amount));
            if (enemy.Hp == 0) Fallen(null, enemy);
        }

        private bool Frozen(SiegeUnit unit) => _frostTicks > 0 && !unit.Ally;

        private void AdvanceFrost()
        {
            if (_frostTicks > 0) _frostTicks--;
        }

        private void ResetFrost() => _frostTicks = 0;
    }
}
