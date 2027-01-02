using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using Unity.Collections;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeAudioTests
    {
        // Background PlayMode runs should never put game audio on the user's speakers.
        // This assembly is excluded from public builds and does not change PlayerPrefs.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void SilenceBatchPlayback()
        {
            if (UnityEngine.Application.isBatchMode) AudioListener.volume = 0f;
        }

        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private SiegeScreen _screen;
        private GameObject _host;
        private T Read<T>(string key) => (T)typeof(SiegeScreen).GetField(key, Private).GetValue(_screen);
        private void Call(string method, params object[] args) =>
            typeof(SiegeScreen).GetMethod(method, Private).Invoke(_screen, args);

        [SetUp]
        public void Setup()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Protect the player's profile.");
            Assert.That(AudioListener.volume, Is.Zero, "Batch output should stay silent.");
            _host = new GameObject("Siege mix test");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen = _host.AddComponent<SiegeScreen>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_host) Object.Destroy(_host);
            yield return null;
        }

        // Only the two full-library inspections need all nine tracks resident.
        private IEnumerator LoadCatalog()
        {
            var tracks = Read<Dictionary<string, AudioSource>>("_score");
            foreach (string name in tracks.Keys) Call("CachePiece", name);
            float deadline = Time.realtimeSinceStartup + 30;
            while (Read<HashSet<string>>("_loadingPieces").Count > 0 && Time.realtimeSinceStartup < deadline)
                yield return null;
            foreach (var track in tracks) Assert.That(track.Value.clip, Is.Not.Null, track.Key);
        }

        [UnityTest]
        public IEnumerator ImportedClipsHaveExactPeriodsAndContinuousBoundaries()
        {
            yield return LoadCatalog();
            var tracks = Read<Dictionary<string, AudioSource>>("_score");
            Assert.That(tracks.Count, Is.EqualTo(9));
            var effects = Read<Dictionary<string, AudioClip>>("_fxClips");
            Assert.That(effects.Count, Is.EqualTo(100));
            foreach (var key in new[] { "FirstSlash", "FrozenSlash", "Charge", "Plate", "RoyalBomb", "RoyalBolt" })
                Assert.That(effects.ContainsKey(key), Is.True, key);
            for (int bottle = 1; bottle <= 8; bottle++)
                Assert.That(effects.ContainsKey("Drink" + bottle), Is.True);
            foreach (var pair in tracks)
            {
                var clip = pair.Value.clip;
                Assert.That(clip.loadState, Is.EqualTo(AudioDataLoadState.Loaded), pair.Key);
                Assert.That(pair.Value.loop, Is.EqualTo(pair.Key is not ("Won" or "Lost")));
                if (!pair.Value.loop) continue;
                int seconds = pair.Key switch { "Title" => 50, "Merchant" or "Lance" => 24, "Elite" => 30, _ => 60 };
                Assert.That(clip.frequency, Is.EqualTo(32000));
                Assert.That(clip.samples, Is.EqualTo(seconds * clip.frequency), pair.Key);
                var edge = new float[2048 * clip.channels];
                Assert.That(clip.GetData(edge, clip.samples - 1024), Is.True);
                for (int ch = 0; ch < clip.channels; ch++)
                {
                    int mid = 1024 * clip.channels + ch;
                    Assert.That(Mathf.Abs(edge[mid] - edge[mid - clip.channels]), Is.LessThan(.06f), pair.Key);
                }
            }
        }

        [UnityTest]
        public IEnumerator SwitchesAtRealMilestonesAndKeepsTogglesIndependent()
        {
            Assert.That(Read<string>("_piece"), Is.EqualTo("Title"));
            Call("ToggleMusic");
            Assert.That(Read<bool>("_sound"), Is.True);
            Call("ToggleSound");
            Call("ToggleMusic");
            Assert.That(Read<bool>("_sound"), Is.False);
            Assert.That(Read<bool>("_music"), Is.True);
            Call("ToggleSound");
            var run = SiegeRun.Create(678, Read<string>("_json"), null, 3);
            typeof(SiegeScreen).GetField("_run", Private).SetValue(_screen, run);
            run.Choose(43);
            // Advance deterministically without creating graphics for 50 waves of simulated events.
            for (int wave = 1; wave <= 50; wave++)
            {
                Assert.That(run.Wave, Is.EqualTo(wave));
                if (run.IsMarket)
                {
                    Check("Merchant");
                    run.Choose(run.Offer[0]);
                }
                Check("Table");
                run.Reveal(-1);
                if (run.Mana >= run.UpgradeCost(3) + (wave % 5 == 4 ? 70 : 0)) run.Upgrade(3);
                run.Fight();
                Check(wave switch { 10 or 20 or 40 => "Elite", 30 => "Lance", 50 => "Emperor", _ => "Battle" });
                run.Tick(120);
                if (!run.EliteReward) continue;
                Check("Table");
                run.Choose(run.Offer[0]);
            }
            Check("Won");
            yield return null;
            Assert.That(Read<string>("_piece"), Is.EqualTo("Won"));
        }

        private void Check(string track)
        {
            Call("LateUpdate");
            Assert.That(Read<string>("_piece"), Is.EqualTo(track));
        }

        [Test]
        public void OpeningDrinkSoundOnlyPlaysForConsumedBottles()
        {
            var run = SiegeRun.Create(678, Read<string>("_json"), null, 3);
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            var slots = (SiegePotion[])typeof(SiegeRun).GetField("_potions", Private).GetValue(run);
            slots[1] = SiegePotion.Heal;
            slots[2] = SiegePotion.Guard;
            typeof(SiegeScreen).GetField("_run", Private).SetValue(_screen, run);
            Call("Redraw");
            var voices = Read<AudioSource[]>("_voices");
            string[] Drinks() => voices.Where(v => v.clip && v.clip.name.StartsWith("Drink", StringComparison.Ordinal))
                .Select(v => v.clip.name).ToArray();
            for (int i = 0; i < 3; i++) Call("PressBottle", i);
            Assert.That(Drinks(), Is.Empty);
            Call("BeginBattle");
            Assert.That(Drinks(), Is.EqualTo(new[] { "Drink1" }));
            Assert.That(run.Potions, Is.EqualTo(2));
            Call("Redraw");
            Assert.That(Drinks(), Is.EqualTo(new[] { "Drink1" }));
        }

        [Test]
        public void FirstAttacksHaveDistinctClipsAndMaskGenericSplash()
        {
            var voices = Read<AudioSource[]>("_voices");
            var heard = new HashSet<string>();
            foreach (var clan in "hcds")
            for (int rank = 7; rank <= 9; rank++)
            {
                foreach (var voice in voices) { voice.Stop(); voice.clip = null; }
                typeof(SiegeScreen).GetField("_nextSignatureSound", Private).SetValue(_screen, 0f);
                string key = clan.ToString() + rank;
                Call("SignatureAudio", key);
                Call("SkillAudio", "area");
                Call("PlayHit");
                var clip = voices.Single(v => v.clip).clip;
                Assert.That(clip.name, Is.Not.EqualTo("Area"), key);
                Assert.That(heard.Add(clip.name), Is.True, key);
            }
        }

        [Test]
        public void SunFinisherSurvivesOverlappingBottleAndWarning()
        {
            var voices = Read<AudioSource[]>("_voices");
            Call("SkillAudio", "area");
            Call("PlayHit");
            Assert.That(voices.Count(v => v.clip), Is.EqualTo(1));
            Call("Fx", "WarnSun", .28f, true);
            Call("Fx", "Drink1", .26f, true);
            Call("Fx", "Sun0", .19f, true);
            Call("Fx", "Sun1", .19f, true);
            Call("Fx", "Sun2", .28f, true);
            Assert.That(voices.Count(v => v.clip), Is.EqualTo(6));
            Assert.That(voices.Single(v => v.clip && v.clip.name == "Sun2").volume,
                Is.EqualTo(.28f).Within(.001f));
            Assert.That(voices.Sum(v => v.volume), Is.LessThanOrEqualTo(.761f));
        }

        [UnityTest, Timeout(360000)]
        public IEnumerator RenderTenLoopsPerTrack()
        {
            if (!Environment.GetCommandLineArgs().Contains("-siegeLoopQA")) Assert.Ignore("Requires -siegeLoopQA.");
            yield return LoadCatalog();
            _screen.enabled = false;
            var tracks = Read<Dictionary<string, AudioSource>>("_score");
            foreach (var source in tracks.Values) source.Stop();
            int rate = AudioSettings.outputSampleRate;
            int fps = Time.captureFramerate;
            Assert.That(AudioSettings.speakerMode, Is.EqualTo(AudioSpeakerMode.Stereo));
            Assert.That(AudioRenderer.Start(), Is.True);
            try
            {
                // The offline renderer now owns the output. Restore the mix only in its buffer.
                AudioListener.volume = 1f;
                // Advance the mix offline by a second per frame without changing the source pitch.
                Time.captureFramerate = 1;
                foreach (var source in tracks.Values)
                {
                    if (!source.loop) continue;
                    int period = Mathf.RoundToInt(source.clip.length * rate);
                    int total = 0;
                    int steps = 0;
                    int crossings = 0;
                    int previous = 0;
                    source.volume = .45f;
                    source.Play();
                    using var stream = File.Create(Path.Combine("Logs", "Loop-" + source.clip.name + ".f32"));
                    while (total < 10 * period + rate)
                    {
                        yield return null;
                        Assert.That(++steps, Is.LessThan(1800));
                        int count = AudioRenderer.GetSampleCountForCaptureFrame();
                        if (count == 0) continue;
                        using var data = new NativeArray<float>(count * 2, Allocator.Temp);
                        Assert.That(AudioRenderer.Render(data), Is.True);
                        if (source.timeSamples < previous) crossings++;
                        previous = source.timeSamples;
                        total += count;
                        var bytes = data.Reinterpret<byte>(sizeof(float)).ToArray();
                        stream.Write(bytes, 0, bytes.Length);
                    }
                    Debug.Log($"[LoopQA] {source.clip.name} rate={rate} frames={total} wraps={crossings}");
                    Assert.That(crossings, Is.EqualTo(10), source.clip.name);
                    source.Stop();
                }
            }
            finally
            {
                AudioListener.volume = 0f;
                Time.captureFramerate = fps;
                AudioRenderer.Stop();
            }
        }

        // Explicit real mix capture for batch QA. Play the actual UI flow, never fake the audio buffer.
        [UnityTest]
        public IEnumerator CapturePracticeMix()
        {
            if (!Environment.GetCommandLineArgs().Contains("-siegeMixQA")) Assert.Ignore("Requires -siegeMixQA.");
            Assert.That(AudioSettings.speakerMode, Is.EqualTo(AudioSpeakerMode.Stereo));
            Assert.That(AudioRenderer.Start(), Is.True);
            int fps = Time.captureFramerate;
            var path = Path.Combine("Logs", "SiegeMix-" + AudioSettings.outputSampleRate + ".f32");
            float peak = 0;
            var heard = new HashSet<string>();
            try
            {
                AudioListener.volume = 1f;
                Time.captureFramerate = 30;
                using var writer = new BinaryWriter(File.Create(path));
                // AudioRenderer advances by capture frames. The hand and battle use unscaled
                // wall time, so pace this offline take even on an uncapped batch editor.
                double nextFrame = Time.realtimeSinceStartupAsDouble;
                for (int frame = 0; frame < 600; frame++)
                {
                    double remaining = nextFrame - Time.realtimeSinceStartupAsDouble;
                    if (remaining > .001) System.Threading.Thread.Sleep((int)(remaining * 1000));
                    // Do not rush the remaining inputs after a slow redraw or an editor stall.
                    nextFrame = Time.realtimeSinceStartupAsDouble + 1.0 / 30;
                    if (frame == 30) Call("StartPractice");
                    var run = Read<SiegeRun>("_run");
                    if (frame == 54) Call("ChooseOffer", run.Offer[0]);
                    if (frame == 71) Call("ChooseAdventureEvent", 0);
                    if (frame >= 90 && frame <= 150 && frame % 15 == 0) Call("TurnCard", (frame-90)/15);
                    // Allow for the manual face opening and the full-hand reading interval.
                    if (frame >= 240 && frame < 357 && run.AwaitingSummon && Read<int>("_turnSlot") < 0)
                    {
                        Assert.That(run.UseSpecial(1, 0, 1), Is.True);
                        Call("PlayCardMagic", false);
                        Call("FinishSpecialReveal");
                    }
                    if (frame == 357)
                    {
                        Assert.That(run.Phase, Is.EqualTo("prepare"));
                        Assert.That(Read<int>("_turnSlot"), Is.EqualTo(-1));
                        Call("BeginBattle");
                    }
                    if (frame == 405) Call("DrinkPotion", 0);
                    if (run != null && run.EliteReward) Call("ChooseOffer", run.Offer[0]);
                    yield return null;
                    foreach (var voice in Read<AudioSource[]>("_voices"))
                        if (voice.clip) heard.Add(voice.clip.name);
                    int length = AudioRenderer.GetSampleCountForCaptureFrame() * 2;
                    if (length == 0) continue;
                    using var data = new NativeArray<float>(length, Allocator.Temp);
                    Assert.That(AudioRenderer.Render(data), Is.True);
                    for (int i = 0; i < data.Length; i++)
                    {
                        peak = Mathf.Max(peak, Mathf.Abs(data[i]));
                        writer.Write(data[i]);
                    }
                }
                Debug.Log($"[AudioQA] {path} peak={peak} cues={string.Join(",",heard)}");
                Assert.That(peak, Is.InRange(.01f, .90f));
                Assert.That(heard, Is.SupersetOf(new[]{"Heartbeat","Hand9","Seal","Summons2","Drink1"}));
            }
            finally
            {
                AudioListener.volume = 0f;
                Time.captureFramerate = fps;
                AudioRenderer.Stop();
            }
        }
    }
}
