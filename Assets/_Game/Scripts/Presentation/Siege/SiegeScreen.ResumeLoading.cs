using UnityEngine;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private struct ResumeCost
        {
            public double Start, Draw, Setup, Castle, Build, Enable, Hud, Hand, Layout, Finish;
            public int Frame, Wave, Units, Strips;
        }

        private ResumeCost _resumeCost;
        private double _resumeReadSeconds;
        private bool _drawingResume, _resumeTracePending;

        private void ReadResumeSlot()
        {
            double start=Time.realtimeSinceStartupAsDouble;
            _resumeSlot=_progressStore.Load(_json,out _savedRun);
            _resumeReadSeconds=Time.realtimeSinceStartupAsDouble-start;
        }

        private void DrawResume(double started)
        {
            _resumeCost=new ResumeCost
            {
                Start=started, Draw=Time.realtimeSinceStartupAsDouble,
                Frame=Time.frameCount, Wave=_run.Wave, Units=_run.Units.Count
            };
            _drawingResume=true;
            try { Redraw(); }
            finally { _drawingResume=false; }
        }

        private void SyncResumedUnits()
        {
            _resumeCost.Castle=Time.realtimeSinceStartupAsDouble;
            int strips=_strips.Count;
            // Populate only an empty field while inactive. OnEnable then registers the finished
            // sprites, hit areas and bars once, before the HUD and input are wired.
            var field=_field.gameObject;
            bool batch=field.activeSelf && _actors.Count==0;
            if (batch)
            {
                int count=_run.Units.Count;
                if (_actors.Capacity<count) _actors.Capacity=count;
                // Five nodes per unit and three more per ally. Leave room for the HUD and badges.
                var root=_field.root;
                int capacity=root.hierarchyCount+count*5+_run.Survivors*3;
                if (root.hierarchyCapacity<capacity) root.hierarchyCapacity=Mathf.NextPowerOfTwo(capacity);
                field.SetActive(false);
            }
            try
            {
                SyncUnits();
                _resumeCost.Build=Time.realtimeSinceStartupAsDouble;
            }
            finally
            {
                if (batch) field.SetActive(true);
            }
            _resumeCost.Enable=Time.realtimeSinceStartupAsDouble;
            _resumeCost.Strips=_strips.Count-strips;
        }

        private void FinishResumeTrace()
        {
            _resumeCost.Finish=Time.realtimeSinceStartupAsDouble;
            _resumeTracePending=_diagnostics?.Available==true && !_screenRecovery && _resumeCost.Hand>0;
        }

        private void TraceResumeCost()
        {
            // Input may run before Update. Measure to the next frame, not this frame's Update.
            var c=_resumeCost;
            if (c.Frame==Time.frameCount) return;
            _resumeTracePending=false;
            if (_diagnostics?.Available!=true) return;
            double next=Time.realtimeSinceStartupAsDouble;
            static int Ms(double seconds) => (int)(seconds*1000+.5);
            _diagnostics.Write($"resume-cost wave={c.Wave} units={c.Units} strips={c.Strips} read={Ms(_resumeReadSeconds)} "+
                $"prepare={Ms(c.Draw-c.Start)} setup={Ms(c.Setup-c.Draw)} castle={Ms(c.Castle-c.Setup)} "+
                $"build={Ms(c.Build-c.Castle)} enable={Ms(c.Enable-c.Build)} hud={Ms(c.Hud-c.Enable)} "+
                $"hand={Ms(c.Hand-c.Hud)} layout={Ms(c.Layout-c.Hand)} finish={Ms(c.Finish-c.Layout)} "+
                $"redraw={Ms(c.Layout-c.Draw)} total={Ms(c.Finish-c.Start)} next={Ms(next-c.Start)}");
        }
    }
}
