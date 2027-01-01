using System;
using System.IO;
using PokerDungeon.Application.Siege;
using PokerDungeon.Infrastructure;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        // One immutable preparation, one step counter, and at most three successful commands.
        // A saved battle cannot re-open the formation, roll another hand, or return used potions.
        private byte[] _beforeBattle;
        private readonly int[] _drinkSteps = new int[BeltSize];
        private readonly int[] _drinkSlots = new int[BeltSize];
        private int _savedStep, _drinkCount;

        private void ResetBattleCursor()
        {
            _beforeBattle = null;
            _drinkCount = _savedStep = 0;
        }

        private void StartBattleCursor()
        {
            ResetBattleCursor();
            if (CanSuspend) _beforeBattle = _run.CaptureProgress();
        }

        private void SaveDrink(int slot)
        {
            if (!CanSuspend) return;
            if (_run.Phase == "battle" && _drinkCount < BeltSize)
            {
                _drinkSteps[_drinkCount] = _run.BattleSteps;
                _drinkSlots[_drinkCount++] = slot;
            }
            SaveProgress();
        }

        private void TrackBattle()
        {
            if (!CanSuspend || _run.Phase != "battle") return;
            // No allocations in the tick loop. Backgrounding and potion input save independently.
            if (_run.BattleSteps - _savedStep >= 120) SaveProgress();
        }

        private byte[] CaptureCursor()
        {
            using var buffer = new MemoryStream(48);
            using var w = new BinaryWriter(buffer);
            _savedStep = _run.BattleSteps;
            w.Write(_savedStep);
            w.Write(_run.BattleRemainder);
            w.Write(_drinkCount);
            for (int i = 0; i < _drinkCount; i++)
            {
                w.Write(_drinkSteps[i]);
                w.Write(_drinkSlots[i]);
            }
            return buffer.ToArray();
        }

        private bool RestoreBattleCursor(SiegeCheckpoint frame)
        {
            if (_run.Phase != "prepare" || frame.Battle.Length < 16) return false;
            using var buffer = new MemoryStream(frame.Battle, false);
            using var r = new BinaryReader(buffer);
            _savedStep = r.ReadInt32();
            double remainder = r.ReadDouble();
            _drinkCount = r.ReadInt32();
            if ((uint)_drinkCount > BeltSize || frame.Battle.Length != 16 + 8 * _drinkCount) return false;
            _beforeBattle = frame.State;
            _battleStart = _run.Mana;
            BeginHonors();
            // Listen only to accounting. The player has already seen the hits and heard the sounds.
            _run.RelicTriggered += CountHonorRelic;
            try
            {
                _run.Fight();
                for (int slot = 0; slot < BeltSize; ++slot) _slotEffects[slot] = _run.OpeningPotionAt(slot);
                for (int i = 0; i < _drinkCount; ++i)
                {
                    int step = _drinkSteps[i] = r.ReadInt32();
                    int slot = _drinkSlots[i] = r.ReadInt32();
                    if ((uint)slot >= BeltSize || step > _savedStep || !_run.ResumeSteps(step, 0)) return false;
                    _slotEffects[slot] = _run.PotionAt(slot);
                    if (!_run.UsePotion(slot)) return false;
                }
                if (!_run.ResumeSteps(_savedStep, remainder)) return false;
                _clock = (float)((_savedStep / 60d + remainder) / 1.2d);
                _paused = true;
                return true;
            }
            finally { _run.RelicTriggered -= CountHonorRelic; }
        }
    }
}
