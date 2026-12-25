using System;

namespace GameProject.Audio {
    // The parts that everything is made of. They come from Bionopos, a soundscape generator by the same author.

    /// <summary>Direct Form I biquad, with coefficients from the RBJ Audio EQ Cookbook.</summary>
    public sealed class Biquad {
        public void LowPass(float hz, float q) {
            (float cos, float alpha) = Prepare(hz, q);
            Set((1f - cos) * 0.5f, 1f - cos, (1f - cos) * 0.5f, 1f + alpha, -2f * cos, 1f - alpha);
        }
        public void HighPass(float hz, float q) {
            (float cos, float alpha) = Prepare(hz, q);
            Set((1f + cos) * 0.5f, -1f - cos, (1f + cos) * 0.5f, 1f + alpha, -2f * cos, 1f - alpha);
        }
        public void BandPass(float hz, float q) {
            (float cos, float alpha) = Prepare(hz, q);
            Set(alpha, 0f, -alpha, 1f + alpha, -2f * cos, 1f - alpha);
        }
        public float Process(float x) {
            float y = _b0 * x + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
            y = Flush(y);
            _x2 = _x1;
            _x1 = x;
            _y2 = _y1;
            _y1 = y;
            return y;
        }
        public void Reset() => _x1 = _x2 = _y1 = _y2 = 0f;

        /// <summary>Numbers this close to zero make the math many times slower, and nobody can hear them.</summary>
        public static float Flush(float v) => v is < 1e-25f and > -1e-25f ? 0f : v;

        static (float Cos, float Alpha) Prepare(float hz, float q) {
            float w = MathF.Tau * Math.Clamp(hz, 10f, Soundscape.Rate * 0.49f) / Soundscape.Rate;
            return (MathF.Cos(w), MathF.Sin(w) / (2f * q));
        }
        void Set(float b0, float b1, float b2, float a0, float a1, float a2) {
            (_b0, _b1, _b2, _a1, _a2) = (b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0);
        }

        float _b0, _b1, _b2, _a1, _a2, _x1, _x2, _y1, _y2;
    }

    /// <summary>White noise. It has its own numbers, since the ones of the simulation belong to another thread.</summary>
    public struct Hiss(uint seed) {
        public float Next() {
            _s ^= _s << 13;
            _s ^= _s >> 17;
            _s ^= _s << 5;
            return (int)_s * (1f / 2147483648f);
        }
        /// <summary>A number from a to b.</summary>
        public float Range(float a, float b) => a + (b - a) * (Next() * 0.5f + 0.5f);
        uint _s = seed * 2654435761u | 1u;
    }

    /// <summary>Wanders between -1 and 1. Nothing alive holds still.</summary>
    public struct Drift(uint seed, float rate) {
        public float Next(float seconds) {
            _at += seconds * rate;
            if (_at >= 1f) {
                _at -= MathF.Floor(_at);
                _from = _to;
                _to = _hiss.Next();
            }
            return _from + (_to - _from) * _at * _at * (3f - 2f * _at);
        }
        Hiss _hiss = new(seed);
        float _at, _from, _to;
    }

    /// <summary>Schroeder reverb: combs side by side, then allpasses that smear what's left of the echoes.</summary>
    public sealed class Reverb {
        public Reverb(int spread) {
            int[] combs = [779, 809, 746, 711, 639, 678];
            int[] passes = [113, 278];
            _combs = Array.ConvertAll(combs, n => new float[n * 2 + spread]);
            _passes = Array.ConvertAll(passes, n => new float[n + spread]);
            _damped = new float[combs.Length];
            _at = new int[combs.Length + passes.Length];
        }
        public float Process(float x) {
            float sum = 0f;
            for (int i = 0; i < _combs.Length; i++) {
                float[] line = _combs[i];
                ref int at = ref _at[i];
                float old = line[at];
                _damped[i] = Biquad.Flush(old * 0.45f + _damped[i] * 0.55f);
                line[at] = x + _damped[i] * 0.86f;
                if (++at == line.Length) at = 0;
                sum += old;
            }
            sum /= _combs.Length;
            for (int i = 0; i < _passes.Length; i++) {
                float[] line = _passes[i];
                ref int at = ref _at[_combs.Length + i];
                float old = line[at];
                line[at] = Biquad.Flush(sum + old * 0.5f);
                if (++at == line.Length) at = 0;
                sum = old - sum;
            }
            return sum;
        }
        readonly float[][] _combs, _passes;
        readonly float[] _damped;
        readonly int[] _at;
    }
}
