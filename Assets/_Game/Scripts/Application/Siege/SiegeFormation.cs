using System;
using System.Collections.Generic;

namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        private const double FormationRadiusSquared = 8 * 8;
        private readonly Dictionary<int, (SiegeUnit Unit, double X, double Y)> _placements = new();
        private readonly List<SiegeUnit> _settled = new();
        private readonly List<SiegeUnit> _displaced = new();

        public bool IsPlaced(int unitId) =>
            _placements.TryGetValue(unitId, out var position) && position.Unit.Hp > 0;

        public bool HasPlacements
        {
            get
            {
                foreach (var position in _placements.Values)
                    if (position.Unit.Hp > 0) return true;
                return false;
            }
        }

        // Positive bounds also reject NaN and either infinity.
        private static bool InFormation(double x, double y) =>
            x >= 44 && x <= 240 && y >= 10 && y <= 126;

        private static double FootDistanceSquared(SiegeUnit unit, double x, double y)
        {
            double dx = unit.PosX - x, dy = unit.PosY - y;
            return dx * dx + dy * dy;
        }

        public SiegeUnit SwapTarget(int unitId, double x, double y)
        {
            return InspectDrop(unitId, x, y, out _, out var target) ? target : null;
        }

        private bool InspectDrop(int unitId, double x, double y, out SiegeUnit moving, out SiegeUnit nearest)
        {
            moving = nearest = null;
            if (Phase != "prepare" || !InFormation(x, y)) return false;

            double best = FormationRadiusSquared;
            foreach (var unit in _units)
            {
                if (!unit.Ally || unit.Hp <= 0) continue;
                if (unit.Id == unitId)
                {
                    moving = unit;
                    continue;
                }
                double distance = FootDistanceSquared(unit, x, y);
                if (distance > best || (distance == best && nearest != null)) continue;
                best = distance;
                nearest = unit;
            }
            return moving != null && (moving.PosX != x || moving.PosY != y);
        }

        public bool PlaceUnit(int unitId, double x, double y)
        {
            if (!InspectDrop(unitId, x, y, out var moving, out var nearest)) return false;

            if (nearest != null)
            {
                // Swap exact foot positions, not the cursor position inside the hit radius.
                x = nearest.PosX;
                y = nearest.PosY;
                PinUnit(nearest, moving.PosX, moving.PosY);
            }
            PinUnit(moving, x, y);
            return true;
        }

        private void PinUnit(SiegeUnit unit, double x, double y)
        {
            unit.PosX = x;
            unit.PosY = y;
            _placements[unit.Id] = (unit, x, y);
        }

        public bool ResetFormation()
        {
            if (Phase != "prepare" || !HasPlacements) return false;
            _placements.Clear();
            Deploy();
            return true;
        }

        // Called only after both automatic lines have been laid out. Never rearrange on a drop.
        private void RefreshFormation()
        {
            if (_placements.Count == 0) return;
            foreach (var unit in _units)
            {
                if (!unit.Ally || unit.Hp <= 0 || !_placements.TryGetValue(unit.Id, out var pin)) continue;
                unit.PosX = pin.X;
                unit.PosY = pin.Y;
                _settled.Add(unit);
            }
            // Rebuild from survivors so a fallen unit never passes its position to a new summon.
            _placements.Clear();
            if (_settled.Count == 0) return;
            foreach (var unit in _settled) _placements.Add(unit.Id, (unit, unit.PosX, unit.PosY));

            // Protect all uncontested automatic positions before moving any overlapping allies.
            foreach (var unit in _units)
            {
                if (!unit.Ally || unit.Hp <= 0 || _placements.ContainsKey(unit.Id)) continue;
                if (ClearanceSquared(unit.PosX, unit.PosY) <= FormationRadiusSquared) _displaced.Add(unit);
                else _settled.Add(unit);
            }
            foreach (var unit in _displaced)
            {
                SeparateAutomaticUnit(unit);
                _settled.Add(unit);
            }
            _displaced.Clear();
            _settled.Clear();
        }

        private double ClearanceSquared(double x, double y)
        {
            double nearest = double.MaxValue;
            foreach (var other in _settled)
                nearest = Math.Min(nearest, FootDistanceSquared(other, x, y));
            return nearest;
        }

        private void SeparateAutomaticUnit(SiegeUnit unit)
        {
            // Search outward from the automatic position, without consuming combat randomness.
            double x = unit.PosX, y = unit.PosY;
            double best = ClearanceSquared(x, y);
            for (int radius = 9; radius <= 230; radius += 6)
            {
                int samples = radius + 3;
                for (int i = 0; i < samples; i++)
                {
                    double angle = i * (2 * Math.PI / samples);
                    double px = x + radius * Math.Cos(angle), py = y + radius * Math.Sin(angle);
                    if (!InFormation(px, py)) continue;
                    double distance = ClearanceSquared(px, py);
                    if (distance <= best) continue;
                    // Keep the most open point even if the entire area is crowded.
                    unit.PosX = px;
                    unit.PosY = py;
                    best = distance;
                    if (best > FormationRadiusSquared) return;
                }
            }
        }
    }
}
