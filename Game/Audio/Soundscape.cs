using System;
using System.Collections.Concurrent;
using Microsoft.Xna.Framework;

namespace GameProject.Audio {
    /// <summary>Something that makes a sound of its own.</summary>
    public enum Cue { Snap, Twitch, Jump, Gulp, Burst, Divide, Light, Glow }

    /// <summary>
    /// What the drop would sound like from the inside. There's a low rumble that drifts, a faint chord that depends on the light,
    /// the water that the creatures push around, and bubbles.
    /// `Hear` belongs to the game and `Fill` to whoever plays the sound, which can be another thread. They only share single floats
    /// and a queue.
    /// </summary>
    public sealed class Soundscape {
        public const int Rate = 22050;

        /// <summary>From 0 to 1.</summary>
        public float Volume;
        /// <summary>Whether nothing moves, so the water goes quiet.</summary>
        public bool Still;

        struct Event {
            public Cue Cue;
            public float Pan, Loud;
        }

        public void Hear(World w, Microscope scope, Vector2 halfView) {
            Span<float> heard = stackalloc float[Streams];
            heard.Clear();
            // Closer up, everything is louder.
            float near = MathF.Pow(300f / scope.View, 0.4f);
            foreach (World.Jet j in w.Currents) {
                float loud = Reach(World.Delta(scope.Position, j.Position), j.Z, scope, halfView, out float pan);
                if (loud <= 0f) continue;
                int size = j.Reach > 45f ? 0 : j.Reach > 22f ? 1 : 2;
                loud *= MathF.Min(j.Push.Length() * MathF.Sqrt(j.Reach) / 400f, 1.4f);
                for (int side = 0; side < 3; side++) heard[size * 3 + side] += loud * MathF.Max(1f - MathF.Abs(pan - (side - 1) * 0.75f) * 1.3f, 0f);
            }
            for (int i = 0; i < Streams; i++) _heard[i] = Still ? 0f : near * heard[i] / (1f + heard[i]);

            foreach (World.Noise n in w.Noises) {
                float loud = Reach(World.Delta(scope.Position, n.Position), n.Z, scope, halfView, out float pan);
                if (loud > 0.05f && _events.Count < 64) _events.Enqueue(new Event { Cue = n.Cue, Pan = pan, Loud = MathF.Min(loud * near * n.Size, 1.3f) });
            }
            if (scope.NextOptics != _light) {
                _light = scope.NextOptics;
                _events.Enqueue(new Event { Cue = Cue.Light, Loud = 1f });
            }
        }
        /// <summary>How well something can be heard. It fades past the edges of the view, and away from the focal plane.</summary>
        static float Reach(Vector2 d, float z, Microscope scope, Vector2 halfView, out float pan) {
            pan = Math.Clamp(d.X / halfView.X, -1f, 1f) * 0.8f;
            float past = MathF.Max(MathF.Abs(d.X) / halfView.X, MathF.Abs(d.Y) / halfView.Y);
            return Math.Clamp(2.4f - past * 1.6f, 0f, 1f) / (1f + MathF.Abs(z - scope.Focus) * 0.03f);
        }

        /// <summary>Makes the next piece of stereo sound, left and right one after the other.</summary>
        public void Fill(Span<float> to) {
            if (Volume <= 0f && _volume < 1e-4f) {
                _events.Clear();
                to.Clear();
                return;
            }
            for (int at = 0; at < to.Length; at += Chunk * 2) Piece(to[at..Math.Min(at + Chunk * 2, to.Length)]);
        }

        // The filters only move this often. Nobody hears the difference, and it's most of the work.
        const int Chunk = 64;
        const int Streams = 9, Notes = 5;

