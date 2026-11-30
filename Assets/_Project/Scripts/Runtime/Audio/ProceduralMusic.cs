using UnityEngine;

namespace DeadRoute.Audio
{
    /// <summary>
    /// Musica provisoria em camadas, gerada em codigo: 4 compassos a 96 BPM em La menor (Am, F, Dm, E), todas as
    /// camadas com o mesmo tamanho para tocarem juntas em loop e so trocarem de volume (musica adaptativa).
    /// </summary>
    public static class ProceduralMusic
    {
        public enum Layer { Calm, Tension, Action, Boss }
        public const int LayerCount = 4;

        private const int Rate = ProceduralSfx.SampleRate;
        private const float Bpm = 96f;
        private const float Beat = 60f / Bpm;
        private const float Bar = Beat * 4f;
        private const int Bars = 4;

        // Fundamentais dos acordes (Hz) e terça/quinta.
        private static readonly float[] Root = { 110f, 87.31f, 73.42f, 82.41f };
        private static readonly float[] Third = { 130.81f, 110f, 87.31f, 103.83f };
        private static readonly float[] Fifth = { 164.81f, 130.81f, 110f, 123.47f };

        public static AudioClip Build(Layer layer)
        {
            var length = (int)(Rate * Bar * Bars);
            var samples = new float[length];
            switch (layer)
            {
                case Layer.Calm: Pad(samples); break;
                case Layer.Tension: Pulse(samples); break;
                case Layer.Action: Drums(samples); break;
                default: Strings(samples); break;
            }
            var clip = AudioClip.Create("Music_" + layer, length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static int ChordAt(float t) => Mathf.Min(Bars - 1, (int)(t / Bar));

        /// <summary>Acorde sustentado e escuro, com tremulo lento.</summary>
        private static void Pad(float[] s)
        {
            for (var i = 0; i < s.Length; i++)
            {
                var t = (float)i / Rate;
                var c = ChordAt(t);
                var inBar = t - c * Bar;
                var env = Mathf.Clamp01(inBar * 4f) * Mathf.Clamp01((Bar - inBar) * 6f);
                var trem = 0.8f + 0.2f * Mathf.Sin(t * Mathf.PI * 2 * 0.4f);
                var v = Mathf.Sin(t * Root[c] * Mathf.PI * 2) * 0.5f
                        + Mathf.Sin(t * Third[c] * Mathf.PI * 2) * 0.3f
                        + Mathf.Sin(t * Fifth[c] * Mathf.PI * 2) * 0.3f
                        + Mathf.Sin(t * Root[c] * 0.5f * Mathf.PI * 2) * 0.4f;
                s[i] = v * env * trem * 0.35f;
            }
        }

        /// <summary>Baixo pulsando em colcheias na fundamental (tensao).</summary>
        private static void Pulse(float[] s)
        {
            var eighth = Beat / 2f;
            float low = 0f;
            for (var i = 0; i < s.Length; i++)
            {
                var t = (float)i / Rate;
                var c = ChordAt(t);
                var dt = t % eighth;
                var accent = ((int)(t / eighth) % 2 == 0) ? 1f : 0.6f;
                var env = Mathf.Clamp01(dt * 400f) * Mathf.Exp(-dt * 9f) * accent;
                var freq = Root[c] * 0.5f;
                var raw = ProceduralSfx.Saw(t * freq) * 0.7f + Mathf.Sin(t * freq * Mathf.PI * 2) * 0.5f;
                low += (raw - low) * 0.08f;
                s[i] = low * env * 0.9f;
            }
        }

        /// <summary>Bumbo nos tempos 1 e 3, caixa no 2 e 4, chimbal em colcheias (acao).</summary>
        private static void Drums(float[] s)
        {
            var rng = new System.Random(71);
            var eighth = Beat / 2f;
            float hatHigh = 0f, snareLow = 0f;
            for (var i = 0; i < s.Length; i++)
            {
                var t = (float)i / Rate;
                var beatIndex = (int)(t / Beat);
                var dtBeat = t - beatIndex * Beat;
                var noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                var v = 0f;

                if (beatIndex % 2 == 0)
                {
                    var f = 45f + 90f * Mathf.Exp(-dtBeat * 30f);
                    v += Mathf.Sin(dtBeat * f * Mathf.PI * 2) * Mathf.Exp(-dtBeat * 10f) * 0.9f;
                }
                else
                {
                    snareLow += (noise - snareLow) * 0.4f;
                    v += snareLow * Mathf.Exp(-dtBeat * 18f) * 0.6f
                         + Mathf.Sin(dtBeat * 190f * Mathf.PI * 2) * Mathf.Exp(-dtBeat * 25f) * 0.3f;
                }

                var dtEighth = t % eighth;
                hatHigh = noise - hatHigh * 0.2f;
                v += hatHigh * Mathf.Exp(-dtEighth * 60f) * 0.12f;

                // Baixo em semínimas para dar corpo.
                var c = ChordAt(t);
                v += ProceduralSfx.Saw(t * Root[c] * 0.5f) * Mathf.Exp(-dtBeat * 5f) * 0.25f;
                s[i] = Mathf.Clamp(v * 0.8f, -1f, 1f);
            }
        }

        /// <summary>Cordas agudas em tremulo de semicolcheias com dissonancia (chefe e evento crescendo).</summary>
        private static void Strings(float[] s)
        {
            var sixteenth = Beat / 4f;
            float low = 0f;
            for (var i = 0; i < s.Length; i++)
            {
                var t = (float)i / Rate;
                var c = ChordAt(t);
                var dt = t % sixteenth;
                var env = 0.55f + 0.45f * Mathf.Exp(-dt * 25f);
                var a = Root[c] * 4f;
                var raw = ProceduralSfx.Saw(t * a) * 0.5f + ProceduralSfx.Saw(t * a * 1.06f) * 0.3f
                          + ProceduralSfx.Saw(t * Fifth[c] * 2f) * 0.3f;
                low += (raw - low) * 0.15f;
                s[i] = low * env * 0.45f;
            }
        }
    }
}
