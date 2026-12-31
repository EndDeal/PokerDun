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

        private void LoadCodex()
        {
            // Automated runs must never read or advance the local player's progress.
            if (!UnityEngine.Application.isBatchMode && !string.IsNullOrEmpty(UnityEngine.Application.persistentDataPath))
                _codexStore = new SiegeCodexStore(Path.Combine(UnityEngine.Application.persistentDataPath,"SiegeCodex.json"));
            _codex = _codexStore?.Load() ?? new SiegeCodex();
        }

        private void RecordDiscoveries()
        {
            _profileDirty |= _codex.Observe(_run);
            _seenUnits = _run.Units.Count;
            FlushProfile();
        }

        private void CaptureCombatProgress()
        {
            // Do not write to disk for each hit. Only the wave boundary, pause and exit flush counters.
            for (int c=0; c<4; c++)
            {
                int current=_run.TraitCount(c);
                if (current==_seenTraits[c]) continue;
                int before=_codex.TraitTotal(c);
                _profileDirty |= _codex.AddTraits(c,current-_seenTraits[c]);
                _seenTraits[c]=current;
                if (before<_data.TraitGoals[c] && _codex.TraitTotal(c)>=_data.TraitGoals[c])
                    _newUnlocks |= 1<<c;
            }
            if (_run.Units.Count!=_seenUnits || _run.Phase!="battle")
            {
                _seenUnits=_run.Units.Count;
                _profileDirty |= _codex.Observe(_run);
            }
            if (_run.Phase!="battle") FlushProfile();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) FlushProfile();
        }

        private void FlushProfile()
        {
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
            _run=null;
            _paused=_guide=_settings=_confirmQuit=false;
            _speed=1;
            _protectUntil=Time.unscaledTime+.18f;
            Redraw();
        }
    }
}
