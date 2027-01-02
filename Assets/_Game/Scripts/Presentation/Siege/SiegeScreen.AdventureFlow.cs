using PokerDungeon.Application.Siege;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;
using EffectIcon = PokerDungeon.Presentation.Siege.SiegeEventToken.Shape;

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
            // One encounter per ten waves. An egg can still be waiting when the next effect starts.
            RectTransform row = null;
            const string boon = "#A2F4CC", penalty = "#FFB0A5";
            if (_run.NextMerchantWave > 0)
            {
                int change = _run.NextMerchantModifier;
                Add(EffectIcon.Coin, $"{_run.NextMerchantWave}R 상점 {Mathf.Abs(change)}% " +
                    (change < 0 ? "할인" : "할증"), change < 0 ? boon : penalty);
            }
            if (_run.AttackEffectRounds > 0)
                Add(EffectIcon.Blades, $"공격력 {_run.EventAttackPercent}% · {_run.AttackEffectRounds}R 남음",
                    _run.EventAttackPercent >= 100 ? boon : penalty);
            if (_run.HealingLocked)
                Add(EffectIcon.Heart, $"회복 봉인 · {_run.HealLockRounds}R 남음", penalty);
            if (_run.HealingTaxed)
                Add(EffectIcon.Heart, $"회복비 +{_data.EventHealTax} · {_run.HealTaxRounds}R 남음", penalty);
            if (_run.SpecialsBlocked)
                Add(EffectIcon.Magician, $"특수 카드 봉인 · {_run.SpecialSealRounds}R 남음", penalty);
            if (_run.ExtraKnightThisRound)
                Add(EffectIcon.Blades, "이번 전투 적 검사 +1", penalty);
            if (_run.EggHatched) Add(EffectIcon.Egg, "화염룡 합류", boon);
            else if (_run.HatchWave > _run.Wave)
                Add(EffectIcon.Egg, $"용의 알 · {_run.HatchWave - _run.Wave}R 후 부화", Gold);

            void Add(EffectIcon shape, string text, string tint)
            {
                if (!row)
                {
                    row = Node(_strip, "EventEffects", 0, 0, 0, 48);
                    row.anchorMin = row.anchorMax = new Vector2(1, .5f);
                    row.anchoredPosition = new Vector2(-12, -26);
                }
                int index = row.childCount;
                float width = Mathf.Min(318, (1600 - 24 - _run.Relics.Count * RelicPitch) / 2);
                var chip = Pic(row, null, -(index + .5f) * width, 24, width - 4, 46, "#191026F2");
                chip.name = "Effect" + shape;
                SiegeEventToken.Put(chip, shape, 23, 23, 38);
                Label(chip, text, (width + 38) / 2, 23, width - 52, 44, 22, tint);
            }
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
            if (_run.EventRewardRelic < 0 || !CelebrateRelic(_run.EventRewardRelic))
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
            else if (ShowLessonPickup()) return;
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
