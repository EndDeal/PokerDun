using System;
using System.Collections.Generic;

namespace PokerDungeon.Application.Siege
{
    // Reused by placement and by the first attack. Positions are captured before
    // either front moves, while identity stays attached to the original fighter.
    public sealed class SiegeTactic
    {
        public string Key { get; internal set; }
        public int ActorId { get; internal set; }
        public float X { get; internal set; }
        public float Y { get; internal set; }
        public float AimX { get; internal set; }
        public float AimY { get; internal set; }
        public float EndX { get; internal set; }
        public float EndY { get; internal set; }
        public float Radius { get; internal set; }
        public bool Moves { get; internal set; }
        public int Count { get; private set; }
        public SiegeUnit Primary => Count > 0 ? _marks[0].Unit : null;

        private struct Mark
        {
            internal SiegeUnit Unit;
            internal float X, Y;
        }

        private Mark[] _marks = new Mark[4];
        public SiegeUnit Target(int index) => At(index).Unit;
        public float TargetX(int index) => At(index).X;
        public float TargetY(int index) => At(index).Y;

        private Mark At(int index)
        {
            if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
            return _marks[index];
        }

        internal void Reset()
        {
            if (Count != 0) Array.Clear(_marks, 0, Count);
            Count = ActorId = 0;
            Key = null;
            X = Y = AimX = AimY = EndX = EndY = Radius = 0;
            Moves = false;
        }

        internal void MarkUnit(SiegeUnit unit, float x, float y)
        {
            if (Count == _marks.Length) Array.Resize(ref _marks, Count * 2);
            _marks[Count++] = new Mark { Unit = unit, X = x, Y = y };
        }

        internal void MarkUnit(SiegeUnit unit) => MarkUnit(unit, unit.X, unit.Y);
    }

    public sealed partial class SiegeRun
    {
        public bool TacticsEnabled { get; private set; }
        public SiegeRun EnableTactics()
        {
            if (Veterans && !IsPractice && Wave == 1 && Phase == "offer") TacticsEnabled = true;
            return this;
        }

        public bool PreviewTactic(SiegeUnit unit, float x, float y, SiegeTactic plan) =>
            PreviewTactic(unit, x, y, plan, null);

        // A translated party previews the anchor's skill only. Keep every other
        // selected ally at its prospective position, without touching saved pins.
        public bool PreviewTactic(SiegeUnit unit, float x, float y, SiegeTactic plan, IReadOnlyList<int> group)
        {
            if (plan == null) return false;
            plan.Reset();
            if (!TacticsEnabled || IsPractice || Phase is not ("prepare" or "battle") ||
                unit == null || !unit.Ally || !unit.Stats.HasSignature || unit.Hp <= 0 ||
                !(x >= 0 && x <= 460 && y >= 0 && y <= 150) || !_units.Contains(unit)) return false;
            plan.ActorId = unit.Id;
            plan.Key = unit.Key;
            plan.X = plan.AimX = plan.EndX = x;
            plan.Y = plan.AimY = plan.EndY = y;
            if (unit.Key is "d7" or "d9" or "c9")
            {
                PlanSupport(unit, plan, group);
                return true;
            }
            var focus = FirstInLane(plan);
            if (focus == null) return false;
            plan.AimX = plan.EndX = focus.X;
            plan.AimY = plan.EndY = focus.Y;
            switch (unit.Key)
            {
                case "h7":
                case "c8":
                    plan.MarkUnit(focus);
                    plan.Moves = true;
                    plan.EndX = Math.Max(43f, Math.Min(453f, focus.X + (unit.Key == "h7" ? 1 : -1) *
                        (unit.Key == "h7" ? _balance.PounceGap : _balance.ChargeGap)));
                    plan.EndY = Math.Max(10f, Math.Min(126f, focus.Y));
                    break;
                case "h8":
                case "d8":
                    plan.MarkUnit(focus);
                    plan.Radius = unit.Key == "h8" ? _balance.ChainRadius : _balance.EruptionRadius;
                    AddNearest(plan, unit.Key == "h8" ? 2 : 3, false);
                    break;
                case "h9":
                case "s7":
                case "c7":
                    PlanBreath(plan, focus);
                    break;
                default:
                    plan.MarkUnit(focus);
                    break;
            }
            return true;
        }

        private static bool InParty(IReadOnlyList<int> group, int id)
        {
            if (group == null) return false;
            for (int i = 0; i < group.Count; i++) if (group[i] == id) return true;
            return false;
        }

