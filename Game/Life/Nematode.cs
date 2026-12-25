using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A roundworm. Its muscles only bend it, so it slides along the curve of its own body between the debris, and thrashes without
    /// getting anywhere in open water.
    /// </summary>
    public sealed class Nematode : Organism {
        public Nematode(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _length = Rng.Range(300f, 430f);
            _width = _length * 0.0205f;
            Radius = _length * 0.6f;
            _seed = Rng.Next() * 20f;
            _timer = Rng.Range(3f, 9f);
            _phase = Rng.Angle();
            _body.Flatness = 1f;
            _grains = new Vector4[230];
            for (int i = 0; i < _grains.Length; i++) {
                Vector2 d = Rng.Disc();
                _grains[i] = new Vector4(Rng.Range(0.21f, 0.93f), d.X * 0.62f, d.Y * 0.62f, 0.5f + 1.1f * Rng.Next() * Rng.Next());
            }
            Shape();
        }

        public override string Name => "Nematode";
        public override float GoodView => 380f;
        public override float Weight => 5f;
        public override float Girth => _width;
        public override float Meat => 0.4f;
        public override float Bite => 9f;
        public override void Outline(Contacts c) => c.Add(_body);
        public override Vector2 Mouth => World.Home(_body.Spine[0]);
        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            if (_mode == Mode.Back || t.Depth < 1.5f || t.At > 0.3f || t.Ahead < 0.2f) return;
            // A touch on the nose sends it backward, and it leaves in another direction.
            _mode = Mode.Back;
            _timer = Rng.Range(0.8f, 2f);
            _turn = Rng.Range(0.7f, 1.4f) * Away(t);
        }

        enum Mode { Crawl, Swim, Rest, Back }

        public override void Update(World w, float dt) {
            _timer -= dt;
            if (_timer < 0f) {
                float r = Rng.Next();
                bool turn = _mode == Mode.Back;
                _mode = turn || r < 0.62f ? Mode.Crawl : r < 0.86f ? Mode.Swim : Mode.Rest;
                _timer = _mode switch { Mode.Crawl => Rng.Range(6f, 16f), Mode.Swim => Rng.Range(3f, 7f), _ => Rng.Range(1f, 4f) };
                _turn = turn ? _turn : Rng.Bell() * 0.35f;
            }
            _loose = Microscope.Approach(_loose, _mode == Mode.Swim ? 1f : 0f, 2.2f, dt);
            float beat = _mode switch { Mode.Crawl => 0.55f, Mode.Swim => 1.5f, Mode.Rest => 0.03f, _ => -0.8f };
            _beat = Microscope.Approach(_beat, beat, 4f, dt);
            _phase = (_phase + _beat * dt * MathHelper.TwoPi) % MathHelper.TwoPi;

            // On the way back the turn waits, so that it leaves the way it came.
            float steer = _mode == Mode.Back ? 0f : _turn;
            _turn *= MathF.Exp(-dt * 0.25f);
            _spin = Microscope.Approach(_spin, steer, 2f, dt);
            Heading += _spin * MathF.Abs(_beat) * 1.6f * dt;
            // Each beat moves the wave by its own length, and the body goes the other way almost as fast.
            float speed = _beat * _length / Waves * 0.8f * MathHelper.Lerp(0.85f, 0.07f, _loose);
            Vector2 v = Direction * speed;
            Position += (v + w.Flow(Position, Z) * 0.25f) * dt;
            _deep += dt * 0.07f;
            Z = Microscope.Approach(Z, MathF.Sin(_deep + _seed) * 20f, 0.2f, dt);
            w.Stir(Position, Z, v * 0.6f + Direction * (26f * _loose), 30f);

            _hunger += dt;
            if (_hunger > 0.3f) {
                _hunger = 0f;
                Energy = MathF.Min(Energy + 0.03f * w.Plankton.Eat(Mouth, Z, 15f), 1.3f);
            }
            _pump += dt * (_mode == Mode.Rest ? 1f : 3.4f);
            Live(w, dt, 420f);
            if (Energy > 1.05f && !w.InView(Position, 400f) && Rng.Chance(0.02f, dt) && w.Room<Nematode>(8)) {
                Energy *= 0.5f;
                w.Add(new Nematode(World.Home(Position + Rng.Disc() * 60f), Z));
            }
            Shape();
        }
        /// <summary>It gives up slowly while something carries it away.</summary>
        public override void Carried() {
            _loose = 1f;
            _limp = Math.Clamp((Caught - 5f) / 8f, 0f, 1f);
            _phase = Caught * 9f * MathF.Exp(-Caught * 0.12f);
            Shape();
        }
        protected override void Die(World w) => w.Add(new Remains(this, "Nematode, dying", _body, _skin, 0.3f, 0.4f, 0f, Ink.Olive, Ink.Brown, 170));

        float Waves => MathHelper.Lerp(1.35f, 0.62f, _loose);

        void Shape() {
            _body.Bend(Position, Heading, _length, Math.Clamp(-_spin * 1.7f, -1.5f, 1.5f) * (1f - _limp), MathHelper.Lerp(0.98f, 1.2f, _loose) * (1f - 0.8f * _limp), Waves, _phase, 0.95f);
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i];
                float nose = MathF.Min(s / 0.012f, 1f), front = MathF.Min(s / 0.24f, 1f), tail = Math.Clamp((s - 0.7f) / 0.3f, 0f, 1f);
                float wide = MathF.Sqrt(nose * (2f - nose)) * (0.42f + 0.58f * front * (2f - front)) * (1f - MathF.Pow(tail, 1.7f));
                _body.Width[i] = MathF.Max(_width * wide, 0.12f);
                _body.Depth[i] = Z + 5f * MathF.Sin(s * 5f + _seed);
            }
        }

        public override void Draw(Canvas c) {
            _body.Skin(c, Kind.Ciliate, _skin, 0.3f, 0.36f, 5f, _seed, 0.25f);

            // The throat is a muscle with two bulbs, and the second one grinds.
            Span<Vector3> tube = stackalloc Vector3[9];
            for (int i = 0; i < tube.Length; i++) tube[i] = _body.On(c, 0.004f + 0.2f * i / (tube.Length - 1f), 0f, 0f);
            c.Thread(tube, _width * 0.2f, _width * 0.3f, Ink.Cytoplasm, 0.7f, 0.5f);
            c.Thread(tube, 0.4f, 0.4f, Ink.Dark, -0.5f, 0.5f);
            float pump = MathF.Max(MathF.Sin(_pump * MathHelper.TwoPi), 0f);
            Bulb(c, 0.115f, 0.5f, pump * 0.5f);
            Bulb(c, 0.196f, 0.62f, pump);

            for (int i = 0; i < 26; i++) {
                float s = 0.225f + i * 0.0265f;
                float r = _body.WidthAt(s) * (0.52f + 0.1f * MathF.Sin(i * 2.3f + _seed));
                c.Blob(_body.On(c, s, 0.16f * MathF.Sin(i * 1.1f + _seed), 0f), 6.5f, r, _body.ForwardAt(s), i % 4 == 1 ? Ink.Brown : Ink.Olive, 0.8f, 0.42f, 0f, 0.85f, i, 0.35f);
            }
            for (int i = 0; i < 2; i++) {
                float s = 0.5f + i * 0.075f, r = _width * 0.6f;
                c.Blob(_body.On(c, s, -0.28f, 0.3f), r * 1.9f, r, _body.ForwardAt(s), Ink.Cytoplasm, 1.3f, 0.35f, 0.4f, 0.5f, i + 3);
            }
            if (c.Detail < 1.3f) return;
            for (int i = 0; i < _grains.Length; i++) {
                Vector4 g = _grains[i];
                if (g.W * c.Detail < 1f) continue;
                float r = g.W;
                c.Bead(_body.Within(c, g.X, g.Y, g.Z, ref r), r, i % 3 == 0 ? Ink.Olive : i % 7 == 1 ? Ink.Dark : Ink.Cytoplasm, 0.8f, 0.5f);
            }
        }
        void Bulb(Canvas c, float s, float size, float pump) {
            Vector3 at = _body.On(c, s, 0f, 0f);
            Vector2 f = _body.ForwardAt(s);
            float r = _body.WidthAt(s) * size;
            c.Blob(at, r * 1.6f, r, f, Ink.Cytoplasm, 1.4f, 0.5f, 0.2f, 0.4f, 5);
            c.Blob(at, r * 0.6f, r * (0.14f + 0.3f * pump), f, Ink.Dark, -0.8f, 0.5f);
        }

        readonly Body _body = new(84);
        readonly Vector4[] _grains;
        readonly float _length, _width, _seed;
        Mode _mode = Mode.Crawl;
        float _timer, _phase, _loose, _beat = 0.5f, _turn, _spin, _deep, _hunger, _pump, _limp;
        static readonly Ink _skin = new(0.74f, 0.75f, 0.7f);
    }
}
