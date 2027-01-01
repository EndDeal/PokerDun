using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeDiagnosticResumeTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private string _folder;
        private GameObject _host;
        private SiegeScreen _screen;

        private static FieldInfo Field(string name) => typeof(SiegeScreen).GetField(name, Private);
        private void Set(string name, object value) => Field(name).SetValue(_screen, value);
        private void Call(string name, params object[] args) =>
            typeof(SiegeScreen).GetMethod(name, Private).Invoke(_screen, args);
        private string Report => File.ReadAllText(Path.Combine(_folder, "SiegeDiagnostic.log"));

        [SetUp]
        public void SetUp()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Only use isolated progress in batch mode.");
            _folder = Path.Combine(UnityEngine.Application.temporaryCachePath, "SiegeDiag-" + Guid.NewGuid().ToString("N"));
            _host = new GameObject("Diagnostic resume test");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen = _host.AddComponent<SiegeScreen>();
            _screen.enabled = false;
            Set("_desktop", false);
            Set("_learned", true);
            Set("_practiceDone", true);
            Set("_diagnosticTiming", Activator.CreateInstance(Field("_diagnosticTiming").FieldType));
            Set("_diagnostics", Activator.CreateInstance(Field("_diagnostics").FieldType, new object[] { _folder }));
            Call("OpenProgress", Path.Combine(_folder, "checkpoint.dat"));
            Call("StartSession", false);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_host) Object.Destroy(_host);
            yield return null;
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test]
        public void InputSaveAndResumeAreDistinctEvents()
        {
            var card = _host.GetComponentsInChildren<Button>().Single(b => b.name == "Relic0");
            card.onClick.Invoke();
            Call("FinishProgressWrite");
            Assert.That(Report, Does.Contain("progress-ok wave=1 phase=draw step=0 last=Relic0"));
            Call("OnApplicationPause", true);
            Call("OnApplicationPause", false);
            Assert.That(Report, Does.Contain("pause-flushed wave=1 phase=draw"));
            Set("_settings", true);
            Call("SaveToTitle");
            Assert.That(Report, Does.Contain("shown title slot=primary/1/draw"));
            Call("ResumeProgress");
            Assert.That(Report, Does.Contain("continued wave=1 phase=draw"));
        }

        [Test]
        public void CompletionUsesQueuedPositionAndRejectionNeverClaimsSuccess()
        {
            var run = (SiegeRun)Field("_run").GetValue(_screen);
            run.Choose(run.Offer[0]);
            Assert.That(run.Phase, Is.EqualTo("draw"));
            Call("FinishProgressWrite");
            Assert.That(Report, Does.Contain("progress-ok wave=1 phase=offer"));
            Set("_progressWrite", Task.FromResult(false));
            Call("TraceProgressQueued");
            Call("FinishProgressWrite");
            Assert.That(Report, Does.Contain("progress-failed wave=1 phase=draw")
                .And.Not.Contain("progress-ok wave=1 phase=draw"));
        }
    }
}
