using System.Collections.Generic;
using UnityEngine;

namespace DeadRoute.Audio
{
    /// <summary>
    /// Sons provisorios gerados em codigo (greybox de audio) ate os sons reais do M3. Cada especial tem um timbre
    /// proprio para o jogador "ouvir antes de ver" (GDD seção 8). Clips criados uma vez e reaproveitados.
    /// </summary>
    public static class ProceduralSfx
    {
        public enum Kind : byte { Brute, Spitter, Grabber, Screamer, Bloater, Horde }

        private const int SampleRate = 22050;
        private static readonly Dictionary<Kind, AudioClip> Cache = new();

        public static AudioClip Get(Kind kind)
        {
            if (Cache.TryGetValue(kind, out var clip) && clip != null) return clip;
            clip = Build(kind);
            Cache[kind] = clip;
            return clip;
        }

        private static AudioClip Build(Kind kind)
        {
            var seconds = kind == Kind.Screamer ? 1.2f : 0.9f;
            var samples = new float[(int)(SampleRate * seconds)];
            var rng = new System.Random((int)kind * 7919 + 13);
            var phase = 0.0;

            for (var i = 0; i < samples.Length; i++)
            {
                var t = (float)i / SampleRate;
                var u = t / seconds;
                var envelope = Mathf.Clamp01(u * 12f) * Mathf.Clamp01((1f - u) * 4f);
                var noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float freq, value;

                switch (kind)
                {
                    case Kind.Brute: // rosnado grave e aspero
                        freq = 62f + 8f * Mathf.Sin(t * 9f);
                        phase += freq / SampleRate;
                        value = Saw(phase) * 0.7f + noise * 0.25f;
                        break;
                    case Kind.Spitter: // gorgolejo
                        freq = 260f + 120f * Mathf.Sin(t * 31f);
                        phase += freq / SampleRate;
                        value = Mathf.Sin((float)(phase * Mathf.PI * 2)) * (0.5f + 0.5f * Mathf.Sin(t * 47f)) + noise * 0.1f;
                        break;
                    case Kind.Grabber: // tosse em estalos
                        var click = Mathf.Repeat(t, 0.18f) < 0.05f ? 1f : 0f;
                        value = noise * click * 0.9f;
                        break;
                    case Kind.Screamer: // lamento agudo subindo
                        freq = Mathf.Lerp(700f, 1500f, u);
                        phase += freq / SampleRate;
                        value = Mathf.Sin((float)(phase * Mathf.PI * 2)) * 0.6f + Mathf.Sin((float)(phase * Mathf.PI * 4.02)) * 0.25f;
                        break;
                    case Kind.Bloater: // borbulhas graves
                        freq = 110f + 40f * Mathf.Sin(t * 6f);
                        phase += freq / SampleRate;
                        var bubble = Mathf.Repeat(t, 0.22f) < 0.11f ? 1f : 0.2f;
                        value = Mathf.Sin((float)(phase * Mathf.PI * 2)) * bubble * 0.8f;
                        break;
                    default: // horda: ruido grave crescendo
                        value = noise * 0.6f * u;
                        break;
                }
                samples[i] = Mathf.Clamp(value * envelope * 0.8f, -1f, 1f);
            }

            var clip = AudioClip.Create("Sfx_" + kind, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float Saw(double phase) => (float)(2.0 * (phase - System.Math.Floor(phase + 0.5)));
    }
}
