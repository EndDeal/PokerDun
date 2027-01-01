using System;
using System.IO;
using PokerDungeon.Application.Siege;
using PokerDungeon.Infrastructure;
using UnityEngine;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private SiegeCodex _codex;
        private SiegeCodexStore _codexStore;
        private readonly int[] _seenTraits = new int[4];
        private int _newUnlocks, _seenUnits;
        private bool _profileDirty, _saveFailed;
        private System.Threading.Tasks.Task<bool> _profileWrite;

        private void LoadCodex()
        {
            // Automated runs must never read or advance the local player's progress.
            if (!UnityEngine.Application.isBatchMode && !string.IsNullOrEmpty(UnityEngine.Application.persistentDataPath))
                _codexStore = new SiegeCodexStore(Path.Combine(UnityEngine.Application.persistentDataPath,"SiegeCodex.json"));
            _codex = _codexStore?.Load() ?? new SiegeCodex();
        }

        private void RecordCareer(SiegeRecord record)
        {
            if (!_codex.RecordResult(record)) return;
            _profileDirty = true;
            QueueProfile();
        }

        private void RecoverCareer()
        {
            if (!_codex.RecoverResults(_history.Records)) return;
            _profileDirty = true;
            QueueProfile();
        }

        private void RecordDiscoveries()
        {
            if (Practice) return;
            _profileDirty |= _codex.Observe(_run);
            _seenUnits = _run.Units.Count;
            QueueProfile();
        }

        private void CaptureCombatProgress()
        {
            if (Practice || _run.RetryPending) return;
            // Do not write to disk for each hit. Only the wave boundary, pause and exit flush counters.
            for (int c=0; c<4; c++)
            {
                int current=_run.TraitCount(c);
                if (current==_seenTraits[c]) continue;
                int before=_codex.TraitTotal(c);
                // Backups and reloaded fights can overlap the latest profile write.
                int delta = _progressStore == null ? current-_seenTraits[c] :
                    (int)Math.Max(0, Math.Min(int.MaxValue,(long)_traitBaseline[c]+current)-before);
                _profileDirty |= _codex.AddTraits(c,delta);
                _seenTraits[c]=current;
                if (before<_data.TraitGoals[c] && _codex.TraitTotal(c)>=_data.TraitGoals[c])
                    _newUnlocks |= 1<<c;
            }
            if (_run.Units.Count!=_seenUnits || _run.Phase!="battle")
            {
                _seenUnits=_run.Units.Count;
                _profileDirty |= _codex.Observe(_run);
            }
            if (_run.Phase!="battle") QueueProfile();
        }

        private bool _returnPaused;
        // Android can deliver a focus loss after the pause has already saved this state.
        private bool _savedOnPause;

        private void OnApplicationPause(bool paused)
        {
            _savedOnPause=false;
            TraceState(paused ? "pause" : "resume");
            if (!paused)
            {
                // A long background frame must not resolve the fight before the player can react.
                if (_returnPaused && _run?.Phase == "battle") Redraw();
                _returnPaused = false;
                return;
            }
            if (!_desktop && _run?.Phase == "battle")
            {
                _paused = true;
                _returnPaused = true;
            }
            InterruptTouches();
            double started=Time.realtimeSinceStartupAsDouble;
            FlushProgress();
            FlushProfile();
            _savedOnPause=CanSuspend && !_progressFailed;
            TraceState("pause-flushed");
            TraceSlowOperation("pause-save",started);
        }

        private void InterruptTouches()
        {
            if (!_root) return;
            if (DraggingArmy || PreviewingTactic || _selectedAllies.Count>0) CloseFormation();
            if (_tip && _getTip!=null) HideTip();
            foreach (var button in _root.GetComponentsInChildren<SiegeButton>())
                if (button.CancelPress()) TraceState("cancel "+button.name);
        }

        private void QueueProfile()
        {
            if (!_profileDirty || _codexStore==null) return;
            _profileWrite=_codexStore.SaveAsync(_codex);
            _profileDirty=false;
        }

        private void FinishProfileWrite()
        {
            if (_profileWrite==null) return;
            var write=_profileWrite;
            // A failed task throws on every GetResult. Consume it once, even on pause.
            _profileWrite=null;
            _saveFailed=!CompleteWrite(write,"codex");
            _profileDirty|=_saveFailed;
        }

        private bool CompleteWrite(System.Threading.Tasks.Task<bool> write,string kind)
        {
            string failure = null;
            try
            {
                if (!write.GetAwaiter().GetResult()) failure = "write rejected";
            }
            catch (Exception error)
            {
                failure = error.GetType().Name;
                Debug.LogWarning($"[Siege] {kind} save failed ({failure})",this);
            }
            if (kind == "progress") TraceProgressResult(write, failure);
            else if (failure != null) TraceState(kind+" "+failure);
            return failure == null;
        }

        // Joining at pause, teardown and run boundaries cannot race a later save.
        private void FlushProfile()
        {
            FinishHistoryWrite();
            if (_historyFailed && _historyStore!=null) _historyFailed=!_historyStore.Save(_history);
            FinishProfileWrite();
            if (!_profileDirty || _codexStore==null) return;
            _saveFailed=!_codexStore.Save(_codex);
            _profileDirty=_saveFailed;
        }

        private void ReturnToTitle()
        {
            FlushProfile();
            DetachRun();
            _wired=null;
            EndSummon();
            ClearEffects();
            ResetEffects();
            Clear(_field);
            Clear(_castle);
            _actors.Clear();
            _actorById.Clear();
            _relicIcons.Clear();
            _unlockRun=null;
            _run=null;
            _coach=!_learned;
            _paused=_guide=_settings=_confirmQuit=false;
            _speed=1;
            _protectUntil=Time.unscaledTime+.18f;
            Redraw();
        }
    }
}
