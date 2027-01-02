using System;
using System.Collections.Generic;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        public bool PhoenixUsed { get; private set; }
        public bool MobileReviveUsed { get; private set; }
        public bool CanMobileRevive => MobileRewardsEnabled && !MobileReviveUsed &&
            Phase == "revive" && _retry != null;
        public bool RetryPending => _retry != null;
        private RetryFrame _retry;
        private HashSet<string> _confirmedUnits;

        // Keep the original objects: placements and run history refer to them by identity.
        // Stats, rank, upgrades, cards and relics cannot change between Fight and FinishWave.
        private readonly struct FighterState
        {
            internal readonly SiegeUnit Unit;
            private readonly int _hp, _dealt, _taken, _blocked, _kills, _assigned;
            private readonly double _x, _y, _cooldown, _carry;

            internal FighterState(SiegeUnit unit)
            {
                Unit = unit;
                _hp = unit.Hp;
                _dealt = unit.Dealt;
                _taken = unit.Taken;
                _blocked = unit.Blocked;
                _kills = unit.Kills;
                _assigned = unit.Assigned;
                _x = unit.PosX;
                _y = unit.PosY;
                _cooldown = unit.Cooldown;
                _carry = unit.Carry;
            }

            internal void Restore()
            {
                Unit.Hp = _hp;
                Unit.Dealt = _dealt;
                Unit.Taken = _taken;
                Unit.Blocked = _blocked;
                Unit.Kills = _kills;
                Unit.Assigned = _assigned;
                Unit.PosX = _x;
                Unit.PosY = _y;
                Unit.Cooldown = _cooldown;
                Unit.Carry = _carry;
                Unit.ResetCombat();
            }
        }

        private sealed class RetryFrame
        {
            internal readonly FighterState[] Fighters;
            internal readonly SiegeRandom Combat;
            internal readonly SiegePotion[] Belt;
            internal readonly int[] Traits;
            internal readonly int Mana, Reserved, PotionDamage, Participants, NextId;

            internal RetryFrame(SiegeRun run)
            {
                Fighters = new FighterState[run._units.Count];
                for (int i = 0; i < Fighters.Length; i++) Fighters[i] = new FighterState(run._units[i]);
                Combat = run._combat.Copy();
                Belt = (SiegePotion[])run._potions.Clone();
                Traits = (int[])run._traitCounts.Clone();
                Mana = run.Mana;
                Reserved = run._reservedPotions;
                PotionDamage = run._potionDamage;
                Participants = run._participants.Count;
                NextId = run._nextId;
            }
        }

        private void CaptureRetry()
        {
            if (!IsPractice && ((!PhoenixUsed && Has(39)) || (MobileRewardsEnabled && !MobileReviveUsed)))
                _retry = new RetryFrame(this);
        }

        private void ResolveDefeat()
        {
            // A feather always resolves first and never consumes the optional mobile retry.
            if (TryReturnToPreparation()) return;
            Phase = _retry != null && MobileRewardsEnabled && !MobileReviveUsed ? "revive" : "lost";
        }

        private bool TryReturnToPreparation()
        {
            if (_retry == null || PhoenixUsed || !Has(39)) return false;
            PhoenixUsed = true;
            ReturnToPreparation();
            Trigger(39);
            return true;
        }

        public bool TryMobileRevive()
        {
            if (!CanMobileRevive) return false;
            MobileReviveUsed = true;
            ReturnToPreparation();
            return true;
        }

        public bool ConfirmMobileDefeat()
        {
            if (!CanMobileRevive) return false;
            ClearRetry();
            Phase = "lost";
            return true;
        }

        private void ReturnToPreparation()
        {
            var frame = _retry;
            _retry = null;

            _units.Clear();
            foreach (var state in frame.Fighters)
            {
                state.Restore();
                _units.Add(state.Unit);
            }
            _participants.RemoveRange(frame.Participants, _participants.Count - frame.Participants);
            _nextId = frame.NextId;
            _combat = frame.Combat;
            Mana = frame.Mana;
            frame.Traits.CopyTo(_traitCounts, 0);
            frame.Belt.CopyTo(_potions, 0);
            _reservedPotions = frame.Reserved;
            _potionDamage = frame.PotionDamage;
            Array.Clear(_openingPotions, 0, _openingPotions.Length);
            ClearPotionEffects();
            _kingDefeated = CrownActive = _timeUsed = _survivorUsed = false;
            _accumulator = _elapsed = _endDelay = 0;
            EliteStrikeState = 0;
            OpeningMissed = false;
            AssignVolley();
            _boss = null;
            EndPattern();
            _thrustDue = false;
            Phase = "prepare";
        }

        // Observation is deferred until victory. Enemies and temporary summons may already be gone.
        private void ClearRetry()
        {
            if (_retry == null) return;
            _confirmedUnits ??= new HashSet<string>(StringComparer.Ordinal);
            foreach (var state in _retry.Fighters)
                _confirmedUnits.Add(SiegeCodex.EncounterKey(state.Unit, Wave));
            for (int i = _retry.Participants; i < _participants.Count; i++)
                _confirmedUnits.Add(_participants[i].Key);
            _retry = null;
        }

        internal bool RecordConfirmedUnits(SiegeCodex codex)
        {
            if (_confirmedUnits == null || _confirmedUnits.Count == 0) return false;
            bool changed = false;
            foreach (string key in _confirmedUnits) changed |= codex.DiscoverUnit(key);
            _confirmedUnits.Clear();
            return changed;
        }
    }
}
