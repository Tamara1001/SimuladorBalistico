using UnityEngine;

namespace BallisticSimulator.Effects
{
    /// <summary>
    /// Sintetizador procedural de efectos de sonido mono a 44100 Hz, seguro para WebGL.
    /// </summary>
    public static class ProceduralSounds
    {
        private const int SampleRate = 44100;
        private const float Peak = 0.9f;
        private const float FadeSeconds = 0.005f; // fundido final para evitar clicks

        /// <summary>Disparo de cañón: golpe grave con caída de frecuencia y ruido filtrado.</summary>
        public static AudioClip CannonFire()
        {
            const float duration = 1.4f;
            int n = (int)(duration * SampleRate);
            var data = new float[n];
            var rng = new System.Random(1337);

            // Fase acumulada para el seno con frecuencia variable.
            double phase = 0.0;
            float lp = 0f;
            const float lpCoeffStart = 0.35f;
            const float lpCoeffEnd = 0.01f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float tn = t / duration;

                // Barrido exponencial de 120 Hz a 35 Hz.
                float freq = 35f + (120f - 35f) * Mathf.Exp(-4f * t);
                phase += freq / SampleRate;

                // Envolvente del cuerpo grave.
                float env = Mathf.Exp(-5f * t);
                float body = Mathf.Sin((float)(phase * 2.0 * Mathf.PI)) * env;

                // Ruido filtrado pasabajos con corte decreciente.
                float cutoff = Mathf.Lerp(lpCoeffStart, lpCoeffEnd, tn);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += cutoff * (white - lp);
                float noiseEnv = Mathf.Exp(-3f * t);

                // Chasquido inicial corto (8 ms).
                float click = 0f;
                if (t < 0.008f)
                {
                    float cEnv = 1f - (t / 0.008f);
                    click = white * cEnv * 0.8f;
                }

                float sample = body + lp * noiseEnv * 0.7f + click;
                data[i] = (float)System.Math.Tanh(sample * 1.8); // saturación suave
            }

            Finalize(data);
            return Build("ProceduralCannonFire", data);
        }

        /// <summary>Golpe de madera: modos resonantes amortiguados con leve variación por variante.</summary>
        public static AudioClip WoodHit(int variant)
        {
            const float duration = 0.28f;
            int n = (int)(duration * SampleRate);
            var data = new float[n];
            var rng = new System.Random(4242 + variant * 101);

            // Variación leve y determinista según la variante.
            float detune = 1f + (variant % 3) * 0.04f;

            // Frecuencias de los modos resonantes y sus decaimientos.
            float[] freqs = { 220f * detune, 410f * detune, 760f * detune, 1250f * detune };
            float[] decays = { 18f, 26f, 38f, 55f };
            float[] gains = { 1.0f, 0.65f, 0.4f, 0.25f };
            int modes = (variant % 2 == 0) ? 4 : 3; // 3 o 4 modos según variante

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float s = 0f;
                for (int m = 0; m < modes; m++)
                {
                    s += Mathf.Sin(2f * Mathf.PI * freqs[m] * t) * gains[m] * Mathf.Exp(-decays[m] * t);
                }

                // Transitorio de ruido corto al inicio.
                if (t < 0.015f)
                {
                    float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                    s += w * (1f - t / 0.015f) * 0.6f;
                }

                data[i] = s;
            }

            Finalize(data);
            return Build("ProceduralWoodHit" + variant, data);
        }

        /// <summary>Impacto sordo en tierra: seno grave descendente con ruido muy filtrado.</summary>
        public static AudioClip GroundThud()
        {
            const float duration = 0.5f;
            int n = (int)(duration * SampleRate);
            var data = new float[n];
            var rng = new System.Random(9090);

            double phase = 0.0;
            float lp = 0f;
            const float lpCoeff = 0.03f; // corte bajo, sonido apagado

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;

                // Barrido de 70 Hz a 40 Hz.
                float freq = 40f + (70f - 40f) * Mathf.Exp(-6f * t);
                phase += freq / SampleRate;
                float body = Mathf.Sin((float)(phase * 2.0 * Mathf.PI)) * Mathf.Exp(-7f * t);

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += lpCoeff * (white - lp);
                float noise = lp * Mathf.Exp(-9f * t) * 1.2f;

                data[i] = body + noise;
            }

            Finalize(data);
            return Build("ProceduralGroundThud", data);
        }

        /// <summary>Click suave de interfaz: tic corto y limpio.</summary>
        public static AudioClip UiClick()
        {
            const float duration = 0.05f;
            int n = (int)(duration * SampleRate);
            var data = new float[n];

            // Tono agudo con decaimiento rápido más un pequeño componente de ruido.
            var rng = new System.Random(77);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-60f * t);
                float tone = Mathf.Sin(2f * Mathf.PI * 1800f * t) * env;
                float w = (float)(rng.NextDouble() * 2.0 - 1.0) * env * 0.15f;
                data[i] = tone * 0.8f + w;
            }

            Finalize(data);
            return Build("ProceduralUiClick", data);
        }

        /// <summary>Éxito: dos notas ascendentes tipo campana (sol5 y do6) con decaimiento.</summary>
        public static AudioClip Success()
        {
            const float duration = 0.7f;
            int n = (int)(duration * SampleRate);
            var data = new float[n];

            // Frecuencias de las notas: G5 (~783.99 Hz) y C6 (~1046.5 Hz).
            const float g5 = 783.99f;
            const float c6 = 1046.5f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float s = 0f;

                // Primera nota: empieza en t=0.
                if (t >= 0f)
                {
                    s += Mathf.Sin(2f * Mathf.PI * g5 * t) * Mathf.Exp(-6f * t);
                    s += Mathf.Sin(2f * Mathf.PI * g5 * 2f * t) * Mathf.Exp(-10f * t) * 0.25f; // armónico de campana
                }

                // Segunda nota: empieza a los 0.18 s.
                const float t2 = 0.18f;
                if (t >= t2)
                {
                    float tt = t - t2;
                    s += Mathf.Sin(2f * Mathf.PI * c6 * tt) * Mathf.Exp(-6f * tt);
                    s += Mathf.Sin(2f * Mathf.PI * c6 * 2f * tt) * Mathf.Exp(-10f * tt) * 0.25f;
                }

                data[i] = s * 0.5f;
            }

            Finalize(data);
            return Build("ProceduralSuccess", data);
        }

        // Normaliza a pico 0.9 y aplica fundido final de 5 ms.
        private static void Finalize(float[] data)
        {
            int n = data.Length;

            float peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float a = data[i] < 0f ? -data[i] : data[i];
                if (a > peak) peak = a;
            }
            if (peak > 0f)
            {
                float gain = Peak / peak;
                for (int i = 0; i < n; i++) data[i] *= gain;
            }

            int fade = (int)(FadeSeconds * SampleRate);
            if (fade > n) fade = n;
            for (int i = 0; i < fade; i++)
            {
                float w = (float)i / fade;
                data[n - 1 - i] *= w;
            }
        }

        // Crea el AudioClip y carga los datos.
        private static AudioClip Build(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
