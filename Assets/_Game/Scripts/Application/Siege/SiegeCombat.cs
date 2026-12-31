using System;

namespace PokerDungeon.Application.Siege
{
    // Copy the positions at impact so the view need not look up a removed unit.
    public readonly struct SiegeCue
    {
        public string Kind { get; }
        public int ActorId { get; }
        public int TargetId { get; }
        public float X { get; }
        public float Y { get; }
        public float TargetX { get; }
        public float TargetY { get; }

        public int Amount { get; }

        internal SiegeCue(string kind, SiegeUnit actor, SiegeUnit target, int amount = 0,
            float? targetX = null, float? targetY = null)
        {
            Amount = amount;
            Kind = kind;
            ActorId = actor.Id;
            TargetId = target.Id;
            X = actor.X;
            Y = actor.Y;
            TargetX = targetX ?? target.X;
            TargetY = targetY ?? target.Y;
        }
    }

    public sealed partial class SiegeRun
    {
        private readonly SiegeUnit[] _targets = new SiegeUnit[4];

        // Synchronous presentation notifications. Listeners must not advance the run.
        public event Action<SiegeCue> Cue;

        private void NotifyStrike(SiegeUnit attacker, SiegeUnit target)
        {
            var notify = Cue;
            if (notify == null) return;

            if (attacker.Key == "king") notify(new SiegeCue("cleave", attacker, target));
            else if (attacker.Stats.Dragon) notify(new SiegeCue("breath", attacker, target));
            else if (attacker.Stats.Area) notify(new SiegeCue("area", attacker, target));
            else if (attacker.Stats.Range > 40) notify(new SiegeCue("bolt", attacker, target));

            if (attacker.Clan == 0 && attacker.Streak > 0) notify(new SiegeCue("combo", attacker, target));
        }

        private void Strike(SiegeUnit attacker, SiegeUnit target)
        {
            if (attacker.Clan == 0)
            {
                attacker.Streak = _elapsed - attacker.LastAttack > _balance.StreakWindow
                    ? 0 : Math.Min(_balance.StreakLimit, attacker.Streak + 1);
                if (attacker.Streak > 0) _traitCounts[0]++;
            }
            attacker.LastAttack = _elapsed;

            bool crit = attacker.Clan == 3 && _combat.Next() < _balance.CritChance;
            if (crit) _traitCounts[3]++; // One critical strike, even with splash damage.
            double factor = StrikeFactor(attacker);
            attacker.Cooldown = Interval(attacker);
            attacker.Swing = .2;

            // Snapshot the splash victims before a death can spawn a replacement.
            bool strong = attacker.Key == "king" || attacker.Stats.Dragon;
            _targets[0] = target;
            int count = 1;
            if (attacker.Key == "king" || attacker.Stats.Area)
            {
                int radius = strong ? 32 : 18;
                foreach (var other in _units)
                {
                    if (other == target || other.Hp <= 0 || other.Ally == attacker.Ally || other.SpawnDelay > 0)
                        continue;
                    double x = other.PosX - target.PosX, y = (other.PosY - target.PosY) * .74;
                    if (x * x + y * y >= radius * radius) continue;
                    _targets[count++] = other;
                    if (count == (strong ? 4 : 3)) break;
                }
            }

            NotifyStrike(attacker, target);
            if (attacker.Ally && RelicTriggered != null)
            {
                // Announce persistent bonuses once, when the first qualifying attack uses them.
                if (!_armyBuffsShown)
                {
                    _armyBuffsShown = true;
                    if (_banner) Trigger(6);
                    if (Has(19) && _missing > 0) Trigger(19);
                    if (Has(22) && _elapsed < _balance.DrumSeconds) Trigger(22);
                    if (_greed) Trigger(28);
                }
                if (attacker.Veteran && !attacker.VeteranCueSent && Has(21))
                {
                    attacker.VeteranCueSent = true;
                    Trigger(21, attacker);
                }
                if (attacker.Streak > 0 && Has(33)) Trigger(33, attacker);
                if (crit && Has(35)) Trigger(35, attacker);
            }
            for (int i = 0; i < count; i++)
            {
                var victim = _targets[i];
                double raw = attacker.Damage * factor;
                if (crit) raw *= Has(35) ? _balance.EyeDamage : _balance.CritDamage;
                if (attacker.Stats.Back) raw *= _balance.BackAttack;
                if (victim.Front) raw *= _balance.FrontDamage;
                if (attacker.Ally && CrownActive) raw *= _balance.CrownAttack;
                if (i > 0) raw *= strong ? _balance.StrongSplash : _balance.Splash;
                bool executed = false;
                if (attacker.Ally)
                {
                    if (Has(38) && (victim.Key == "guard" || victim.Key == "king"))
                    {
                        raw *= _balance.SpearAttack;
                        Trigger(38, victim);
                    }
                    raw += attacker.Carry;
                    attacker.Carry = raw - Round(raw);
                    int remaining = victim.Hp - Round(raw);
                    if (Has(5) && victim.Key != "king" && remaining > 0 && remaining <= _balance.ExecuteHp * victim.MaxHp)
                    {
                        raw = victim.Hp;
                        executed = true;
                    }
                }
                int hpBefore = victim.Hp;
                Receive(victim, raw);
                if (crit && victim.Hp < hpBefore)
                    Cue?.Invoke(new SiegeCue("crit", attacker, victim, hpBefore - Math.Max(0, victim.Hp)));
                if (executed && victim.Hp <= 0) Trigger(5, victim);
                if (victim.Hp <= 0) Fallen(attacker, victim);
                _targets[i] = null;
            }
        }