        void Piece(Span<float> to) {
            const float dt = Chunk / (float)Rate;
            while (_events.TryDequeue(out Event e)) Start(e);

            float swell = _swell.Next(dt), wander = _wander.Next(dt);
            _rumbleL.LowPass(120f + 40f * swell, 0.8f);
            _rumbleR.LowPass(120f - 40f * wander, 0.8f);
            _air.BandPass(520f + 240f * wander, 0.7f);
            for (int i = 0; i < Streams; i++) {
                int size = i / 3;
                float flutter = 1f + 0.35f * MathF.Sin(_flutter[i] += dt * MathF.Tau * (size == 0 ? 5.3f : size == 1 ? 11f : 17f) * (0.9f + 0.07f * i));
                _gain[i] += (_heard[i] * _heard[i] * flutter - _gain[i]) * 0.025f;
                float hz = (size == 0 ? 170f : size == 1 ? 360f : 820f) * (1f + 0.35f * _bend[i].Next(dt) + 0.5f * _gain[i]);
                _stream[i].BandPass(hz, 2.2f);
            }
            float[] chord = _chords[(int)_light];
            for (int i = 0; i < Notes; i++) {
                _pitch[i] += (chord[i] - _pitch[i]) * 0.004f;
                _note[i].BandPass(_pitch[i], 55f);
                float ring = MathF.Max(0.45f + 0.55f * _breath[i].Next(dt), 0f);
                _ring[i] += (ring - _ring[i]) * 0.02f;
            }
            _nextBubble -= dt;
            if (_nextBubble < 0f) {
                _nextBubble = _dice.Range(0.6f, 5f);
                if (!Still) Bubble(_dice.Range(-0.9f, 0.9f), _dice.Range(0.06f, 0.24f), _dice.Range(260f, 900f), _dice.Range(0.06f, 0.16f));
            }

            float volume = Volume * Volume;
            for (int s = 0; s < to.Length; s += 2) {
                float left = _rumbleL.Process(_hissL.Next()) * 0.42f, right = _rumbleR.Process(_hissR.Next()) * 0.42f;
                float air = _air.Process(_hissL.Next()) * 0.012f;
                left += air;
                right += air;
                float wet = 0f;
                for (int i = 0; i < Streams; i++) {
                    if (_gain[i] < 0.002f) continue;
                    float v = _stream[i].Process(_hissR.Next()) * _gain[i] * _level[i / 3];
                    int side = i % 3;
                    left += v * _panL[side];
                    right += v * _panR[side];
                    wet += v * 0.25f;
                }
                float breath = _hissL.Next();
                for (int i = 0; i < Notes; i++) {
                    float v = _note[i].Process(breath) * _ring[i] * 2.4f;
                    left += v * (0.75f - 0.12f * i);
                    right += v * (0.27f + 0.12f * i);
                    wet += v * 0.6f;
                }
                for (int i = 0; i < _voices.Length; i++) {
                    if (!_voices[i].On) continue;
                    float v = _voices[i].Next(ref _hissR);
                    left += v * _voices[i].Left;
                    right += v * _voices[i].Right;
                    wet += v * _voices[i].Wet;
                }
                left += _roomL.Process(wet);
                right += _roomR.Process(wet);
                _volume += (volume - _volume) * 0.0006f;
                // The water takes the top off everything.
                to[s] = MathF.Tanh(_topL.Process(left) * _volume * 1.6f);
                to[s + 1] = MathF.Tanh(_topR.Process(right) * _volume * 1.6f);
            }
        }

        public Soundscape() {
            _topL.LowPass(2600f, 0.6f);
            _topR.LowPass(2600f, 0.6f);
            for (int i = 0; i < Streams; i++) {
                _stream[i] = new Biquad();
                _bend[i] = new Drift((uint)i + 40, 0.7f);
            }
            for (int i = 0; i < Notes; i++) {
                _note[i] = new Biquad();
                _pitch[i] = _chords[(int)_light][i];
                _breath[i] = new Drift((uint)i + 70, 0.07f + 0.013f * i);
            }
            for (int i = 0; i < _voices.Length; i++) _voices[i].Filter = new Biquad();
        }

        void Start(Event e) {
            switch (e.Cue) {
                case Cue.Snap:
                    Play(e.Pan, e.Loud * 0.75f, 190f, 58f, 0.3f, 0.3f, 240f, 0.5f);
                    break;
                case Cue.Twitch:
                    Play(e.Pan, e.Loud * 0.3f, 430f, 170f, 0.1f, 0.25f, 600f, 0.4f);
                    break;
                case Cue.Jump:
                    Play(e.Pan, e.Loud * 0.2f, 620f, 260f, 0.13f, 0.6f, 900f, 0.4f);
                    break;
                case Cue.Gulp:
                    Play(e.Pan, e.Loud * 0.5f, 130f, 330f, 0.17f, 0.2f, 300f, 0.5f);
                    Bubble(e.Pan, e.Loud * 0.22f, 520f, 0.09f);
                    break;
                case Cue.Burst:
                    Bubble(e.Pan + _dice.Range(-0.15f, 0.15f), e.Loud * _dice.Range(0.06f, 0.2f), 500f * MathF.Pow(5f, _dice.Range(0f, 1f)), _dice.Range(0.02f, 0.05f));
                    break;
                case Cue.Divide:
                    Play(e.Pan - 0.2f, e.Loud * 0.34f, 250f, 330f, 0.35f, 0.08f, 500f, 0.8f);
                    Play(e.Pan + 0.2f, e.Loud * 0.3f, 330f, 440f, 0.45f, 0.08f, 600f, 0.8f);
                    break;
                case Cue.Glow: {
                    float hz = 880f * MathF.Pow(2f, (int)_dice.Range(0f, 5f) * 0.2f);
                    Play(e.Pan, e.Loud * 0.07f, hz, hz * 1.003f, 0.7f, 0.02f, hz, 0.9f);
                    break;
                }
                case Cue.Light:
                    // A filter wheel that falls into place.
                    Play(0f, 0.3f, 150f, 110f, 0.06f, 0.6f, 900f, 0.15f);
                    Play(0f, 0.16f, 1400f, 1100f, 0.018f, 0.9f, 2600f, 0.15f);
                    break;
            }
        }
        /// <summary>A bubble rings higher as it closes, like a drop falling in water.</summary>
        void Bubble(float pan, float loud, float hz, float seconds) => Play(pan, loud, hz, hz * _dice.Range(1.15f, 1.5f), seconds, 0.12f, hz, 0.7f);

