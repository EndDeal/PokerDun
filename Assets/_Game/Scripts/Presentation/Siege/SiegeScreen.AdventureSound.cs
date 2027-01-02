using PokerDungeon.Application.Siege;
using UnityEngine;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private SiegeRun _adventureSoundRun;
        private int _adventureSoundWave, _openedEventSounds, _resolvedEventSounds;
        private float _nextMagicPreview, _nextMagicConfirm;

        // ResumeProgress redraws the restored run before LateUpdate adopts it for audio.
        // Never queue a muted cue for playback when a modal closes or sound is enabled.
        private bool CanPlayAdventureSound => _sound && isActiveAndEnabled &&
            _run != null && _run == _audibleRun && _run != _savedRun &&
            !_settings && !_guide && !_paused && !_confirmQuit && !_screenRecovery &&
            !_savedOnPause && _turnSlot < 0;

        private bool TakeEventSound(int eventId, bool result)
        {
            if (_run == null || (uint)eventId >= 22u) return false;
            if (_adventureSoundRun != _run || _adventureSoundWave != _run.Wave)
            {
                _adventureSoundRun = _run;
                _adventureSoundWave = _run.Wave;
                _openedEventSounds = _resolvedEventSounds = 0;
            }

            // Consume even a silent first draw. A resolved event cannot open again.
            int bit = 1 << eventId;
            if ((_resolvedEventSounds & bit) != 0) return false;
            if (result) _resolvedEventSounds |= bit;
            else
            {
                if ((_openedEventSounds & bit) != 0) return false;
                _openedEventSounds |= bit;
            }
            return CanPlayAdventureSound;
        }

        private void PlayEventOpen(int eventId)
        {
            if (!TakeEventSound(eventId, false)) return;
            string clip = eventId < 7 ? "ProcAlt" : eventId < 13 ? "GuardAlt" : "Page";
            Fx(clip, .105f);
        }

        private void PlayEventResult(int eventId, bool positive)
        {
            if (!TakeEventSound(eventId, true)) return;
            Fx(positive ? "Set2" : "Dismiss", positive ? .14f : .10f);
        }

        // Explicit player actions only. A quick confirmation must survive the preview throttle.
        private void PlayCardMagic(bool confirmed)
        {
            if (!CanPlayAdventureSound) return;
            float now = Time.unscaledTime;
            if (now < _nextMagicConfirm) return;
            if (confirmed)
            {
                _nextMagicConfirm = now + .16f;
                Fx("Proc", .125f);
            }
            else if (now >= _nextMagicPreview)
            {
                _nextMagicPreview = now + .18f;
                Fx("Deal1", .075f);
            }
        }
    }
}
