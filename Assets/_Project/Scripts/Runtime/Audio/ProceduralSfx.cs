using System.Collections.Generic;
using UnityEngine;

namespace DeadRoute.Audio
{
    /// <summary>
    /// Sons provisorios gerados em codigo (greybox de audio) ate os sons reais. Cada especial tem um timbre
    /// proprio para o jogador "ouvir antes de ver" (GDD seção 8). Clips criados uma vez e reaproveitados.
    /// Valores do enum sao serializados nos prefabs: só acrescentar no fim.
    /// </summary>
    public static class ProceduralSfx
    {
        public enum Kind : byte
        {
            Brute, Spitter, Grabber, Screamer, Bloater, Horde,
            Pistol, HeavyPistol, Smg, Shotgun, Rifle, Sniper,
            Reload, Melee, Shove, ZombieDeath, Groan, Explosion,
            PlayerHurt, Downed, Revive, UiClick, Pickup, Ambient,
            Weeper, Pouncer, Vomit, Rock,
        }

        public const int SampleRate = 22050;
        public const int KindCount = (int)Kind.Rock + 1;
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
            float[] samples = kind switch
            {
                Kind.Pistol => Gunshot(0.28f, 22f, 0.45f, 150f, 0.5f, 1),
                Kind.HeavyPistol => Gunshot(0.4f, 14f, 0.35f, 95f, 0.8f, 2),
                Kind.Smg => Gunshot(0.17f, 34f, 0.5f, 170f, 0.35f, 3),
                Kind.Shotgun => Gunshot(0.6f, 8f, 0.2f, 60f, 1f, 4),
                Kind.Rifle => Gunshot(0.32f, 18f, 0.6f, 120f, 0.55f, 5),
                Kind.Sniper => Gunshot(0.85f, 6f, 0.55f, 80f, 0.9f, 6),
                Kind.Reload => Reload(),
                Kind.Melee => Whoosh(),
                Kind.Shove => Thud(),
                Kind.ZombieDeath => Growl(0.65f, 150f, 55f, 21),
                Kind.Groan => Growl(1.1f, 105f, 85f, 22),
                Kind.Explosion => Explosion(),
                Kind.PlayerHurt => Voice(0.22f, 190f, 140f),
                Kind.Downed => Voice(0.8f, 230f, 100f),
                Kind.Revive => Chime(new[] { 523f, 784f }, 0.5f),
                Kind.UiClick => Tick(),
                Kind.Pickup => Chime(new[] { 660f, 990f }, 0.22f),
                Kind.Ambient => Wind(),
                _ => Special(kind),
            };
            var clip = AudioClip.Create("Sfx_" + kind, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // ---------- Armas ----------

        /// <summary>Estampido: ruido com queda exponencial, filtrado, mais um "soco" grave.</summary>
        private static float[] Gunshot(float seconds, float decay, float brightness, float bodyFreq, float body, int seed)
        {
            var samples = new float[(int)(SampleRate * seconds)];
            var rng = new System.Random(seed * 101 + 7);
            var low = 0f;
            var phase = 0.0;
            for (var i = 0; i < samples.Length; i++)
            {
                var t = (float)i / SampleRate;
                var noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += (noise - low) * brightness;
                var env = Mathf.Exp(-t * decay);
                var freq = bodyFreq * (1f + 2f * Mathf.Exp(-t * 40f));
                phase += freq / SampleRate;
                var thump = Mathf.Sin((float)(phase * Mathf.PI * 2)) * Mathf.Exp(-t * decay * 1.5f) * body;
                var crack = t < 0.004f ? noise : 0f;
                samples[i] = Mathf.Clamp((low * env + thump + crack * 0.6f) * 0.9f, -1f, 1f);
            }
            return samples;
        }

        private static float[] Reload()
        {
            var samples = new float[(int)(SampleRate * 0.55f)];
            var rng = new System.Random(31);
            for (var i = 0; i < samples.Length; i++)
            {
                var t = (float)i / SampleRate;
                var value = 0f;
                value += Click(t, 0.02f, 2400f, rng) * 0.7f;
                value += Click(t, 0.36f, 1700f, rng);
                samples[i] = Mathf.Clamp(value, -1f, 1f);
            }
            return samples;
        }

        private static float Click(float t, float at, float freq, System.Random rng)
        {
            var dt = t - at;
            if (dt < 0f || dt > 0.06f) return 0f;
            var env = Mathf.Exp(-dt * 90f);
            var noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            return (Mathf.Sin(dt * freq * Mathf.PI * 2) * 0.6f + noise * 0.4f) * env;
        }

        private static float[] Whoosh()
        {
            var samples = new float[(int)(SampleRate * 0.28f)];
            var rng = new System.Random(41);
            float low = 0f, band = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var u = (float)i / samples.Length;
                var noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                var cutoff = 0.05f + 0.25f * Mathf.Sin(u * Mathf.PI);
                low += (noise - low) * cutoff;
                band += (low - band) * 0.5f;
                samples[i] = (low - band * 0.5f) * Mathf.Sin(u * Mathf.PI) * 1.4f;
            }
            return samples;
        }

