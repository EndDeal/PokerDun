using System;
using System.Collections.Generic;

namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        private const double FormationRadiusSquared = 8 * 8;
        // Allow for the float round trip through screen space, below a 0.001-unit adjustment.
        private const double SameFootSquared = .00025 * .00025;
        private readonly Dictionary<int, (SiegeUnit Unit, double X, double Y)> _placements = new();
        private readonly List<SiegeUnit> _settled = new();
        private readonly List<SiegeUnit> _displaced = new();
        private Dictionary<int, SiegeUnit> _moveGroup;
        private List<(SiegeUnit Unit, double X, double Y, bool Pinned)> _lastMove;
        private SiegeBattleReview _moveAttempt;
        private int _moveWave;

        // A new battle replaces LastBattle even when the feather returns to this same wave.
        // Undo is local to the current preparation and is never part of a checkpoint.
        public bool CanUndoFormation => Phase == "prepare" && _lastMove?.Count > 0 &&
            _moveWave == Wave && _moveAttempt == LastBattle;

        private void BeginMove()
        {
            if (IsPractice) return;
            (_lastMove ??= new()).Clear();
            _moveWave = Wave;
            _moveAttempt = LastBattle;
        }

        private void RememberFoot(SiegeUnit unit) =>
            _lastMove?.Add((unit, unit.PosX, unit.PosY, IsPlaced(unit.Id)));

        public bool UndoFormation()
        {
            if (!CanUndoFormation) return false;
            foreach (var foot in _lastMove)
            {
                var unit = foot.Unit;
                unit.PosX = foot.X;
                unit.PosY = foot.Y;
                if (foot.Pinned) _placements[unit.Id] = (unit, foot.X, foot.Y);
                else _placements.Remove(unit.Id);
            }
            _lastMove.Clear();
            return true;
        }

        public bool ThreatensAlly(SiegeUnit unit) => unit != null && unit.Ally && unit.Hp > 0 &&
            InOpeningAttack(unit.PosX, unit.PosY);

        public SiegeUnit NextThreatenedAlly(int afterId)
        {
            if (Phase != "prepare" || IsPractice) return null;
            SiegeUnit first = null;
            bool past = false;
            foreach (var unit in _units)
            {
                if (unit.Id == afterId) past = true;
                if (!ThreatensAlly(unit)) continue;
                first ??= unit;
                if (past && unit.Id != afterId) return unit;
            }
            return first;
        }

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

        public bool CanPlaceUnit(int unitId, double x, double y) =>
            InspectDrop(unitId, x, y, out _);

        private bool InspectDrop(int unitId, double x, double y, out SiegeUnit moving)
        {
            moving = null;
            if (Phase != "prepare" || !InFormation(x, y)) return false;
            foreach (var unit in _units)
            {
                if (!unit.Ally || unit.Hp <= 0) continue;
                if (unit.Id == unitId) moving = unit;
                else if (FootDistanceSquared(unit, x, y) <= FormationRadiusSquared) return false;
            }
            return moving != null && FootDistanceSquared(moving, x, y) > SameFootSquared;
        }

        public bool PlaceUnit(int unitId, double x, double y)
        {
            if (!InspectDrop(unitId, x, y, out var moving)) return false;
            BeginMove();
            RememberFoot(moving);
            PinUnit(moving, x, y);
            return true;
        }

        public bool CanMoveGroup(IReadOnlyList<int> ids, float dx, float dy) =>
            TranslateFormation(ids, dx, dy, false);

        public bool MoveGroup(IReadOnlyList<int> ids, float dx, float dy) =>
            TranslateFormation(ids, dx, dy, true);

        private bool TranslateFormation(IReadOnlyList<int> ids, double dx, double dy, bool commit)
        {
            int count = ids?.Count ?? 0;
            if (Phase != "prepare" || count <= 0 || count > _units.Count ||
                !(dx * dx + dy * dy > SameFootSquared)) return false;

            // Reuse the lookup while dragging. Read every ID once and resolve it against this formation.
            var group = _moveGroup ??= new Dictionary<int, SiegeUnit>(count);
            try
            {
                for (int i = 0; i < count; i++)
                {
                    int id = ids[i];
                    if (id <= 0 || !group.TryAdd(id, null)) return false;
                }
                int found = 0;
                foreach (var unit in _units)
                {
                    if (!group.ContainsKey(unit.Id)) continue;
                    if (!unit.Ally || unit.Hp <= 0 || !InFormation(unit.PosX + dx, unit.PosY + dy)) return false;
                    group[unit.Id] = unit;
                    found++;
                }
                if (found != count) return false;

                // Translation preserves even tightly packed automatic ranks. Only outsiders block a landing.
                foreach (var other in _units)
                {
                    if (!other.Ally || other.Hp <= 0 || group.ContainsKey(other.Id)) continue;
                    foreach (var moving in group.Values)
                        if (FootDistanceSquared(other, moving.PosX + dx, moving.PosY + dy) <= FormationRadiusSquared)
                            return false;
                }

                // No pin is changed until all feet pass. Use the same pins as individual drops and checkpoints.
                if (commit)
                {
                    BeginMove();
                    foreach (var unit in group.Values)
                    {
                        RememberFoot(unit);
                        PinUnit(unit, unit.PosX + dx, unit.PosY + dy);
                    }
                }
                return true;
            }
            finally { group.Clear(); }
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
            BeginMove();
            foreach (var unit in _units)
                if (unit.Ally && unit.Hp > 0) RememberFoot(unit);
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
