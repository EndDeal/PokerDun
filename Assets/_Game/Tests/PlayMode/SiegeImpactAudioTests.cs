using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using UnityEngine;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeImpactAudioTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private SiegeScreen _screen;
        private GameObject _host;
        private T Read<T>(string key) => (T)typeof(SiegeScreen).GetField(key, Private).GetValue(_screen);
        private void Set(string key, object value) => typeof(SiegeScreen).GetField(key, Private).SetValue(_screen, value);
        private void Call(string method, params object[] args) =>
            typeof(SiegeScreen).GetMethod(method, Private).Invoke(_screen, args);
        private string[] Clips => Read<AudioSource[]>("_voices").Where(v => v.clip).Select(v => v.clip.name).ToArray();

        private SiegeRun Battle()
        {
            var run = SiegeRun.Create(678, Read<string>("_json"), null, 3);
            run.Choose(43);
            run.Reveal(-1);
            run.Fight();
            Assert.That(run.Phase, Is.EqualTo("battle"));
            return run;
        }

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Batch audio checks only.");
            Assert.That(AudioListener.volume, Is.Zero);
            _host = new GameObject("Siege impact test");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen = _host.AddComponent<SiegeScreen>();
            Set("_music", false);
            Set("_run", Battle());
            Call("LateUpdate");
            Assert.That(Clips, Is.Empty);
        }

        [TearDown]
        public void TearDown()
        {
            if (_host) Object.DestroyImmediate(_host);
        }

        [TestCase(1, .19f)]
        [TestCase(2, .21f)]
        [TestCase(3, .23f)]
        [TestCase(4, .25f)]
        public void DenseImpactsKeepOneCriticalAndOnlySpaceOutLightHits(int speed, float gap)
        {
            Set("_speed", speed);
            for (int i = 0; i < 12; i++)
            {
                Call("PlayHit");
                Call("SkillAudio", "bolt");
                Call("CombatSound", "Guard", .105f);
                Call("SkillAudio", "cleave");
                Call("SkillAudio", "crit");
                Call("SkillAudio", "area");
            }
            Assert.That(Clips, Is.Empty);
            Call("LateUpdate");
            Assert.That(Clips, Is.EqualTo(new[] { "Crit" }));
            Assert.That(Read<int>("_accentIndex"), Is.EqualTo(1));
            Assert.That(Read<int>("_hitIndex"), Is.Zero);
            Assert.That(Read<float>("_nextCombatSound"), Is.EqualTo(Time.unscaledTime + .19f).Within(.001f));
            Assert.That(Read<float>("_nextLightImpact"), Is.EqualTo(Time.unscaledTime + gap).Within(.001f));
        }

        [Test]
        public void LightCooldownAllowsHeavyStrikeButNotAnotherProjectile()
        {
            Set("_speed", 4);
            Set("_nextLightImpact", Time.unscaledTime + .04f);
            Call("SkillAudio", "royalBolt");
            Call("PlayHit");
            Call("LateUpdate");
            Assert.That(Clips, Is.Empty);
            Call("SkillAudio", "royalBomb");
            Call("LateUpdate");
            Assert.That(Clips, Is.EqualTo(new[] { "RoyalBomb" }));
        }

        [TestCase("WarnSun")]
        [TestCase("Drink1")]
        [TestCase("Arc")]
        public void ReservedCueOrSignatureSuppressesPendingCritical(string cue)
        {
            Call("SkillAudio", "crit");
            if (cue == "Arc") Call("SignatureAudio", "h8");
            else Call("Fx", cue, .26f, true);
            Call("LateUpdate");
            Assert.That(Clips, Is.EqualTo(new[] { cue }));
        }

        [TestCase("_paused")]
        [TestCase("_settings")]
        [TestCase("_savedOnPause")]
        [TestCase("_sound")]
        public void InterruptedImpactsStaySilentAfterResume(string flag)
        {
            Call("SkillAudio", "crit");
            Set(flag, flag != "_sound");
            Call("LateUpdate");
            Call("PlayHit");
            Call("SignatureAudio", "h8");
            Set(flag, flag == "_sound");
            Call("LateUpdate");
            Assert.That(Clips, Is.Empty);
            Call("PlayHit");
            Call("LateUpdate");
            Assert.That(Clips, Is.EqualTo(new[] { "Hit0" }));
        }

        [Test]
        public void ReplacingBattleDropsPendingStrike()
        {
            Call("SkillAudio", "crit");
            Set("_run", Battle());
            Call("LateUpdate");
            Assert.That(Clips, Is.Empty);
        }
    }
}
