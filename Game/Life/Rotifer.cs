using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// An animal of about a thousand cells, no bigger than the ciliates around it. It holds on with its foot and pulls food in with
    /// two wheels of hair, or folds them away and creeps along like an inchworm.
    /// </summary>
    public sealed class Rotifer : Organism {
        /// <param name="orange">The small kind that lives in moss.</param>
        public Rotifer(Vector2 position, float z, bool orange = false) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            Orange = orange;
            _length = orange ? Rng.Range(170f, 235f) : Rng.Range(250f, 330f);
            _width = _length * (orange ? 0.128f : 0.115f);
            _body.Rest = _length;
            _body.Girth = _width;
            _tint = orange ? _amber : _skin;
            Radius = _length * 1.3f;
            _seed = Rng.Next() * 20f;
            _timer = Rng.Range(8f, 30f);
            _grains = new Vector4[90];
            for (int i = 0; i < _grains.Length; i++) {
                Vector2 d = Rng.Disc();
                _grains[i] = new Vector4(i < 60 ? Rng.Range(0.37f, 0.7f) : Rng.Range(0.06f, 0.9f), d.X, d.Y, 0.6f + 2.2f * MathF.Pow(Rng.Next(), 3f));
            }
            Shape();
        }

        public override string Name => "Rotifer";
        public readonly bool Orange;
        public override float GoodView => Orange ? 300f : 420f;
        public override float Meat => 0.5f;
        public override float Bite => 12f;
        public override float Girth => _width;
        public override Ink Tint => _orange;
        public override float Weight => 40f;
        public override void Outline(Contacts c) => c.Add(_body);
        public override void Touched(World w, in Touch t, float dt) {
            // The foot holds on.
            if (_mode == Mode.Creep) Heading += t.Turn;
            if (_mode != Mode.Feed || t.By.Weight < 0.6f || t.Depth < 3f || t.At > 0.5f || !Rng.Chance(1.2f, dt)) return;
            _mode = Mode.Hide;
            _timer = Rng.Range(1.5f, 3.5f);
        }
        public override Vector2 Center => World.Home(_body.Spine[_body.N / 2]);
        public override Vector2 Mouth => World.Home(_body.Spine[0]);
        public override float HalfLength => _length * _reach * 0.5f;
        protected override void Door(Organism prey, out Vector2 at, out Vector2 way) {
            way = _body.Forward[0];
            at = Mouth + way * prey.HalfLength;
        }

        public override Moment Moment(World w) => base.Moment(w) is { Interest: > 0f } m ? m : _mode == Mode.Creep && Captor == null ? new Moment(0.2f, "crawling") : default;

        enum Mode { Feed, Creep, Hide }

        static bool Prey(Organism o) => o is Chlamydomonas;
        public override bool Eats(Organism o) => Prey(o);
        public override void Digest(Organism prey) {
            base.Digest(prey);
            _gut.Add(prey, prey.Bite * 1.4f, 0.38f, Rng.Range(-0.2f, 0.2f), 3f);
        }

        public override void Update(World w, float dt) {
            _time += dt;
            _gut.Update(dt);
            // It can wait for a very long time, so it goes hungry without dying.
            Energy = MathF.Max(Energy - dt / 600f, 0.1f);
            _timer -= dt;
            if (_timer < 0f) {
                float r = Rng.Next();
                _mode = _mode != Mode.Feed && r < 0.75f ? Mode.Feed : r < 0.85f ? Mode.Creep : Mode.Hide;
                _timer = _mode switch { Mode.Feed => Rng.Range(18f, 45f), Mode.Creep => Rng.Range(8f, 20f), _ => Rng.Range(1.5f, 3.5f) };
                _step = 0f;
                _turn = Rng.Bell() * 0.5f;
            }

            bool hold = false;
            if (_mode == Mode.Creep) {
                // Stretch with the foot stuck, then stick the head and pull the foot along.
                float before = MathF.Floor(_step);
                _step += dt / 2.6f;
                if (before == 0f && _curlTo == 0f || MathF.Floor(_step) > before) {
                    // Every step goes somewhere else, and some of them end in a tight curl.
                    _curlTo = Rng.Bell() * 2.6f;
                    _rollTo = Rng.Bell() * 1.7f;
                }
                float k = _step % 1f;
                hold = k > 0.55f;
                float go = hold ? 1f - (k - 0.55f) / 0.45f : k / 0.55f;
                _reach = Microscope.Approach(_reach, 0.62f + 0.53f * go * go * (3f - 2f * go), 9f, dt);
                Vector2 away = w.Avoid(Mouth, Z, 20f);
                float turn = away == Vector2.Zero ? _turn : Math.Clamp(Toward(away), -1f, 1f) * 1.4f;
                if (!hold) Heading += turn * dt;
            } else {
                _reach = Microscope.Approach(_reach, _mode == Mode.Hide ? 0.5f : 1f + 0.03f * MathF.Sin(_time * 0.7f), _mode == Mode.Hide ? 9f : 1.4f, dt);
            }
            if (_mode != Mode.Creep) {
                _curlTo = 0f;
                _rollTo = 0.45f * MathF.Sin(_time * 0.23f + _seed);
            }
            _curl = Microscope.Approach(_curl, _curlTo, 2.2f, dt);
            _roll = Microscope.Approach(_roll, _rollTo, 1.8f, dt);
            _back = Microscope.Approach(_back, _roll, 2.5f, dt);
            _open = Microscope.Approach(_open, _mode == Mode.Feed && _reach > 0.85f ? 1f : 0f, _mode == Mode.Feed ? 1.6f : 7f, dt);
            Vector2 head = World.Home(_body.Spine[0]);
            Shape();
            if (hold) {
                Position += World.Delta(World.Home(_body.Spine[0]), head);
                _body.Anchor(Position);
            }

            if (_open > 0.6f) {
                Vector2 f = _body.Forward[0];
                w.Stir(World.Home(_body.Spine[0] + f * 34f), Z, -f * 105f, 46f);
                _meal += dt;
                if (_meal > 0.4f) {
                    _meal = 0f;
                    Energy = MathF.Min(Energy + 0.01f * w.Plankton.Eat(Mouth, Z, 26f), 1.4f);
                    if (Energy < 1.2f && w.Nearest(Mouth, Z, 38f, 20f, Prey) is { } prey) prey.Captor = this;
                }
            }
            if (Energy > (Orange ? 0.9f : 1.15f) && !w.InView(Position, 400f) && Rng.Chance(Orange ? 0.03f : 0.01f, dt) && w.Room<Rotifer>(Orange ? 30 : 6)) {
                Energy *= 0.5f;
                w.Add(new Rotifer(World.Home(Position + Rng.Disc() * 80f), Z, Orange));
            }
        }

        /// <summary>Something got hold of its foot. It pulls everything in, and gets thinner while it's being emptied.</summary>
        public override void Carried() {
            if (Drained < 1f) _time += 1f / 60f;
            _reach = MathHelper.Lerp(_reach, 0.46f + 0.03f * MathF.Sin(Caught * 5f) * MathF.Exp(-Caught * 0.2f), 0.12f);
            _open = 0f;
            Shape();
        }

        static readonly (float S, float W)[] _outline = [(0f, 0.16f), (0.03f, 0.42f), (0.1f, 0.5f), (0.2f, 0.52f), (0.27f, 0.62f), (0.33f, 0.88f), (0.45f, 1f), (0.6f, 0.98f), (0.7f, 0.8f), (0.78f, 0.5f), (0.86f, 0.34f), (0.95f, 0.22f), (1f, 0.05f)];
        static float Outline(float s) {
            int i = 0;
            while (i < _outline.Length - 2 && _outline[i + 1].S < s) i++;
            float step = _outline[i + 1].S - _outline[i].S;
            float k = Math.Clamp((s - _outline[i].S) / step, 0f, 1f);
            return MathHelper.Hermite(_outline[i].W, Slope(i) * step, _outline[i + 1].W, Slope(i + 1) * step, k);
        }
        /// <summary>A slope that keeps the curve smooth without letting it swing past the points.</summary>
        static float Slope(int i) {
            if (i == 0 || i == _outline.Length - 1) return 0f;
            float a = (_outline[i].W - _outline[i - 1].W) / (_outline[i].S - _outline[i - 1].S), b = (_outline[i + 1].W - _outline[i].W) / (_outline[i + 1].S - _outline[i].S);
            return a * b <= 0f ? 0f : 2f * a * b / (a + b);
        }

        void Shape() {
            float length = _length * _reach;
            float sway = 0.5f * MathF.Sin(_time * 0.33f + _seed) + 0.35f * MathF.Sin(_time * 0.17f + _seed * 2f);
            _body.Twist(Position, Z, Heading + sway * 0.18f, length, sway * 0.55f * MathF.Cos(_roll) + _curl, sway * 0.55f * MathF.Sin(_roll), _roll, _back, 0.04f, 1f, _time * 0.8f);
            _body.Anchor(Position);
            _fat = _width * MathF.Pow(1f / _reach, 0.55f) * (1f - 0.5f * Drained);
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i];
                float wide = Outline(s) + 0.34f * _open * Bump(s, 0.045f, 0.04f);
                // The neck and the foot slide into each other like the tubes of a telescope.
                float rings = MathF.Abs(s - 0.5f) > 0.2f ? 0.035f * MathF.Sin(s * 62f) : 0f;
                _body.Width[i] = MathF.Max(_fat * wide * (1f + rings), 0.05f);
            }
        }

        public override void Draw(Canvas c) {
            _body.Skin(c, Kind.Ciliate, _tint, 0.16f, 0.42f, 6f, _seed);
            float full = 1f - 0.85f * Drained;

            // Folds of the skin along the trunk.
            Span<Vector3> fold = stackalloc Vector3[12];
            for (int k = 0; k < 6; k++) {
                float t = -0.86f + k * 0.344f;
                // From the middle to both ends, so that both fade out.
                for (int half = 0; half < 2; half++) {
                    float end = half == 0 ? 0.31f + 0.02f * MathF.Abs(k - 2.5f) : 0.76f;
                    for (int i = 0; i < fold.Length; i++) {
                        float s = MathHelper.Lerp(0.5f, end, i / (fold.Length - 1f));
                        // None of them is quite straight.
                        fold[i] = _body.On(c, s, t + 0.035f * MathF.Sin(s * 23f + k * 2.3f + _seed) + 0.012f * MathF.Sin(s * 67f + k * 4.1f), 0.12f);
                    }
                    c.Thread(fold, 0.75f, 0.05f, Ink.Cytoplasm, 1.1f, 0.95f);
                }
            }

            // Stomach and intestine, full of what it ate.
            for (int i = 0; i < 9; i++) {
                float s = 0.385f + i * 0.034f;
                float r = _fat * (0.6f - 0.042f * i + 0.05f * MathF.Sin(i * 2.1f + _time * 0.8f));
                c.Blob(_body.On(c, s, 0.1f * MathF.Sin(i * 1.7f + _seed), 0f), r * 1.15f, r, _body.ForwardAt(s), Orange ? i % 3 == 0 ? Ink.Golden : _orange : i % 3 == 0 ? Ink.Olive : _food, 1.6f, (Orange ? 0.8f : 1.15f) * full, 0f, 0.8f, i, 0.6f);
            }
            c.Blob(_body.On(c, 0.735f, 0f, 0f), _fat * 0.34f, _fat * 0.24f, _body.ForwardAt(0.735f), Orange ? Ink.Golden : Ink.Chlorophyll, 1.2f, 0.9f * full, 0f, 0.7f, 3, 0.5f);
            for (int i = 0; i < _grains.Length; i++) {
                Vector4 g = _grains[i];
                float r = g.W;
                bool food = i < 60;
                if (r * c.Detail < 0.6f) continue;
                c.Bead(_body.Within(c, g.X, g.Y * (food ? 0.5f : 0.85f), g.Z * 0.6f, ref r), r, food ? i % 3 == 0 ? Orange ? _orange : Ink.Lime : Ink.Golden : Ink.Cytoplasm, 1f, 0.6f * full);
            }
            if (Drained <= 0f) _gut.Draw(c, _body, 0.55f);

            if (Orange) {
                // The yolk that its eggs grow out of.
                float yolk = _fat * 0.34f;
                c.Blob(_body.On(c, 0.55f, 0.48f, 0.3f), yolk * 1.5f, yolk, _body.ForwardAt(0.55f), _orange, 1.8f, 0.55f * full, 0f, 0.6f, 5, 0.9f);
            }

            // The jaws never stop chewing.
            float chew = _open * MathF.Max(MathF.Sin(_time * 8f), 0f);
            Vector3 jaws = _body.On(c, 0.262f, 0f, 0f);
            Vector2 side = _body.Side[_body.N / 4], ahead = _body.ForwardAt(0.262f);
            c.Bead(jaws, _fat * 0.36f, Ink.Cytoplasm, 1.4f, 0.6f, 0.4f, 0.4f, 2);
            for (int k = -1; k <= 1; k += 2) c.Blob(jaws + new Vector3(side * (k * _fat * (0.09f + 0.07f * chew)), 1f), _fat * 0.2f, _fat * 0.09f, ahead, Ink.Olive, 1.3f, 0.7f);
            for (int k = -1; k <= 1; k += 2) c.Blob(_body.On(c, 0.135f, 0.32f * k, 0.6f), 2.6f, 1.6f, _body.ForwardAt(0.135f), Ink.Red, 0.5f, 1.6f);

            // Two toes.
            int last = _body.N - 1;
            Vector2 back = -_body.Forward[last], across = _body.Side[last];
            Span<Vector3> toe = stackalloc Vector3[2];
            for (int k = -1; k <= 1; k += 2) {
                toe[0] = _body.On(c, 0.965f, 0.4f * k, 0f);
                toe[1] = toe[0] + new Vector3(back * 13f + across * (k * 7f), 0f);
                c.Thread(toe, 1.7f, 0.3f, Ink.Cytoplasm, 0.7f, 0.5f);
            }
            if (_open > 0.15f) {
                Wheel(c, -1f);
                Wheel(c, 1f);
            }
        }

        void Wheel(Canvas c, float hand) {
            Vector2 f = _body.Forward[0], side = _body.Side[0];
            Vector2 facing = Vector2.Normalize(f + side * (hand * 0.42f)), wide = new(-facing.Y, facing.X);
            float rx = _fat * 0.52f * _open, ry = rx * 0.3f;
            Vector3 at = c.At(_body.Spine[0], _body.Depth[0]) + new Vector3(side * (hand * _fat * 0.62f * _open) + f * (_fat * 0.1f * _open), 0f);
            c.Blob(at - new Vector3(facing * (rx * 0.45f), 0f), rx * 0.62f, rx * 0.72f, facing, _skin, 1.6f, 0.4f, 0f, 0.3f, 4, 0.8f);
            c.Blob(at, rx, ry, wide, _skin, 1.6f, 0.4f, 0.5f);
            const int steps = 24;
            Vector2 lastRoot = default, lastNormal = default;
            float arc = 0f, lastOpacity = 0f, step = MathHelper.TwoPi * rx / steps;
            Color color = Ink.Cytoplasm.WithAlpha(1f);
            for (int i = 0; i <= steps; i++) {
                float a = i * MathHelper.TwoPi / steps, cos = MathF.Cos(a), sin = MathF.Sin(a);
                Vector2 root = wide * (cos * rx) + facing * (sin * ry);
                Vector2 normal = Vector2.Normalize(wide * (cos * 0.7f) + facing * (sin * 0.3f + 0.6f));
                float opacity = 1.5f + 0.7f * sin;
                if (i > 0) {
                    float p0 = arc * 0.2f - hand * _time * 14f, p1 = (arc + step) * 0.2f - hand * _time * 14f;
                    Body.Hair(c, color, at, lastRoot, root, lastNormal, normal, at.Z + sin * 3f, arc, arc + step, p0, p1, 13f * _open, 2.4f, 5f, lastOpacity, opacity, 0.34f);
                    arc += step;
                }
                lastRoot = root;
                lastNormal = normal;
                lastOpacity = opacity;
            }
        }

        readonly Ink _tint;
        readonly Body _body = new(64, 1.15f);
        // The jaws crush everything on its way in.
        readonly Gut _gut = new(9f);
        readonly Vector4[] _grains;
        readonly float _length, _width, _seed;
        Mode _mode;
        float _time, _timer, _step, _turn, _meal, _open, _fat, _reach = 1f, _curl, _curlTo, _roll, _rollTo, _back;
        static readonly Ink _skin = new(0.74f, 0.74f, 0.68f), _food = new(0.62f, 0.64f, 0.1f), _amber = new(0.78f, 0.62f, 0.38f), _orange = new(0.84f, 0.36f, 0.04f);
    }
}
