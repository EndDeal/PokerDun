using System;
using System.Collections;
using System.Collections.Generic;
using PokerDungeon.Application.Siege;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private const string MusicPref = "Siege.Music";
        private const string FxPref = "Siege.Effects";
        private readonly Dictionary<string, AudioClip> _fxClips = new();
        private readonly Dictionary<string, AudioSource> _score = new();
        private static readonly string[] Pieces =
            { "Title", "Table", "Battle", "Merchant", "Elite", "Lance", "Emperor", "Won", "Lost" };
        private readonly HashSet<string> _loadingPieces = new();
        private string _mixPiece, _requestedPiece;
        private readonly AudioSource[] _voices = new AudioSource[10];
        private readonly float[] _gain = new float[10];
        private bool _sound, _music;
        private string _piece, _warning;
        private float _duckUntil, _duck = 1, _nextCombatSound, _nextProc, _nextCat;
        private int _hitIndex, _cardIndex, _accentIndex;
        private SiegeRun _audibleRun;
        private bool _rewardShown;
        private int _heardEliteStrike;
        private float _nextSignatureSound;
        private float _nextLightImpact;
        private (SiegeRun Run, int Frame, string Name, float Gain, int Rank) _pendingImpact;
        private static readonly string[] Deals = { "Deal0", "Deal1", "Deal2" };
        private static readonly string[] Flips = { "Flip0", "Flip1", "Flip2" };
        private static readonly string[] Hits = { "Hit0", "Hit1", "Hit2" };

        private AudioSource NewVoice(int priority)
        {
            var voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0;
            voice.priority = priority;
            voice.volume = 0;
            return voice;
        }

        private void SetupSound()
        {
            bool test = UnityEngine.Application.isBatchMode;
            _music = test || PlayerPrefs.GetInt(MusicPref, 1) != 0;
            _sound = test || PlayerPrefs.GetInt(FxPref, 1) != 0;
            foreach (var clip in Resources.LoadAll<AudioClip>("SiegeAudio/Fx"))
                _fxClips.Add(clip.name, clip);
            // Keep the voices (and paused positions) per track, but avoid loading the
            // whole PCM score before the first title frame. Muted starts need no music.
            foreach (string piece in Pieces)
            {
                var source = NewVoice(80);
                source.loop = piece is not ("Won" or "Lost");
                _score.Add(piece, source);
            }
            for (int i = 0; i < _voices.Length; i++) _voices[i] = NewVoice(i < 3 ? 20 : 60);
            SelectMusic("Title");
        }

        private string Track()
        {
            if (_run == null) return "Title";
            if (_run.IsMarket) return "Merchant";
            if (_run.Phase == "won") return "Won";
            if (_run.Phase == "lost") return "Lost";
            if (_run.Phase != "battle") return "Table";
            return _run.Wave switch
            {
                30 => "Lance", 50 => "Emperor", 10 or 20 or 40 => "Elite", _ => "Battle"
            };
        }

        private static void PlayOrResume(AudioSource source)
        {
            if (source.isPlaying) return;
            if (source.loop && source.timeSamples > 0) source.UnPause();
            else source.Play();
        }

        private void RequestPiece(string piece)
        {
            _requestedPiece = piece;
            if (_score[piece].clip) BeginPiece(piece);
            else CachePiece(piece);
        }

        private void CachePiece(string piece)
        {
            if (!_score[piece].clip && _loadingPieces.Add(piece)) StartCoroutine(LoadPiece(piece));
        }

        private IEnumerator LoadPiece(string piece)
        {
            var request = Resources.LoadAsync<AudioClip>("SiegeAudio/Music/" + piece);
            yield return request;
            _loadingPieces.Remove(piece);
            var clip = request.asset as AudioClip;
            if (!clip)
            {
                Debug.LogError("Missing Siege music " + piece, this);
                yield break;
            }
            _score[piece].clip = clip;
            // Slow loads may finish after a skip, another phase, or a mute.
            if (_music && _requestedPiece == piece) BeginPiece(piece);
        }

        private void BeginPiece(string piece)
        {
            _mixPiece = piece;
            var next = _score[piece];
            if (!next.loop) next.Stop();
            PlayOrResume(next);
        }

        private void SelectMusic(string piece)
        {
            if (_piece == piece) return;
            _piece = piece;
            if (_music) RequestPiece(piece);
            if (piece == "Merchant")
            {
                Fx("Hello", .21f);
                _nextCat = Time.unscaledTime + 1.3f;
            }
        }

        private void LateUpdate()
        {
            if (_pendingSetRelic >= 0) ShowNewSets();
            if (_audibleRun != _run)
            {
                _audibleRun = _run;
                _warning = null;
                _rewardShown = false;
                _heardEliteStrike = 0;
                _nextSignatureSound = _nextCombatSound = _nextLightImpact = 0;
                _duckUntil = 0;
            }
            SelectMusic(Track());
            // Observe the resolved strike once, independently of UI redraws and preview lanes.
            int strike = _run?.Phase == "battle"
                ? (_run.VolleyActive ? _run.VolleyState : _run.EliteStrikeState) : 0;
            if (strike != _heardEliteStrike)
            {
                _heardEliteStrike = strike;
                // An interrupted battle resumes paused and already contains its opening strike.
                // Mark it as heard without replaying the sound from before the checkpoint.
                if (strike != 0 && !_paused)
                {
                    if (_run.VolleyActive && strike>0) SkillAudio("bolt");
                    else
                    {
                        Fx(strike > 0 ? "FirstSlash" : "FrozenSlash", strike > 0 ? .22f : .16f, true);
                        Duck(.26f);
                    }
                }
            }
            if (_run != null)
            {
                if (_run.EliteReward && !_rewardShown) Fx("Reward", .18f);
                _rewardShown = _run.EliteReward;
            }
            bool quiet = _guide || _settings || _paused;
            string warning = _run?.Phase == "battle" && _run.BossHit == 0 ? _run.BossTelegraph : null;
            if (!quiet && warning != _warning)
            {
                _warning = warning;
                if (warning != null)
                {
                    Fx(warning == "sun" ? "WarnSun" : "WarnLance", .28f, true);
                    Duck(.47f);
                }
            }

            if (_pendingImpact.Name != null) FlushImpact();
            float dt = Time.unscaledDeltaTime;
            float target = quiet ? .42f : Time.unscaledTime < _duckUntil ? .53f : 1f;
            _duck = Mathf.MoveTowards(_duck, target, dt * (target < _duck ? 12 : 1.65f));
            // Fade a track out before pausing it. Frequent short waves then resume in the phrase.
            float total = 0;
            foreach (var pair in _score)
            {
                var voice = pair.Value;
                if (!voice.isPlaying) continue;
                float level = _music && pair.Key == _mixPiece ? .45f * _duck : 0;
                float rate = !voice.loop || pair.Key == _mixPiece && target < 1 ? 4f : .9f;
                voice.volume = Mathf.MoveTowards(voice.volume, level, dt * rate);
                if (level == 0 && voice.volume == 0)
                {
                    if (voice.loop) voice.Pause();
                    else voice.Stop();
                }
                total += voice.volume;
            }
            if (total > .45f)
                foreach (var pair in _score) pair.Value.volume *= .45f / total;
        }

        private void Duck(float seconds)
        {
            if (_sound) _duckUntil = Mathf.Max(_duckUntil, Time.unscaledTime + seconds);
        }

        // Reserve three voices for the hand, heartbeats, player actions and boss tells.
        // The gain budget prevents late-wave clusters from swamping these cues.
        private void Fx(string name, float gain, bool priority = false)
        {
            if (!_sound || !isActiveAndEnabled) return;
            if (!_fxClips.TryGetValue(name, out var clip))
            {
                Debug.LogError("Missing Siege effect " + name, this);
                return;
            }
            int free = -1;
            float used = 0;
            for (int i = 0; i < _voices.Length; i++)
            {
                if (_voices[i].isPlaying) used += _gain[i];
                else if (free < 0 && (priority || i >= 3)) free = i;
            }
            if (free < 0) return;
            // A warning and a potion can still be ringing when the third sun strike lands.
            // Reduce the older tails instead of losing the new attack to their combined gain.
            if (priority && used + gain > .76f)
            {
                float scale = (.76f - gain) / used;
                for (int i = 0; i < _voices.Length; i++)
                {
                    if (!_voices[i].isPlaying) continue;
                    _gain[i] *= scale;
                    _voices[i].volume = _gain[i];
                }
            }
            if (!priority) gain = Mathf.Min(gain, .49f - used);
            if (gain < .025f) return;
            if (priority)
            {
                _nextCombatSound = Time.unscaledTime + .18f;
                _nextSignatureSound = Mathf.Max(_nextSignatureSound, _nextCombatSound);
            }
            var voice = _voices[free];
            _gain[free] = voice.volume = gain;
            voice.clip = clip;
            voice.Play();
        }

        private void UiSound(string name)
        {
            if (name.StartsWith("Card", StringComparison.Ordinal) || name == "한 번에 공개") return;
            string effect = name switch
            {
                "설정" or "정지" or "일시정지" => "Pause",
                "족보" or "도감" => "Page",
                "닫기" or "넘기기" or "지나가기" or "취소" => "Dismiss",
                "1배속" or "2배속" or "3배속" or "4배속" => "Speed",
                "전투 시작" => "Start",
                _ => "Click"
            };
            Fx(effect, .082f);
        }

        private bool ImpactsEnabled => _sound && !_paused && !_guide && !_settings && !_confirmQuit &&
            !_savedOnPause && !_screenRecovery && isActiveAndEnabled;

        // A projectile and its critical hit can arrive in either order during one tick.
        // Keep one candidate until this frame's boss tells have had first refusal.
        private void CombatSound(string name, float gain)
        {
            if (Time.unscaledTime < _nextCombatSound || !ImpactsEnabled) return;
            if (_run == null)
            {
                PlayImpact(name, gain);
                return;
            }
            if (_run.Phase != "battle") return;
            int rank = name switch
            {
                "Crit" or "Revive" => 5,
                "Cleave" or "Breath" or "RoyalBomb" => 4,
                "Guard" or "GuardAlt" or "Combo" or "Charge" or "Plate" => 3,
                "Bolt" or "RoyalBolt" or "Area" => 2,
                _ => 1
            };
            if (rank <= 2 && Time.unscaledTime < _nextLightImpact) return;
            if (_pendingImpact.Run == _run && _pendingImpact.Frame == Time.frameCount &&
                _pendingImpact.Rank >= rank) return;
            _pendingImpact = (_run, Time.frameCount, name, gain, rank);
        }

        private void FlushImpact()
        {
            var impact = _pendingImpact;
            _pendingImpact = default;
            if (impact.Frame != Time.frameCount || impact.Run != _run || _run?.Phase != "battle" ||
                !ImpactsEnabled || Time.unscaledTime < _nextCombatSound) return;
            PlayImpact(impact.Name, impact.Gain);
        }

        private void PlayImpact(string name, float gain)
        {
            _nextCombatSound = Time.unscaledTime + .19f;
            _nextLightImpact = _nextCombatSound + .02f * (_speed - 1);
            if (name == Hits[0]) name = Hits[_hitIndex++ % Hits.Length];
            else if (name == "Crit" && _accentIndex++ % 2 != 0) name = "CritAlt";
            Fx(name, gain);
        }

        private void PlayHit()
        {
            if (Time.unscaledTime >= _nextLightImpact)
                CombatSound(Hits[0], .068f);
        }

        private void SignatureAudio(string key)
        {
            // One distinctive first attack can rise above ordinary hits. Simultaneous
            // signatures share a cooldown and cannot take a reserved boss voice.
            if (!ImpactsEnabled || Time.unscaledTime < _nextSignatureSound) return;
            string effect = key switch
            {
                "h7" => "Fang", "h8" => "Arc", "h9" => "Roar",
                "c7" => "Rime", "c8" => "Siphon", "c9" => "Mend",
                "d7" => "Quake", "d8" => "Lava", "d9" => "Blessing",
                "s7" => "Inferno", "s8" => "Rift", "s9" => "Brand",
                _ => null
            };
            if (effect == null) return;
            _nextSignatureSound = Time.unscaledTime + .28f;
            _nextCombatSound = Time.unscaledTime + .19f;
            Fx(effect, key is "c7" or "s8" ? .104f : .14f);
        }

        private void SkillAudio(string kind)
        {
            if (Time.unscaledTime < _nextCombatSound) return;
            string effect = kind switch
            {
                "crit" => "Crit",
                "combo" => "Combo", "revive" => "Revive", "breath" => "Breath",
                "royalBolt" => "RoyalBolt", "royalBomb" => "RoyalBomb",
                "charge" => "Charge", "plate" => "Plate",
                "cleave" => "Cleave", "bolt" => "Bolt", "area" => "Area", _ => null
            };
            if (effect == null) return;
            float gain = kind switch
            {
                "bolt" or "area" or "royalBolt" => .055f,
                "royalBomb" or "charge" or "plate" => .074f,
                _ => .12f
            };
            CombatSound(effect, gain);
        }

        private void SummonAudio(Actor actor)
        {
            int tier = UnitGrade(actor.Unit.Key) switch { >= 4 => 2, >= 2 => 1, _ => 0 };
            Fx("Summon" + actor.Unit.Key[0] + tier, .17f + tier * .035f, true);
            Duck(.20f);
        }

        private void ProcAudio(int id)
        {
            if (id != 9 && Time.unscaledTime < _nextProc) return;
            _nextProc = Time.unscaledTime + .45f;
            Fx(id == 9 ? "Crown" : _accentIndex++ % 2 == 0 ? "Proc" : "ProcAlt", id == 9 ? .14f : .082f, id == 9);
        }

        private void PurchaseAudio()
        {
            if (Time.unscaledTime < _nextCat) return;
            _nextCat = Time.unscaledTime + 3;
            Fx("Thanks", .13f);
        }

        private void ToggleMusic()
        {
            _music = !_music;
            if (!UnityEngine.Application.isBatchMode) PlayerPrefs.SetInt(MusicPref, _music ? 1 : 0);
            // A settings change must not repeat entry cues such as the merchant greeting.
            if (!_music) _requestedPiece = _mixPiece = null;
            else if (_score[_piece].loop) RequestPiece(_piece);
            Redraw();
        }

        private void ToggleSound()
        {
            _sound = !_sound;
            if (!UnityEngine.Application.isBatchMode) PlayerPrefs.SetInt(FxPref, _sound ? 1 : 0);
            if (!_sound)
            {
                _pendingImpact = default;
                foreach (var voice in _voices) voice.Stop();
                _duckUntil = 0;
            }
            else Fx("Click", .12f);
            Redraw();
        }
    }
}
