using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>The skin that a tardigrade walked out of. Its eggs are safe in there until they hatch.</summary>
    public sealed class Exuvia : Organism {
        /// <param name="fertile">Whether the eggs hatch into something that stays. The others hatch when nobody looks.</param>
        internal Exuvia(Organism from, Body body, Tardigrade.Limb[] limbs, float width, in Ink ink, float seed, bool moss, bool fertile) {
            Position = from.Position;
            Z = from.Z;
            Heading = from.Heading;
            Radius = from.Radius + width;
            _body = new Body(body) { Left = (float[])body.Left.Clone(), Right = (float[])body.Right.Clone() };
            _wide = (float[])body.Width.Clone();
            _limbs = (Tardigrade.Limb[])limbs.Clone();
            _width = width;
            _ink = ink;
            _seed = seed;
            _moss = moss;
            _fertile = fertile;
            // They're packed in rows of two, with one in each gap.
            _eggs = new Egg[11];
            for (int i = 0; i < _eggs.Length; i++) {
                int row = i / 3 * 2 + (i % 3 == 2 ? 1 : 0);
                float side = i % 3 == 2 ? 0f : i % 3 == 0 ? -0.44f : 0.44f;
                _eggs[i] = new Egg {
                    S = 0.9f - 0.068f * row + Rng.Bell() * 0.008f,
                    T = side + Rng.Bell() * 0.05f,
                    Up = i % 3 == 2 ? 0.06f : -0.03f,
                    R = width * Rng.Range(0.31f, 0.35f),
                    Turn = Rng.Angle(),
                    Hatch = 100f + 90f * Rng.Next(),
                };
            }
        }

        struct Egg {
            public float S, T, Up, R, Turn, Hatch;
            /// <summary>Seconds since it was laid.</summary>
            public float Age;
            public bool Laid, Open;
        }

        public override string Name => Eggs > 0 ? "Eggs of a tardigrade" : null;
        public override string Label => Name ?? "Shed skin of a tardigrade";
        public override float GoodView => _width * 4.4f;
        public override Vector2 Center => World.Home(_body.Spine[_body.N * 7 / 10]);
        public override Moment Moment(World w) => _hatching > 0f ? new Moment(0.9f, "hatching") : default;
        /// <summary>How many are in there and didn't hatch yet.</summary>
        internal int Eggs { get; private set; }

        /// <summary>Lays the eggs that belong behind the point at `s`. Returns how many of them are laid, from 0 to 1.</summary>
        internal float Lay(float s) {
            _left = s;
            int laid = 0;
            for (int i = 0; i < _eggs.Length; i++) {
                ref Egg e = ref _eggs[i];
                if (!e.Laid && e.S > s + 0.09f) {
                    e.Laid = true;
                    Eggs++;
                }
                if (e.Laid) laid++;
            }
            return laid / (float)_eggs.Length;
        }

        /// <summary>Lays all of them at once, a while ago.</summary>
        internal Exuvia Aged(float seconds) {
            Lay(-1f);
            for (int i = 0; i < _eggs.Length; i++) _eggs[i].Age = seconds;
            return this;
        }

        public override void Update(World w, float dt) {
            _time += dt;
            _hatching -= dt;
            // The part that it already left sinks in a little.
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i], empty = Math.Clamp((s - _left) / 0.15f, 0f, 1f), front = Math.Clamp((0.34f - s) / 0.2f, 0f, 1f);
                float want = _wide[i] * (1f - empty * (0.06f + 0.24f * front));
                _body.Width[i] = Microscope.Approach(_body.Width[i], want, 0.4f, dt);
            }
            for (int i = 0; i < _eggs.Length; i++) {
                ref Egg e = ref _eggs[i];
                if (!e.Laid || e.Open) continue;
                e.Age += dt;
                if (e.Age < e.Hatch) continue;
                e.Open = true;
                Eggs--;
                if (!_fertile) continue;
                _hatching = 9f;
                Vector3 p = _body.Map(e.S, e.T, e.Up);
                Vector2 f = _body.ForwardAt(e.S);
                w.Say(Audio.Cue.Twitch, World.Home(new Vector2(p.X, p.Y)), Z, 0.6f);
                w.Add(new Tardigrade(World.Home(new Vector2(p.X, p.Y)), p.Z, _moss, 0.3f) { Heading = MathF.Atan2(f.Y, f.X) + Rng.Bell() * 1.2f, Energy = 0.8f });
            }
            if (_left > 0f || Eggs > 0) return;
            _old += dt;
            Melted = Math.Clamp((_old - 30f) / 50f, 0f, 1f);
            Gone = Melted >= 1f;
        }

        public override void Draw(Canvas c) {
            for (int k = 0; k < _limbs.Length; k++) Tardigrade.Leg(c, _body, _limbs[k], k, _width, _ink, 0.32f, _seed, 0.3f);
            _body.Skin(c, Kind.Bare, _ink, 0.075f, 0.32f, 5f, _seed);
            // Creases, where the segments were.
            Span<Vector3> p = stackalloc Vector3[7];
            for (int k = 0; k < 9; k++) {
                float s = 0.13f + 0.09f * k, h = Rng.Hash(k + (int)(_seed * 30f));
                for (int i = 0; i < p.Length; i++) {
                    float t = (i / 6f * 2f - 1f) * (0.45f + 0.4f * h) + 0.25f * (h - 0.5f);
                    p[i] = _body.On(c, s + 0.016f * MathF.Cos(t * 1.6f) + 0.006f * MathF.Sin(t * 5f + h * 9f), t, 0.5f);
                }
                c.Thread(p, 0.7f, 0.3f, Ink.Cytoplasm, 0.65f, 0.45f);
            }
            for (int i = 0; i < _eggs.Length; i++) if (_eggs[i].Laid) Draw(c, _eggs[i], i);
        }

        void Draw(Canvas c, in Egg e, int n) {
            float lay = MathF.Min(e.Age / 2.5f, 1f);
            lay *= 2f - lay;
            float r = e.R * (0.55f + 0.45f * lay);
            Vector3 at = _body.Within(c, e.S - 0.05f * (1f - lay), e.T * lay, e.Up, ref r);
            Vector2 axis = _body.ForwardAt(e.S);
            if (e.Open) {
                c.Blob(at, r * 0.98f, r * 0.8f, axis, Ink.Cytoplasm, 0.9f, 0.1f, 1f);
                return;
            }
            float young = e.Age / e.Hatch, embryo = Ease((young - 0.35f) / 0.3f), yolk = 1f - 0.75f * embryo;
            c.Blob(at, r * 1.05f, r, axis, Ink.Cytoplasm, 1.6f, 0.22f, 1f);
            c.Blob(at, r * 0.97f, r * 0.92f, axis, _yolk, 2.2f * yolk, 0.34f * yolk + 0.06f, 0f, 0.85f, n * 3 + 1);
            for (int i = 0; i < 16; i++) {
                float a = i * 2.4f + e.Turn, d = 0.78f * MathF.Sqrt((i + 0.5f) / 16f), size = r * (0.08f + 0.09f * Rng.Hash(i * 7 + n));
                if (size * c.Detail < 0.9f) continue;
                c.Bead(at + new Vector3(MathF.Cos(a) * d * r, MathF.Sin(a) * d * r, 0f), size, i % 4 == 0 ? Ink.Golden : _yolk, 1.3f * yolk, 0.4f * yolk, 0.2f);
            }
            if (embryo <= 0f) return;

            // It's rolled up in there, and it moves more and more.
            float move = young > 0.75f ? (young - 0.75f) * 4f : 0f, turn = e.Turn + 0.25f * MathF.Sin(_time * 0.4f + n) + move * 0.5f * MathF.Sin(_time * 1.7f + n * 2f);
            float curl = 4.3f + move * 0.35f * MathF.Sin(_time * 2.6f + n), far = r * 0.5f;
            Span<Vector3> body = stackalloc Vector3[12];
            for (int i = 0; i < body.Length; i++) {
                float a = turn + curl * (i / 11f);
                body[i] = at + new Vector3(MathF.Cos(a) * far, MathF.Sin(a) * far, 0f);
            }
            c.Thread(body, r * 0.4f, r * 0.34f, _ink, 1.5f * embryo, 0.4f * embryo, 0.6f, 1e6f, true);
            c.Blob(body[6], r * 0.3f, r * 0.24f, axis, Ink.Golden, 0.8f * embryo, 0.6f * embryo, 0f, 0.6f, n);
            for (int i = 0; i < 4; i++) {
                float a = turn + curl * (0.28f + 0.2f * i), k = 0.17f * MathF.Sin(_time * (1f + 2f * move) + i * 1.8f + n);
                c.Bead(at + new Vector3(MathF.Cos(a + k) * r * 0.16f, MathF.Sin(a + k) * r * 0.16f, 0f), r * 0.13f, _ink, 0.9f * embryo, 0.3f * embryo);
            }
            // The needles of the mouth and the eyes show first.
            Vector2 ahead = new(MathF.Sin(turn), -MathF.Cos(turn)), across = new(-ahead.Y, ahead.X);
            Span<Vector3> needle = stackalloc Vector3[2];
            for (int side = -1; side <= 1; side += 2) {
                needle[0] = body[0] + new Vector3(ahead * (r * 0.24f) + across * (side * r * 0.03f), 0f);
                needle[1] = body[0] + new Vector3(ahead * (r * -0.2f) + across * (side * r * 0.16f), 0f);
                c.Thread(needle, r * 0.018f, r * 0.035f, Ink.Cytoplasm, 1.6f * embryo, embryo);
                c.Bead(body[0] + new Vector3(across * (side * r * 0.24f), 0f), r * 0.055f, Ink.Dark, 0.8f, 1.5f * embryo);
            }
        }
        static float Ease(float x) {
            x = Math.Clamp(x, 0f, 1f);
            return x * x * (3f - 2f * x);
        }

        readonly Body _body;
        readonly float[] _wide;
        readonly Tardigrade.Limb[] _limbs;
        readonly Egg[] _eggs;
        readonly float _width, _seed;
        readonly bool _moss, _fertile;
        readonly Ink _ink;
        /// <summary>How far along the skin the back of the tardigrade still is.</summary>
        float _left = 1f;
        float _time, _hatching, _old;
        static readonly Ink _yolk = new(0.76f, 0.67f, 0.4f);
    }
}