        private double Interval(SiegeUnit attacker)
        {
            double interval = attacker.Stats.Interval;
            if (!attacker.Ally) return interval;
            interval /= Growth(attacker.Clan, _balance.SpeedGrowth);
            interval /= 1 + (Has(33) ? _balance.ClawSpeed : _balance.StreakSpeed) * attacker.Streak;
            if (_banner) interval /= _balance.BannerSpeed;
            if (Has(22) && _elapsed < _balance.DrumSeconds) interval /= _balance.DrumSpeed;
            return interval;
        }

        private double StrikeFactor(SiegeUnit unit)
        {
            if (!unit.Ally) return 1;
            double factor = unit.Clan == 0 ? _redMoonFactor : 1;
            if (Has(19)) factor *= 1 + _balance.MaskAttack * _missing;
            if (Has(21) && unit.Veteran) factor *= _balance.VeteranAttack;
            if (Has(24) && unit.Hp * 2 <= unit.MaxHp)
            {
                factor *= _balance.FrenzyAttack;
                Trigger(24, unit);
            }
            if (_greed) factor *= _balance.GreedAttack;
            if (Has(37) && !unit.Struck)
            {
                unit.Struck = true;
                factor *= _balance.AxeAttack;
                Trigger(37, unit);
            }
            return factor;
        }

        private void Receive(SiegeUnit victim, double raw)
        {
            if (victim.ShieldUntil > _elapsed) return;
            if (victim.Ally && _potionTicks > 0) raw *= 1 - _balance.PotionReduction;
            double beforeGuard = raw;
            if (victim.Clan == 2) raw *= Has(36) ? _balance.ArmorDamage : _balance.GolemDamage;
            int damage = Math.Max(1, Round(raw));
            if (victim.Ally && damage >= victim.Hp && Has(4) && !_shieldUsed)
            {
                _shieldUsed = true;
                victim.ShieldUntil = _elapsed + _balance.ShieldSeconds;
                Trigger(4, victim);
                return;
            }
            if (victim.Clan == 2 && damage < Round(beforeGuard))
            {
                _traitCounts[2]++;
                Cue?.Invoke(new SiegeCue("guard", victim, victim, Round(beforeGuard) - damage));
            }
            victim.Hp -= damage;
            if (victim.Clan == 2 && RelicTriggered != null && Has(36) &&
                damage < Math.Max(1, Round(beforeGuard * _balance.GolemDamage)))
                Trigger(36, victim);

            if (victim.Clan != 1 || victim.Hp > 0 || victim.Revived) return;
            double roll = _combat.Next();
            if (roll < (Has(34) ? _balance.NeedleChance : _balance.ReviveChance))
            {
                victim.ResetPursuit();
                victim.Revived = true;
                _traitCounts[1]++;
                victim.SpawnDelay = .32;
                victim.Cooldown = .18;
                victim.Swing = 0;
                victim.Hp = (int)Math.Ceiling(victim.MaxHp * _balance.ReviveHp);
                Cue?.Invoke(new SiegeCue("revive", victim, victim));
                if (roll >= _balance.ReviveChance) Trigger(34, victim);
            }
        }

        private void Fallen(SiegeUnit attacker, SiegeUnit victim)
        {
            if (!victim.Ally)
            {
                Mana += victim.Key == "king" ? _balance.KingMana : _balance.KillMana;
                if (attacker != null && Has(20) && attacker.Heal(_balance.RingHeal)) Trigger(20, attacker);
                if (victim.Key == "king")
                {
                    if (victim == _boss)
                    {
                        EndPattern();
                        _boss = null;
                    }
                    _kingDefeated = true;
                    CrownActive = Has(9);
                    if (CrownActive) Trigger(9, victim);
                }
                return;
            }

            // Natural undead revival and fatal-hit protection resolve before the time set.
            if (!_timeUsed && SynergyCount(6) >= 2)
            {
                _timeUsed = true;
                victim.ResetPursuit();
                victim.SpawnDelay = .32;
                victim.Cooldown = .18;
                victim.Swing = 0;
                victim.Hp = (int)Math.Ceiling(victim.MaxHp * _balance.TimeHeal[SynergyCount(6) >= 4 ? 1 : 0]);
                Cue?.Invoke(new SiegeCue("revive", victim, victim));
                return;
            }
            _losses++;
            if (Has(23) && _losses % _balance.CandleLosses == 0) TeamHeal(_balance.CandleHeal, 23);
            if (Has(3) && _losses <= _balance.LossManaLimit)
            {
                Mana += _balance.LossMana;
                if (_balance.LossMana > 0) Trigger(3, victim);
            }
            if (Has(8) && _bones < _balance.BoneLimit)
            {
                _bones++;
                var skeleton = Spawn("c1", 8);
                skeleton.PosX = victim.PosX;
                skeleton.PosY = victim.PosY;
                skeleton.SpawnDelay = .21;
                Trigger(8, skeleton);
            }
        }
    }
}
