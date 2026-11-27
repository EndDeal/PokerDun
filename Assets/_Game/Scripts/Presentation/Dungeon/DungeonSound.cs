using System;
using PokerDungeon.Application.Combat;
using UnityEngine;

namespace PokerDungeon.Presentation.Dungeon
{
    internal sealed class DungeonSound
    {
        private readonly AudioSource _source;
        private readonly AudioClip[] _tones;

        public DungeonSound(GameObject owner)
        {
            _source = owner.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.volume = 0.28f;
            _tones = new[]
            {
                Tone("Room impact", 145, 66, 0.13f),
                Tone("Zone hand", 365, 550, 0.26f),
                Tone("Core collapse", 175, 52, 0.45f)
            };
        }

        public void Play(DungeonCombat combat)
        {
            var tone = -1;
            foreach (var item in combat.Events)
            {
                if (item.Kind == CombatEventKind.Defeated) tone = Math.Max(tone, 2);
                if (item.Kind == CombatEventKind.ZoneAttacked || item.Kind == CombatEventKind.ZoneRetriggered)
                    tone = Math.Max(tone, 1);
                if (item.Kind == CombatEventKind.RoomAttacked || item.Kind == CombatEventKind.CoreHit)
                    tone = Math.Max(tone, 0);
            }
            if (tone >= 0) _source.PlayOneShot(_tones[tone]);
        }

        private static AudioClip Tone(string name, float start, float end, float duration)
        {
            const int rate = 22050;
            var samples = new float[Mathf.CeilToInt(rate * duration)];
            var phase = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var t = (float)i / samples.Length;
                phase += Mathf.Lerp(start, end, t) * 2 * Mathf.PI / rate;
                samples[i] = (Mathf.Sin(phase) + Mathf.Sin(phase * 2) * 0.2f) * Mathf.Sin(Mathf.PI * t) * (1 - t);
            }
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public void Destroy()
        {
            foreach (var tone in _tones) UnityEngine.Object.Destroy(tone);
        }
    }
}
