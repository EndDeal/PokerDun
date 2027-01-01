#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
using App = UnityEngine.Application;

namespace PokerDungeon.Presentation.Siege
{
    // Run the unpacked player twice with -batchmode -siegeSmoke. No player profile,
    // normal saves or preferences are used. No arguments are interpreted as paths.
    public sealed partial class SiegeScreen
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void SilenceBatchPlayer()
        {
            if (App.isBatchMode) AudioListener.volume=0f;
        }

        // Unity 6000.6.11f1's 2D Animation package creates a global buffer after
        // scene load even without SpriteSkin. The normal cleanup runs only when
        // its deformation manager has been created. Never touch a live manager.
        private static void ReleaseUnusedSpriteBuffer()
        {
            if (App.unityVersion != "6000.6.11f1") return;
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            try
            {
                var gpu = Type.GetType("UnityEngine.U2D.Animation.GpuDeformationSystem, Unity.2D.Animation.Runtime");
                var manager = gpu?.Assembly.GetType("UnityEngine.U2D.Animation.DeformationManager");
                var owner = manager?.GetField("s_Instance", flags);
                if (owner == null || owner.GetValue(null) != null) return;
                var fallback = gpu.GetField("s_FallbackBuffer", flags)?.GetValue(null) as ComputeBuffer;
                var cleanup = gpu.GetMethod("ClearFallbackBuffer", flags, null, Type.EmptyTypes, null);
                if (fallback == null || !fallback.IsValid() || cleanup == null) return;
                cleanup.Invoke(null, null);
                if (App.isBatchMode) Debug.Log("[Siege] Released idle 2D animation buffer");
            }
            catch (Exception error)
            {
                Debug.LogWarning("[Siege] 2D animation shutdown: " + error.GetType().Name);
            }
        }

        private void Start()
        {
            if (!App.isBatchMode || Array.IndexOf(Environment.GetCommandLineArgs(),"-siegeSmoke")<0) return;
            enabled=false;
            try
            {
                _practiceDone=_learned=true;
                OpenProgress(Path.Combine(App.dataPath,"SiegeSmoke","checkpoint.dat"));
                if (_progressStore.Unreadable || _screenRecovery) throw new InvalidDataException("Startup failed");
                bool resume=HasResume;
                if (resume) ResumeProgress();
                else
                {
                    StartSession(false);
                    ChooseOffer(_run.Offer[0]);
                    _run.Reveal(-1);
                    Redraw();
                }
                if (_run?.Phase=="prepare") BeginBattle();
                if (_run?.Phase!="battle" || _screenRecovery || _actors.Count==0)
                    throw new InvalidOperationException("No active battle");
                int step=_run.BattleSteps;
                _paused=false;
                _run.Tick(.1f);
                Animate();
                Stats();
                Canvas.ForceUpdateCanvases();
                FlushProgress();
                if (_progressFailed || _run.BattleSteps<=step) throw new InvalidOperationException("Checkpoint failed");
                Debug.Log($"[SiegeSmoke] ok resume={resume} wave={_run.Wave} step={step}->{_run.BattleSteps} actors={_actors.Count}");
                App.Quit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                App.Quit(1);
            }
            finally { _progressStore=null; }
        }
    }
}
#endif
