using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A tiny animal covered in scales and spines. It glides on two bands of hair under its belly and vacuums up bacteria. Its
    /// whole life fits in a few days, and most of the time it carries an egg that takes up half of its body.
    /// </summary>
    public sealed class Gastrotrich : Organism {
        public Gastrotrich(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _length = Rng.Range(150f, 200f);
            _width = _length * 0.092f;
            _body.Girth = _width;
            _seed = Rng.Next() * 20f;
            _timer = Rng.Range(1f, 5f);
            _egg = Rng.Next();
            Radius = _length * 0.8f;
            Shape();
        }
        public override string Name => "Gastrotrich";
        public override float GoodView => 230f;
        public override float Homing => 0.25f;
        public override float Weight => 3f;
        public override float Girth => _width;
        public override float Meat => 0.35f;
        public override float Bite => 9f;
        public override void Outline(Contacts c) => c.Add(_body);
        public override Vector2 Mouth => World.Home(_body.Spine[0]);
        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            if (t.Ahead > 0.3f && t.Depth > 1f) _turn = 1.5f * Away(t);
        }

        public override void Update(World w, float dt) {
            _time += dt;
            _timer -= dt;
            if (_timer < 0f) {
                // It stops for a moment, looks around with its head, and leaves again.
                bool stop = _go > 10f && Rng.Next() < 0.35f;
                _pace = stop ? 0f : Rng.Range(38f, 85f);
                _timer = stop ? Rng.Range(0.5f, 2f) : Rng.Range(1.5f, 6f);
                _turn = Rng.Bell() * 1.1f;
                // It's flat while it glides, and often leans over when it doesn't.
                _rollTo = Rng.Bell() * (stop ? 2f : 0.7f);
                _curlTo = stop ? Rng.Range(0f, 1.6f) : 0.15f;
            }
            Vector2 away = w.Avoid(Mouth, Z, 2f);
            float turn = away == Vector2.Zero || _timer % 5f > 2.5f ? _turn : Math.Clamp(Toward(away), -1f, 1f) * 1.5f;
            _roll = Microscope.Approach(_roll, _rollTo, 2.2f, dt);
            _back = Microscope.Approach(_back, _roll, 3f, dt);
            _curl = Microscope.Approach(_curl, _curlTo, 2.5f, dt);
            _go = Microscope.Approach(_go, _pace, 4f, dt);
            _spin = Microscope.Approach(_spin, turn, 3f, dt);
            Heading += _spin * (0.15f + _go / 70f) * dt;
            Vector2 v = Direction * _go;
            Position += (v + w.Flow(Position, Z) * 0.3f) * dt;
            Z = Microscope.Approach(Z, MathF.Sin(_time * 0.07f + _seed) * 20f, 0.2f, dt);
            w.Stir(Position, Z, -v * 0.25f, 22f);

            _hunger += dt;
            if (_hunger > 0.25f) {
                _hunger = 0f;
                Energy = MathF.Min(Energy + 0.03f * w.Plankton.Eat(Mouth, Z, 14f), 1.3f);
            }
            // The egg grows out of what it eats.
            if (Energy > 0.6f) _egg += dt / 110f;
            Live(w, dt, 300f);
            if (_egg > 1f && !w.InView(Position, 300f) && w.Room<Gastrotrich>(8)) {
                _egg = 0f;
                Energy *= 0.6f;
                w.Add(new Gastrotrich(World.Home(Position - Direction * _length), Z) { _egg = 0f });
            }
            _egg = MathF.Min(_egg, 1.01f);
            Shape();
        }
        public override void Carried() => Shape();
        protected override void Die(World w) => w.Add(new Remains(this, "Gastrotrich, dying", _body, _skin, 0.2f, 0.4f, 0f, Ink.Olive, Ink.Cytoplasm, 90));

        void Shape() {
            float look = 0.35f * MathF.Sin(_time * 1.1f + _seed) * MathF.Sin(_time * 0.37f);
            _body.Twist(Position, Z, Heading, _length, Math.Clamp(-_spin * 0.8f, -1.3f, 1.3f) - look, _curl, _roll, _back, 0.06f, 0.8f, _time * 2f, 1f);
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i], nose = MathF.Min(s / 0.07f, 1f), tail = Math.Clamp((s - 0.78f) / 0.22f, 0f, 1f);
                float wide = MathF.Sqrt(nose * (2f - nose)) * (0.72f + 0.1f * Bump(s, 0.09f, 0.06f) - 0.1f * Bump(s, 0.25f, 0.08f) + (0.24f + 0.2f * _egg) * Bump(s, 0.62f, 0.2f));
                _body.Width[i] = MathF.Max(_width * wide * (1f - 0.55f * tail * tail) * MathF.Sqrt(Math.Clamp((1f - s) / 0.03f, 0.01f, 1f)), 0.1f);
            }
        }

        public override void Draw(Canvas c) {
            // The hair on its belly that carries it.
            _body.Cilia(c, Ink.Cytoplasm, 5f, 1.7f, 20f, 26f, 2.4f, 0.7f, 0.1f, 0.03f, 0.88f, -6f);
            Toes(c);
            _body.Skin(c, Kind.Ciliate, _skin, 0.2f, 0.34f, 5f, _seed);

            // A straight throat, then the gut.
            Span<Vector3> tube = stackalloc Vector3[6];
            for (int i = 0; i < tube.Length; i++) tube[i] = _body.On(c, 0.02f + 0.27f * i / 5f, 0f, 0f);
            for (int i = 0; i < 12; i++) {
                float s = 0.03f + 0.024f * i, r = _width * (0.25f + 0.008f * i + 0.05f * (i == 11 ? 1f : 0f));
                c.Blob(_body.On(c, s, 0f, 0f), _length * 0.024f, r, _body.ForwardAt(s), Ink.Cytoplasm, 0.7f, 0.3f, 0f, 0.3f, i, 0.35f);
            }
            c.Thread(tube, 0.55f, 0.3f, Ink.Dark, -0.6f, 0.3f);
            for (int i = 0; i < 15; i++) {
                float s = 0.32f + i * 0.038f, r = _width * (0.36f + 0.05f * MathF.Sin(i * 2.3f + _time * 0.7f));
                c.Blob(_body.On(c, s, 0.1f * MathF.Sin(i * 1.7f + _seed), -0.2f), r * 1.3f, r, _body.ForwardAt(s), i % 5 == 3 ? Ink.Rust : i % 3 == 0 ? Ink.Golden : Ink.Olive, 1.1f, 0.65f, 0f, 0.9f, i, 0.4f);
            }
            if (_egg > 0.2f) {
                float grown = MathF.Min((_egg - 0.2f) / 0.6f, 1f), r = _width * 0.86f * grown;
                Vector3 at = _body.On(c, 0.62f, 0.06f, 0.3f);
                c.Blob(at, r * 2f, r, _body.ForwardAt(0.62f), Ink.Cytoplasm, 2.6f, 0.75f, 0f, 0.75f, 11, 0.95f);
                c.Blob(at, r * 2f, r, _body.ForwardAt(0.62f), Ink.Cytoplasm, 1.1f, 0.5f, 1f);
            }
            Scales(c);
            // The mouth is a ring.
            c.Blob(_body.On(c, 0.018f, 0f, 0.2f), 2.6f, 3.1f, _body.Forward[0], Ink.Cytoplasm, 1.6f, 1f, 1f);
            Whiskers(c);
        }

        const int Rows = 7, Tiers = 26;
        /// <summary>Every scale has a spine that points back, longer toward the tail.</summary>
        void Scales(Canvas c) {
            if (c.Detail < 1f) return;
            Span<Vector3> spine = stackalloc Vector3[4];
            for (int i = 0; i < Tiers; i++) {
                float s0 = 0.045f + 0.85f * i / Tiers;
                for (int k = 0; k < Rows; k++) {
                    float a = (k + 0.5f * (i & 1) - (Rows - 0.5f) * 0.5f) / Rows * 3.3f, s = s0;
                    float t = MathF.Sin(a), up = MathF.Cos(a);
                    if (up < -0.1f) continue;
                    Vector3 at = _body.On(c, s, t * 0.97f, up);
                    Vector2 f = _body.ForwardAt(s), n = new(-f.Y, f.X);
                    if (c.Detail > 2f && up > 0.25f) c.Blob(at, _length * 0.017f, _length * 0.0155f * up, f, Ink.Cytoplasm, 0.9f, 0.4f, 0.95f);
                    float length = 4f + 13f * s * s + 5f * MathF.Abs(t), lean = t * (0.75f - 0.25f * s);
                    if (up > 0.75f && s < 0.7f) length *= 0.6f;
                    var d = Vector2.Normalize(-f + n * lean);
                    for (int j = 0; j < spine.Length; j++) {
                        float q = j / 3f;
                        spine[j] = at + new Vector3((d * q + -f * (0.35f * q * q)) * length, up * 3f * q);
                    }
                    c.Thread(spine, 0.45f, 0.12f, Ink.Cytoplasm, 1.1f, 1.9f);
                }
            }
        }
        void Toes(Canvas c) {
            Span<Vector3> toe = stackalloc Vector3[8];
            Vector2 f = _body.ForwardAt(0.97f), n = new(-f.Y, f.X);
            for (int side = -1; side <= 1; side += 2) {
                Vector3 at = _body.On(c, 0.955f, 0.6f * side, 0f);
                Vector2 apart = _body.Roll(0.97f, side, 0f);
                for (int j = 0; j < toe.Length; j++) {
                    float q = j / 7f;
                    toe[j] = at + new Vector3(-f * (_length * 0.15f * q) + n * (apart.X * _length * (0.05f * q - 0.028f * q * q)), apart.Y * _length * 0.03f * q);
                }
                Color color = _skin.WithAlpha(0.3f);
                var p = new Vector4(0.2f, 0.5f * _skin.Strength, 1e6f, 0.25f);
                float step = _length * 0.024f;
                for (int j = 0; j < toe.Length - 1; j++) {
                    // They fade into the body, where the skin has no edge.
                    Vector2 a = Across(toe, j), b = Across(toe, j + 1);
                    c.Tube(Kind.Filament, toe[j], toe[j + 1], a, b, Wide(j), Wide(j + 1), step * j, step * (j + 1), 0f, 1f, color, p, MathF.Min(j * 0.5f, 1f), MathF.Min((j + 1) * 0.5f, 1f));
                }
            }
        }
        float Wide(int j) => MathHelper.Lerp(_width * 0.24f, 0.5f, MathF.Pow(j / 7f, 0.7f));
        static Vector2 Across(ReadOnlySpan<Vector3> p, int j) {
            Vector3 d = p[Math.Min(j + 1, p.Length - 1)] - p[Math.Max(j - 1, 0)];
            return Vector2.Normalize(new Vector2(-d.Y, d.X));
        }
        void Whiskers(Canvas c) {
            Span<Vector3> hair = stackalloc Vector3[5];
            for (int i = 0; i < 12; i++) {
                float side = i % 2 == 0 ? 1f : -1f, s = 0.03f + 0.017f * (i / 2), flick = MathF.Sin(_time * (7f + i % 5) + i * 2f);
                Vector3 at = _body.On(c, s, side * 0.9f, 0f);
                Vector2 f = _body.ForwardAt(s), n = new Vector2(-f.Y, f.X) * _body.Roll(s, side, 0f).X;
                float length = 9f + 5f * Rng.Hash(i + 3);
                for (int j = 0; j < hair.Length; j++) {
                    float q = j / 4f;
                    hair[j] = at + new Vector3((n * q + f * (q * (0.7f - i * 0.07f) + 0.35f * flick * q * q)) * length, 0f);
                }
                c.Thread(hair, 0.3f, 0.1f, Ink.Cytoplasm, 0.6f, 0.8f);
            }
        }

        readonly Body _body = new(44);
        readonly float _length, _width, _seed;
        float _time, _timer, _go, _pace = 50f, _turn, _spin, _hunger, _egg, _roll, _rollTo, _back, _curl, _curlTo;
        static readonly Ink _skin = new(0.76f, 0.75f, 0.68f);
    }
}
