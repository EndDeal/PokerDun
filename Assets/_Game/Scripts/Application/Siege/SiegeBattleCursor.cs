using System;

namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        public int BattleSteps { get; private set; }
        public double BattleRemainder => _accumulator;

        private void AdvanceBattleStep()
        {
            BattleSteps++;
            if (_endDelay > 0)
            {
                foreach (var unit in _units) unit.Swing = Math.Max(0, unit.Swing - Step);
                _endDelay -= Step;
                if (_endDelay <= 0) FinishWave();
            }
            else SimulateStep();
        }

        // Replay only on a candidate run before binding listeners. Apply each recorded
        // potion between absolute step numbers and discard the candidate if this fails.
        public bool ResumeSteps(int steps, double remainder)
        {
            if (Phase != "battle" || steps < BattleSteps || steps > 60 * 600 ||
                !(remainder >= 0 && remainder < Step)) return false;
            while (BattleSteps < steps)
            {
                AdvanceBattleStep();
                if (Phase != "battle") return false;
            }
            _accumulator = remainder;
            return true;
        }

        // The last step must actually end in a pending decision. Never turn an arbitrary
        // combat checkpoint into a free trip back to preparation.
        public bool ResumeDefeat(int steps)
        {
            if (!MobileRewardsEnabled || steps <= 0 || steps > 60 * 600 ||
                !ResumeSteps(steps - 1, 0)) return false;
            AdvanceBattleStep();
            return CanMobileRevive;
        }
    }
}
