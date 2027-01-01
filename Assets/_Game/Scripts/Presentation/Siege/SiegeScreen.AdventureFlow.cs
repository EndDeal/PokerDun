using PokerDungeon.Application.Siege;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private string _eventResult;
        private int _eventShownId, _eventSoundWave;
        private bool _eventPositive;

        private bool ShowingAdventure => _run != null && (_run.HasPendingEvent || _eventResult != null);

        private void ClearEventDisplay()
        {
            _eventResult = null;
            _eventShownId = -1;
            _eventSoundWave = 0;
        }

        private void DisplayEncounterEffects()
        {
            if (!_run.Adventures || Practice || _run.Phase is not ("draw" or "prepare" or "battle")) return;
            string text = _run.EggHatched ? "화염룡 합류" :
                _run.HatchWave > 0 ? $"용의 알   {_run.HatchWave}R 부화" : "";
            if (_run.EventAttackPercent != 100) text += $"  공격력 {_run.EventAttackPercent}%";
            if (_run.HealingLocked) text += "  전체 회복 봉인";
            if (_run.HealingTaxed) text += $"  회복 비용 +{_data.EventHealTax}";
            if (_run.SpecialsBlocked) text += "  특수 카드 봉인";
            if (text.Length == 0) return;
            var chip = Pic(_controls, null, 1358, 109, 425, 43, "#191026E8");
            chip.name = "EventEffects";
            Label(chip, text.Trim(), 212, 21, 408, 39, 22, Gold);
        }

        private void SoundNewEncounter()
        {
            if (!_run.HasPendingEvent || _eventSoundWave == _run.Wave) return;
            _eventSoundWave = _run.Wave;
            PlayEventOpen(_run.PendingEvent);
        }

        private void ChooseAdventureEvent(int choice)
        {
            if (_run == null || !_run.HasPendingEvent || _settings || _guide || _eventResult != null) return;
            int id = _run.PendingEvent;
            bool passed = !Practice && choice == _run.EventChoices - 1;
            if (!_run.ResolveEvent(choice)) return;
            if (passed)
            {
                SaveProgress();
                Redraw();
                return;
            }
            _eventShownId = id;
            _eventPositive = _run.EventPositive;
            PlayEventResult(id, _eventPositive);
            // The reward is already in the checkpoint even if the player quits during the animation.
            if (!Practice)
            {
                _eventResult = _run.EventResult;
                if (_run.EventRewardRelic >= 0) _eventResult += "\n" + Names[_run.EventRewardRelic];
                if (_run.EventRewardUnit != null) _eventResult += "\n" + UnitName(_run.EventRewardUnit);
                RecordDiscoveries();
                SaveProgress();
            }
            Redraw();
        }

        private void CloseAdventureEvent()
        {
            if (_eventResult == null || _settings || _guide) return;
            _eventResult = null;
            Redraw();
        }
    }
}