        private static float[] Thud()
        {
            var samples = new float[(int)(SampleRate * 0.22f)];
            var rng = new System.Random(43);
            var low = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var t = (float)i / SampleRate;
                var noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += (noise - low) * 0.15f;
                var env = Mathf.Exp(-t * 22f);
                samples[i] = (Mathf.Sin(t * 85f * Mathf.PI * 2) * 0.8f + low * 0.8f) * env;
            }
            return samples;
        }

        private static float[] Explosion()
        {
            var samples = new float[(int)(SampleRate * 1.6f)];
            var rng = new System.Random(51);
            float low = 0f, lower = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var t = (float)i / SampleRate;
                var noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += (noise - low) * 0.12f;
                lower += (low - lower) * 0.08f;
                var env = Mathf.Clamp01(t * 200f) * Mathf.Exp(-t * 2.6f);
                var thump = Mathf.Sin(t * (38f + 40f * Mathf.Exp(-t * 6f)) * Mathf.PI * 2) * Mathf.Exp(-t * 4f);
                samples[i] = Mathf.Clamp((lower * 2.2f + low * 0.4f) * env + thump * 0.8f, -1f, 1f);
            }
            return samples;
        }

        // ---------- Zumbis ----------

        /// <summary>Rosnado: dente de serra com vibrato, abafado, caindo de tom.</summary>
        private static float[] Growl(float seconds, float fromFreq, float toFreq, int seed)
        {
            var samples = new float[(int)(SampleRate * seconds)];
            var rng = new System.Random(seed);
            var phase = 0.0;
            float low = 0f, rough = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var t = (float)i / SampleRate;
                var u = t / seconds;
                var freq = Mathf.Lerp(fromFreq, toFreq, u) * (1f + 0.06f * Mathf.Sin(t * 37f));
                phase += freq / SampleRate;
                var noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                rough += (noise - rough) * 0.3f;
                var raw = Saw(phase) * (0.75f + 0.25f * rough);
                low += (raw - low) * 0.18f;
                var env = Mathf.Clamp01(u * 8f) * Mathf.Clamp01((1f - u) * 3f);
                samples[i] = Mathf.Clamp(low * env * 1.6f, -1f, 1f);
            }
            return samples;
        }

        private static float[] Special(Kind kind)
        {
            var seconds = kind switch { Kind.Screamer => 1.2f, Kind.Weeper => 2.4f, Kind.Vomit => 0.8f, _ => 0.9f };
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
                    case Kind.Weeper: // choro: soluços agudos que sobem e caem
                        var sob = Mathf.Repeat(t, 0.6f);
                        freq = 520f + 160f * Mathf.Sin(t * 2.3f) - sob * 180f;
                        phase += freq / SampleRate;
                        value = Mathf.Sin((float)(phase * Mathf.PI * 2)) * (sob < 0.42f ? 0.55f : 0.05f) * (0.8f + 0.2f * Mathf.Sin(t * 37f)) + noise * 0.05f;
                        break;
                    case Kind.Pouncer: // grito rasgado curto
                        freq = Mathf.Lerp(900f, 420f, u);
                        phase += freq / SampleRate;
                        value = Saw(phase) * 0.45f + noise * 0.35f;
                        break;
                    case Kind.Vomit: // jato liquido
                        freq = 90f + 30f * Mathf.Sin(t * 19f);
                        phase += freq / SampleRate;
                        value = noise * 0.55f * (0.6f + 0.4f * Mathf.Sin(t * 53f)) + Mathf.Sin((float)(phase * Mathf.PI * 2)) * 0.3f;
                        break;
                    case Kind.Rock: // pedra raspando e caindo
                        value = noise * (u < 0.15f ? 0.9f : 0.25f * (1f - u));
                        break;
                    default: // horda: ruido grave crescendo
                        value = noise * 0.6f * u;
                        break;
                }
                samples[i] = Mathf.Clamp(value * envelope * 0.8f, -1f, 1f);
            }
            return samples;
        }

        // ---------- Jogador e interface ----------

        private static float[] Voice(float seconds, float fromFreq, float toFreq)
        {
            var samples = new float[(int)(SampleRate * seconds)];
            var phase = 0.0;
            float low = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var t = (float)i / SampleRate;
                var u = t / seconds;
                phase += Mathf.Lerp(fromFreq, toFreq, u) / SampleRate;
                var raw = Saw(phase) * 0.6f + Mathf.Sin((float)(phase * Mathf.PI * 2)) * 0.4f;
                low += (raw - low) * 0.12f;
                var env = Mathf.Clamp01(u * 15f) * Mathf.Clamp01((1f - u) * 2.5f);
                samples[i] = low * env * 1.5f;
            }
            return samples;
        }

        private static float[] Chime(float[] notes, float seconds)
        {
            var samples = new float[(int)(SampleRate * seconds)];
            var step = seconds / notes.Length;
            for (var i = 0; i < samples.Length; i++)
            {
                var t = (float)i / SampleRate;
                var n = Mathf.Min(notes.Length - 1, (int)(t / step));
                var dt = t - n * step;
                var env = Mathf.Clamp01(dt * 300f) * Mathf.Exp(-dt * 9f);
                samples[i] = (Mathf.Sin(dt * notes[n] * Mathf.PI * 2) + 0.3f * Mathf.Sin(dt * notes[n] * Mathf.PI * 4)) * env * 0.5f;
            }
            return samples;
        }

        private static float[] Tick()
        {
            var samples = new float[(int)(SampleRate * 0.05f)];
            for (var i = 0; i < samples.Length; i++)
            {
                var t = (float)i / SampleRate;
                samples[i] = Mathf.Sin(t * 1500f * Mathf.PI * 2) * Mathf.Exp(-t * 120f) * 0.6f;
            }
            return samples;
        }

        /// <summary>Vento abafado em loop (12 s) para o ambiente.</summary>
        private static float[] Wind()
        {
            const float seconds = 12f;
            var samples = new float[(int)(SampleRate * seconds)];
            var rng = new System.Random(61);
            float low = 0f, lower = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var t = (float)i / SampleRate;
                var noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Rajadas periodicas no tamanho do loop (sem emenda audivel).
                var gust = 0.55f + 0.3f * Mathf.Sin(t / seconds * Mathf.PI * 2 * 2) + 0.15f * Mathf.Sin(t / seconds * Mathf.PI * 2 * 5);
                var cutoff = 0.02f + 0.03f * gust;
                low += (noise - low) * cutoff;
                lower += (low - lower) * 0.3f;
                samples[i] = lower * gust * 3.5f;
            }
            // Cruzamento curto nas pontas para o loop nao estalar.
            var fade = SampleRate / 10;
            for (var i = 0; i < fade; i++)
            {
                var w = (float)i / fade;
                var a = samples[i];
                var b = samples[samples.Length - fade + i];
                samples[samples.Length - fade + i] = b * (1f - w) + a * w;
            }
            return samples;
        }

        public static float Saw(double phase) => (float)(2.0 * (phase - System.Math.Floor(phase + 0.5)));
    }
}
