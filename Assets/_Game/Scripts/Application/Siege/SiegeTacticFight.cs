using System;
using System.Collections.Generic;

namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        // Plans belong to this attempt only. A retry or a replay rebuilds them from preparation.
        private Dictionary<SiegeUnit, SiegeTactic> _openers;
        private Dictionary<SiegeUnit, List<SiegeUnit>> _protectors;

        private void LockTactics()
        {
            _openers?.Clear();
            _protectors?.Clear();
            if (!TacticsEnabled || IsPractice) return;
            foreach (var unit in _units)
            {
                if (!unit.Ally || unit.Hp <= 0 || !unit.Stats.HasSignature) continue;
                var plan = new SiegeTactic();
                if (!PreviewTactic(unit, unit.X, unit.Y, plan)) continue;
                _openers ??= new Dictionary<SiegeUnit, SiegeTactic>();
                _openers.Add(unit, plan);
                if (unit.Key != "d7") continue;
                _protectors ??= new Dictionary<SiegeUnit, List<SiegeUnit>>();
                for (int i = 0; i < plan.Count; i++)
                {
                    var ally = plan.Target(i);
                    if (ally == unit) continue;
                    if (!_protectors.TryGetValue(ally, out var guards))
                        _protectors.Add(ally, guards = new List<SiegeUnit>());
                    guards.Add(unit);
                }
            }
        }

        private SiegeTactic Opener(SiegeUnit actor) =>
            actor.LastAttack < 0 && actor.Ally && _openers != null && _openers.TryGetValue(actor, out var plan)
                ? plan : null;

        private static bool AvailableTarget(SiegeUnit unit) =>
            unit != null && unit.Hp > 0 && unit.SpawnDelay <= 0;

        private static SiegeUnit PlannedEnemy(SiegeTactic plan)
        {
            if (plan == null || plan.Primary == null || plan.Primary.Ally) return null;
            for (int i = 0; i < plan.Count; i++)
                if (AvailableTarget(plan.Target(i))) return plan.Target(i);
            return null;
        }

        private void LandOpener(SiegeUnit actor, SiegeUnit enemy, SiegeTactic plan)
        {
            float x = plan.EndX, y = plan.EndY;
            // Only a dead primary changes the landing point.
            if (enemy != plan.Primary)
            {
                x = (float)Clamp(enemy.X + plan.EndX - plan.AimX, 43, 453);
                y = (float)Clamp(enemy.Y + plan.EndY - plan.AimY, 10, 126);
            }
            Cue?.Invoke(new SiegeCue(actor.Key == "h7" ? "leap" : "charge", actor, enemy, 0, x, y));
            actor.PosX = x;
            actor.PosY = y;
            actor.ResetPursuit();
            enemy.Assigned++;
            Strike(actor, enemy);
        }

        // Keep every living mark. A casualty opens just one slot, never an extra splash.
        private int MarkedVictims(SiegeTactic plan, SiegeUnit enemy)
        {
            int count = 0;
            for (int i = 0; i < plan.Count; i++)
            {
                var unit = plan.Target(i);
                if (AvailableTarget(unit)) _targets[count++] = unit;
            }
            if (count == 0) _targets[count++] = enemy;
            for (int i = 0; count < plan.Count && i < plan.Count; i++)
            {
                var lost = plan.Target(i);
                if (AvailableTarget(lost)) continue;
                SiegeUnit replacement = null;
                double nearest = double.MaxValue;
                foreach (var other in _units)
                {
                    if (other.Ally || !AvailableTarget(other) || Array.IndexOf(_targets, other, 0, count) >= 0)
                        continue;
                    double dx = other.PosX - lost.PosX, dy = other.PosY - lost.PosY;
                    double distance = dx * dx + dy * dy;
                    if (distance >= nearest) continue;
                    nearest = distance;
                    replacement = other;
                }
                if (replacement == null) break;
                _targets[count++] = replacement;
            }
            return count;
        }

        private SiegeUnit MostWounded(SiegeUnit actor, SiegeTactic plan)
        {
            if (plan != null && AvailableTarget(plan.Primary)) return plan.Primary;
            var target = actor;
            foreach (var ally in _units)
            {
                if (!ally.Ally || !AvailableTarget(ally)) continue;
                if ((long)ally.Hp * target.MaxHp < (long)target.Hp * ally.MaxHp) target = ally;
            }
            return target;
        }

        // A protected ally spends one mark, regardless of overlapping giants. The transferred
        // part has already gone through damage reduction. It cannot trigger another transfer.
        private SiegeUnit ShareHit(SiegeUnit victim, ref int damage, int incoming)
        {
            if (!_protectors.TryGetValue(victim, out var guards)) return null;
            _protectors.Remove(victim);
            int share = Round(damage * (_balance.GuardSharePercent / 100.0));
            if (share <= 0) return null;
            foreach (var giant in guards)
            {
                if (!AvailableTarget(giant)) continue;
                damage -= share;
                // Move the incoming share too, so it cannot count as both blocked and taken.
                victim.Blocked -= Math.Min(victim.Hp, incoming) - Math.Min(victim.Hp, incoming - share);
                giant.Blocked += Math.Min(giant.Hp, share);
                Cue?.Invoke(new SiegeCue("protect", giant, victim, share));
                if (giant.ShieldUntil > _elapsed || ShieldLethalHit(giant, share)) return null;
                CommitDamage(giant, share, share, true);
                return giant.Hp <= 0 ? giant : null;
            }
            return null;
        }
    }
}