        void Play(float pan, float loud, float from, float to, float seconds, float noise, float color, float wet) {
            // The one that's the closest to its end makes room for the new one.
            int best = 0;
            for (int i = 0; i < _voices.Length; i++) {
                if (!_voices[i].On) {
                    best = i;
                    break;
                }
                if (_voices[i].Left0 < _voices[best].Left0) best = i;
            }
            _voices[best].Begin(pan, loud, from, to, seconds, noise, color, wet);
        }

        /// <summary>A short tone that slides from one pitch to another, with some noise in it.</summary>
        struct Voice {
            public Biquad Filter;
            public bool On;
            public float Left, Right, Wet;
            /// <summary>What's left of it, from 1 to 0.</summary>
            public readonly float Left0 => 1f - _t;

            public void Begin(float pan, float loud, float from, float to, float seconds, float noise, float color, float wet) {
                float a = (Math.Clamp(pan, -1f, 1f) * 0.5f + 0.5f) * MathF.PI * 0.5f;
                (Left, Right, Wet, On) = (MathF.Cos(a), MathF.Sin(a), wet, true);
                (_t, _phase, _loud, _noise) = (0f, 0f, loud, noise);
                _step = 1f / (seconds * Rate);
                (_from, _to) = (from / Rate, to / Rate);
                Filter.BandPass(color, 1.2f);
                Filter.Reset();
            }
            public float Next(ref Hiss hiss) {
                // The slide is over early, and the tone holds while it fades.
                float slide = MathF.Min(_t * 2.5f, 1f), decay = 1f - _t;
                float shape = MathF.Min(_t * 14f, 1f) * decay * decay * decay;
                _phase += _from + (_to - _from) * slide;
                if (_phase >= 1f) _phase -= 1f;
                float v = (MathF.Sin(_phase * MathF.Tau) * (1f - _noise) + Filter.Process(hiss.Next()) * _noise * 2f) * shape * _loud;
                _t += _step;
                if (_t >= 1f) On = false;
                return v;
            }
            float _t, _step, _phase, _from, _to, _loud, _noise;
        }

        static readonly float[] _level = [0.42f, 0.17f, 0.07f];
        static readonly float[] _panL = [0.95f, 0.7f, 0.25f], _panR = [0.25f, 0.7f, 0.95f];
        /// <summary>One for each kind of light, brighter lights being higher and more open.</summary>
        static readonly float[][] _chords = [
            [110f, 164.8f, 220f, 277.2f, 329.6f],
            [98f, 146.8f, 220f, 293.7f, 370f],
            [55f, 82.4f, 110f, 130.8f, 196f],
            [82.4f, 123.5f, 185f, 246.9f, 311.1f],
            [87.3f, 130.8f, 174.6f, 220f, 261.6f],
        ];

        readonly ConcurrentQueue<Event> _events = new();
        readonly float[] _heard = new float[Streams], _gain = new float[Streams], _flutter = new float[Streams];
        readonly float[] _pitch = new float[Notes], _ring = new float[Notes];
        readonly Biquad[] _stream = new Biquad[Streams], _note = new Biquad[Notes];
        readonly Drift[] _bend = new Drift[Streams], _breath = new Drift[Notes];
        readonly Voice[] _voices = new Voice[24];
        readonly Biquad _rumbleL = new(), _rumbleR = new(), _air = new(), _topL = new(), _topR = new();
        readonly Reverb _roomL = new(0), _roomR = new(23);
        Hiss _hissL = new(1), _hissR = new(2), _dice = new(3);
        Drift _swell = new(4, 0.11f), _wander = new(5, 0.17f);
        Optics _light = Optics.Dic;
        float _volume, _nextBubble = 1f;
    }
}