        private void PlanSupport(SiegeUnit actor, SiegeTactic plan, IReadOnlyList<int> group)
        {
            bool shield = actor.Key == "d7";
            bool single = actor.Key == "c9";
            if (shield) plan.Radius = _balance.GuardRadius;
            SiegeUnit patient = null;
            float best = float.MaxValue;
            foreach (var ally in _units)
            {
                if (!ally.Ally || ally.Hp <= 0 || ally.SpawnDelay > 0 || (shield && ally == actor)) continue;
                bool translated = actor == ally || InParty(group, ally.Id);
                float px = actor == ally ? plan.X : ally.X + (translated ? plan.X - actor.X : 0);
                float py = actor == ally ? plan.Y : ally.Y + (translated ? plan.Y - actor.Y : 0);
                float dx = px - plan.X, dy = py - plan.Y;
                float d = dx * dx + dy * dy;
                if (shield && d > plan.Radius * plan.Radius) continue;
                if (!single) { plan.MarkUnit(ally, px, py); continue; }
                if (ally.Hp >= ally.MaxHp) continue;
                if (patient != null)
                {
                    long comparison = (long)ally.Hp * patient.MaxHp - (long)patient.Hp * ally.MaxHp;
                    if (comparison > 0 || comparison == 0 && d >= best) continue;
                }
                patient = ally;
                best = d;
                plan.AimX = plan.EndX = px;
                plan.AimY = plan.EndY = py;
            }
            if (patient != null) plan.MarkUnit(patient, plan.AimX, plan.AimY);
        }

        private static bool Hostile(SiegeUnit u) => !u.Ally && u.Hp > 0 && u.SpawnDelay <= 0;

        private SiegeUnit FirstInLane(SiegeTactic plan)
        {
            // Use the nearest occupied file. A king and the centre rank are
            // one row even though their feet differ by one unit.
            float gap = float.MaxValue, row = 0;
            foreach (var u in _units)
            {
                if (!Hostile(u)) continue;
                float distance = Math.Abs(u.Y - plan.Y);
                if (distance >= gap) continue;
                gap = distance;
                row = u.Y;
            }
            SiegeUnit best = null;
            foreach (var u in _units)
            {
                if (!Hostile(u) || Math.Abs(u.Y - row) > 4) continue;
                if (best == null || PreferLead(plan.Key, u, best)) best = u;
            }
            return best;
        }

        private static bool PreferLead(string key, SiegeUnit u, SiegeUnit current)
        {
            if (key is "s8" or "s9")
            {
                long delta = (long)u.Hp * current.MaxHp - (long)current.Hp * u.MaxHp;
                if (delta == 0) delta = (long)u.MaxHp - current.MaxHp;
                if (delta != 0) return key == "s8" ? delta > 0 : delta < 0;
            }
            return key == "h7" ? u.X > current.X : u.X < current.X;
        }

        private void PlanBreath(SiegeTactic plan, SiegeUnit lead)
        {
            bool beam = plan.Key == "c7";
            bool flame = plan.Key == "s7";
            float reach = beam ? 460 - plan.X : flame ? _balance.FlameReach : _balance.RoarReach;
            float spread = beam ? _balance.FrostHalfWidth : flame ? _balance.FlameSpread : _balance.RoarSpread;
            // If there is no one in the forward strip, turn the centre line
            // towards the nearest occupied row. Never invent a hit off the edge.
            float length = Math.Min(460 - plan.X, Math.Max(lead.X - plan.X, reach));
            plan.EndX = plan.X + length;
            plan.EndY = plan.Y;
            plan.Radius = beam ? spread : spread * length / Math.Max(1, reach);
            if (beam || !InsideBreath(plan, lead))
            {
                float slope = (lead.Y - plan.Y) / Math.Max(1, lead.X - plan.X);
                plan.EndY = Math.Max(10, Math.Min(126, plan.Y + length * slope));
            }
            // Search from the caster, not around the impact, so the front ranks
            // are struck first. In a sparse formation the ray can end at a lone target.
            int limit = plan.Key == "h9" ? 3 : 4;
            AddNearest(plan, limit, true);
            if (plan.Count == 0)
            {
                plan.EndX = lead.X;
                plan.EndY = lead.Y;
                plan.MarkUnit(lead);
            }
            plan.AimX = plan.Primary.X;
            plan.AimY = plan.Primary.Y;
        }

        private static bool InsideBreath(SiegeTactic plan, SiegeUnit u)
        {
            float length = plan.EndX - plan.X, along = u.X - plan.X;
            if (along < 0 || along > length || length <= 0) return false;
            float t = along / length;
            float offset = u.Y - (plan.Y + (plan.EndY - plan.Y) * t);
            float width = plan.Key == "c7" ? plan.Radius : plan.Radius * t;
            return Math.Abs(offset) <= width;
        }

        private void AddNearest(SiegeTactic plan, int limit, bool forward)
        {
            float x = forward ? plan.X : plan.AimX, y = forward ? plan.Y : plan.AimY;
            while (plan.Count < limit)
            {
                SiegeUnit best = null;
                float distance = float.MaxValue;
                foreach (var u in _units)
                {
                    if (!Hostile(u)) continue;
                    float dx = u.X - x, dy = u.Y - y;
                    float d = dx * dx + dy * dy;
                    if (d >= distance || (forward ? !InsideBreath(plan, u) : d > plan.Radius * plan.Radius)) continue;
                    bool taken = false;
                    for (int i = 0; i < plan.Count; i++)
                        if (plan.Target(i) == u) { taken = true; break; }
                    if (taken) continue;
                    best = u;
                    distance = d;
                }
                if (best == null) break;
                plan.MarkUnit(best);
            }
        }
    }
}
