using System;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A crustacean in a clear shell. It hops with its antennae and sinks in between, while the legs inside of the shell never stop
    /// filtering. The young grow in a pouch on its back.
    /// </summary>
    public sealed class WaterFlea : Organism {
        public WaterFlea(Vector2 position, float z, float grown = 1f) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _size = Rng.Range(285f, 350f);
            _body.Girth = _size * 0.31f;
            _grown = grown;
            _hand = Rng.Next() < 0.5f ? -1f : 1f;
            _seed = Rng.Next() * 20f;
            _brood = grown < 1f ? 0f : Rng.Next();
            _clutch = 3 + Rng.Int(3);
            _body.Flatness = 0.32f;
            Shape();
        }

        public override string Name => "Water flea";
        public override float GoodView => 480f;
        public override float Weight => 60f;
        public override float Girth => _size * 0.31f * _grown;
        public override float Meat => 0.75f;
        public override Ink Tint => Ink.Olive;
        public override float Bite => 13f;
        public override void Outline(Contacts c) => c.Add(_body);
        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            if (t.Depth > 3f && t.By.Weight >= 1f && _stroke >= 1f) _wait = MathF.Min(_wait, 0.05f);
        }
        public override Vector2 Mouth => World.Home(To2(_body.Map(0.24f, 0.5f * _hand, 0f)));

        static bool Prey(Organism o) => o is Chlamydomonas;
        public override bool Eats(Organism o) => Prey(o);
        public override float Grip => 0.6f;
        protected override void Door(Organism prey, out Vector2 at, out Vector2 way) {
            way = _body.SideAt(0.24f) * _hand;
            at = Mouth + way * prey.HalfLength;
        }
        public override void Digest(Organism prey) {
            base.Digest(prey);
            _gut.Add(prey, prey.Bite * 1.5f, 0f, 0f, 2.5f);
        }

        public override void Update(World w, float dt) {
            _time += dt;
            _gut.Update(dt);
            _wait -= dt;
            if (_stroke < 1f) {
                _stroke = MathF.Min(_stroke + dt / 0.5f, 1f);
            } else if (_wait < 0f) {
                if (_hops <= 0) {
                    // It hops a few times in a row, then lets itself sink.
                    _hops = 3 + Rng.Int(7);
                    _wait = Rng.Range(1f, 4f);
                    _aim = Rng.Bell() * 1.3f;
                } else {
                    _hops--;
                    _stroke = 0f;
                    _wait = Rng.Range(0.08f, 0.5f);
                    _force = Rng.Range(0.65f, 1.1f);
                    w.Say(Cue.Jump, Position, Z, 0.8f);
                }
            }
            Vector2 away = w.Avoid(Position, Z, _size * 0.4f);
            if (away != Vector2.Zero) _aim = Math.Clamp(Toward(away), -1f, 1f) * 1.6f;
            bool push = _stroke is > 0.02f and < 0.34f;
            if (push) _speed += Direction * (_force * 4600f * dt);
            _spin = Microscope.Approach(_spin, push ? _aim * 2.2f : _aim * 0.12f, 6f, dt);
            Heading += _spin * dt;
            // Water is thick at this size, so it stops as soon as it stops pushing.
            _speed *= MathF.Exp(-7f * dt);
            Vector2 sink = new Vector2(0.15f, 1f) * 9f;
            Position += (_speed + sink + w.Flow(Position, Z) * 0.3f) * dt;
            _deep += dt * 0.09f;
            Z = Microscope.Approach(Z, MathF.Sin(_deep + _seed) * 9f, 0.3f, dt);
            if (push) w.Stir(Position, Z, _speed * 0.8f, 62f);
            // The legs pull a current into the shell.
            Vector2 mouth = Mouth;
            w.Stir(mouth, Z, World.Delta(mouth, Position) * 0.35f, 40f);

            _hunger += dt;
            if (_hunger > 0.4f) {
                _hunger = 0f;
                Energy = MathF.Min(Energy + 0.012f * w.Plankton.Eat(mouth, Z, 34f), 1.3f);
                if (Energy < 1.1f && w.Nearest(mouth, Z, 55f, 26f, Prey) is { } prey) prey.Captor = this;
            }
            _grown = MathF.Min(_grown + dt / 260f, 1f);
            if (_grown >= 1f && Energy > 0.6f) _brood += dt / 150f;
            if (_brood >= 1f) {
                _brood = 0f;
                Energy -= 0.15f;
                for (int i = 0; i < _clutch; i++) if (w.Room<WaterFlea>(8)) w.Add(new WaterFlea(World.Home(To2(_body.Map(0.62f + 0.06f * i, -0.7f * _hand, 0f))), Z, 0.36f) { Energy = 0.6f });
            }
            Live(w, dt, 330f);
            Shape();
        }
        /// <summary>It fights for a few seconds, until the venom works.</summary>
        public override void Carried() {
            _time += 0.016f;
            _stroke = Caught < 7f ? Caught * 2.3f % 1f : 1f;
            Shape();
        }
        protected override void Die(World w) => w.Add(new Remains(this, "Water flea, dying", _body, _shell, 0.03f, 0.3f, 0.3f, Ink.Olive, Ink.Golden, 620));

        void Shape() {
            float length = _size * _grown;
            Radius = length * 1.05f;
            _body.Bend(Position, Heading, length, 0.62f * _hand);
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i];
                float head = MathF.Min(s / 0.17f, 1f), back = Math.Clamp((s - 0.52f) / 0.48f, 0f, 1f), rise = Math.Clamp((s - 0.12f) / 0.36f, 0f, 1f);
                float wide = 0.5f * MathF.Sqrt(head * (2f - head)) + 0.5f * rise * rise * (3f - 2f * rise);
                wide *= MathF.Pow(MathF.Max(1f - back * back, 0f), 0.62f);
                _body.Width[i] = MathF.Max(0.31f * length * wide, 0.1f);
                _body.Depth[i] = Z;
            }
        }

        public override void Draw(Canvas c) {
            float u = _size * _grown / 320f;
            Antenna(c, u, -1f);
            _body.Skin(c, Kind.Ciliate, _shell, 0.03f, 0.3f, 30f, _seed, 0.6f);
            // The two edges of the shell meet along the belly.
            Span<Vector3> hem = stackalloc Vector3[14];
            for (int i = 0; i < hem.Length; i++) {
                float k = i / (hem.Length - 1f);
                hem[i] = _body.On(c, 0.3f + 0.66f * k, _hand * (0.86f - 0.1f * MathF.Sin(k * MathF.PI)), 0.3f);
            }
            c.Thread(hem, 1.3f * u, 0.8f * u, Ink.Cytoplasm, 1.1f, 0.6f);

            // The spine at the back.
            Span<Vector3> tail = stackalloc Vector3[4];
            Vector2 back = -_body.Forward[_body.N - 1], up = _body.Side[_body.N - 1] * -_hand;
            Vector3 end = _body.On(c, 0.97f, -0.2f * _hand, 0f);
            for (int i = 0; i < tail.Length; i++) tail[i] = end + new Vector3((back * i * 17f + up * (i * i * 1.4f)) * u, 0f);
            c.Thread(tail, 4f * u, 0.5f * u, _shell, 0.5f, 0.6f);

            Flesh(c, u);
            Limbs(c, u);
            Brood(c, u);

            float beat = MathF.Pow(0.5f + 0.5f * MathF.Sin(_time * 27f), 2f);
            c.Bead(_body.On(c, 0.33f, -0.58f * _hand, 0.1f), (11f - 3f * beat) * u, _heart, 1.7f, 0.5f, 0.3f, 0.3f, 1);

            // One big eye, which never holds still.
            var jitter = new Vector2(MathF.Sin(_time * 9f), MathF.Cos(_time * 7.3f)) * (1.1f * u);
            Vector3 eye = _body.On(c, 0.075f, 0.12f * _hand, 0.2f) + new Vector3(jitter, 0f);
            for (int i = 0; i < 9; i++) {
                float a = i * MathHelper.TwoPi / 9f + MathF.Sin(_time * 3f) * 0.12f;
                c.Bead(eye + new Vector3(new Vector2(MathF.Cos(a), MathF.Sin(a)) * (11.5f * u), 0f), 3.4f * u, Ink.Cytoplasm, 1.4f, 0.25f, 0.3f);
            }
            c.Bead(eye, 11.5f * u, Ink.Dark, 2f, 1.7f, 0f, 0.3f, 4, 0.85f);
            c.Bead(_body.On(c, 0.16f, 0.45f * _hand, 0.2f), 2.6f * u, Ink.Dark, 0.7f, 1.3f);
            Antenna(c, u, 1f);
        }

        void Flesh(Canvas c, float u) {
            for (int i = 0; i < 8; i++) {
                float k = i / 7f, s = 0.12f + 0.62f * k;
                float r = _body.WidthAt(s) * (0.62f - 0.1f * k);
                c.Blob(_body.On(c, s, _hand * (0.02f + 0.12f * k), 0f), 30f * u, r, _body.ForwardAt(s), i % 3 == 1 ? Ink.Golden : _flesh, 3f, 0.95f, 0f, 0.7f, i, 0.25f);
            }
            for (int i = 0; i < 26; i++) {
                // Drops of fat along the gut.
                float s = 0.3f + 0.5f * Rng.Hash(i + 11), t = _hand * (Rng.Hash(i + 57) * 0.8f - 0.35f), r = (2f + 5f * Rng.Hash(i + 91) * Rng.Hash(i + 23)) * u;
                if (r * c.Detail > 1.2f) c.Bead(_body.On(c, s, t, 0.4f * Rng.Hash(i) - 0.2f), r, i % 4 == 0 ? Ink.Rust : Ink.Golden, 1.8f, 0.5f);
            }
            Span<Vector3> gut = stackalloc Vector3[31];
            for (int i = 0; i < gut.Length; i++) {
                // The food moves along in waves.
                float wave = 0.03f * MathF.Sin(i * 0.37f - _time * 1.3f);
                Vector2 p = Down(i / 30f);
                gut[i] = _body.On(c, p.X, (p.Y + wave) * _hand, 0f);
            }
            c.Thread(gut, 13.5f * u, 10f * u, _bile, 0.12f, 0.5f, 0.8f, 1e6f, true);
            // What it ate is packed in clumps, darker the further it got.
            for (int i = 5; i < gut.Length - 3; i++) {
                float h = Rng.Hash(i * 7 + _clutch), k = i / 30f;
                Vector2 along = Vector2.Normalize(new Vector2(gut[i + 1].X - gut[i - 1].X, gut[i + 1].Y - gut[i - 1].Y));
                Ink ink = h < 0.3f ? Ink.Olive : h < 0.65f ? Ink.Brown : Ink.Dark;
                c.Blob(gut[i] + new Vector3(new Vector2(-along.Y, along.X) * ((h - 0.5f) * 5f * u), 0f), 12f * u, (6.5f + 3.5f * Rng.Hash(i + 71)) * u, along, ink, 0.8f, (0.35f + 0.45f * k) * (0.5f + 0.5f * MathF.Min(Energy, 1f)), 0f, 0.9f, i, 0.5f);
            }
            _gut.Draw(c, _body, _down, _hand);
        }
        /// <summary>The way through the gut, from 0 to 1.</summary>
        static Vector2 Down(float k) {
            float at = k * (_path.Length - 1);
            int n = Math.Min((int)at, _path.Length - 2);
            return Vector2.CatmullRom(_path[Math.Max(n - 1, 0)], _path[n], _path[n + 1], _path[Math.Min(n + 2, _path.Length - 1)], at - n);
        }
        static readonly Func<float, Vector2> _down = Down;
        static readonly Vector2[] _path = [new(0.17f, 0.42f), new(0.13f, 0.2f), new(0.15f, -0.08f), new(0.24f, -0.24f), new(0.36f, -0.26f), new(0.48f, -0.2f), new(0.6f, -0.14f), new(0.71f, -0.06f), new(0.79f, 0.07f), new(0.84f, 0.28f), new(0.86f, 0.55f)];

        /// <summary>Five pairs of legs beat one after the other, and comb the water for food.</summary>
        void Limbs(Canvas c, float u) {
            Span<Vector3> leg = stackalloc Vector3[4], hair = stackalloc Vector3[2];
            for (int i = 0; i < 5; i++) {
                float s = 0.31f + 0.082f * i, swing = MathF.Sin(_time * 31f - i * 1.15f);
                Vector2 f = _body.ForwardAt(s), belly = new Vector2(-f.Y, f.X) * _hand;
                Vector3 root = _body.On(c, s, 0.2f * _hand, 0.1f);
                float reach = _body.WidthAt(s) * 0.56f, lean = -0.35f + 0.3f * swing;
                for (int j = 0; j < leg.Length; j++) {
                    float k = j / 3f;
                    leg[j] = root + new Vector3((belly * k + f * (lean * k * k)) * reach, 0f);
                }
                c.Thread(leg, 8.5f * u, 4.5f * u, _flesh, 0.16f, 0.32f, 0.8f, 1e6f, true);
                if (c.Detail < 0.9f) continue;
                for (int j = 0; j < 9; j++) {
                    float k = 0.25f + 0.8f * j / 8f;
                    hair[0] = root + new Vector3((belly * k + f * (lean * k * k)) * reach, 0f);
                    hair[1] = hair[0] + new Vector3((belly * 0.55f - f * (0.75f + 0.2f * swing)) * (23f * u), 0f);
                    c.Thread(hair, 0.6f * u, 0.2f * u, Ink.Cytoplasm, 1.1f, 0.9f);
                }
            }
            // The claw that keeps the shell clean.
            Vector3 hip = _body.On(c, 0.84f, 0.3f * _hand, 0f);
            Vector2 ahead = _body.ForwardAt(0.8f), down = new Vector2(-ahead.Y, ahead.X) * _hand;
            for (int j = 0; j < leg.Length; j++) {
                float k = j / 3f;
                leg[j] = hip + new Vector3((down * (k * 34f) + ahead * (k * k * 26f)) * u, 0f);
            }
            c.Thread(leg, 9f * u, 2.5f * u, _flesh, 0.3f, 0.5f, 0.3f);
        }

        void Brood(Canvas c, float u) {
            if (_brood <= 0f) return;
            float age = _brood, r = (13f + 5f * age) * u;
            for (int i = 0; i < _clutch; i++) {
                float s = 0.47f + 0.085f * i, t = -_hand * (0.68f - 0.06f * (i % 2));
                Vector3 p = _body.On(c, s, t, 0.3f * (i % 2));
                Vector2 f = _body.ForwardAt(s);
                c.Blob(p, r * (1f + 0.25f * age), r, f, Ink.Lime, 2.2f, 0.4f, 0.15f, 0.6f, i);
                c.Blob(p, r * 0.6f, r * 0.45f, f, Ink.Golden, 1.2f, 0.5f, 0f, 0.6f, i + 8, 0.3f);
                // The eyes show up before they're born.
                if (age > 0.55f) c.Bead(p + new Vector3(f * (r * 0.72f), 1f), 2.8f * u * MathF.Min((age - 0.55f) * 5f, 1f), Ink.Dark, 0.8f, 1.3f);
            }
        }

        /// <summary>Each antenna splits in two, and the feathered hair opens up like an oar on the way back.</summary>
        void Antenna(Canvas c, float u, float near) {
            // A quick stroke, then a slow return.
            float down = _stroke < 0.3f ? _stroke / 0.3f : 1f - (_stroke - 0.3f) / 0.7f;
            down = down * down * (3f - 2f * down);
            float idle = 0.06f * MathF.Sin(_time * 2.1f + near);
            float swing = 0.3f + idle + 1.75f * down + (near > 0f ? 0f : 0.16f);
            float open = _stroke < 0.3f ? 1f : 0.45f + 0.55f * (1f - down);
            // Being swallowed folds them against the shell.
            float fold = Math.Clamp((Caught - 10f) / 5f, 0f, 1f);
            swing = MathHelper.Lerp(swing, 2.75f, fold);
            open *= 1f - 0.8f * fold;
            Vector2 f = _body.ForwardAt(0.15f), belly = new Vector2(-f.Y, f.X) * _hand;
            Vector3 at = _body.On(c, 0.155f, 0.62f * _hand, 0.16f * near);
            Vector2 d = f * MathF.Cos(swing) + belly * MathF.Sin(swing);
            Span<Vector3> arm = stackalloc Vector3[3], twig = stackalloc Vector3[5], hair = stackalloc Vector3[4];
            for (int i = 0; i < arm.Length; i++) arm[i] = at + new Vector3(d * (i * 21f * u), near * 1.2f * i);
            c.Thread(arm, 7.5f * u, 5f * u, _shell, 0.3f, 0.8f, 0.4f, 9f);
            for (int side = -1; side <= 1; side += 2) {
                float a = swing + side * (0.16f + 0.2f * open);
                twig[0] = arm[^1];
                for (int i = 1; i < twig.Length; i++) {
                    float bend = a - 0.1f * i * (_stroke < 0.3f ? 1f : -0.4f);
                    twig[i] = twig[i - 1] + new Vector3((f * MathF.Cos(bend) + belly * MathF.Sin(bend)) * (15.5f * u), near * 0.6f);
                }
                c.Thread(twig, 3.3f * u, 1.3f * u, _shell, 0.5f, 0.9f, 0.2f, 15.5f * u);
                for (int i = 0; i < 5; i++) {
                    int from = Math.Min(i + 1, 4);
                    float lean = a + (i == 4 ? 0.1f : -0.1f) * side + side * open * (0.62f - 0.13f * i), reach = (52f - 2f * i) * u;
                    for (int j = 0; j < hair.Length; j++) {
                        float k = j / 3f, trail = lean - k * k * (_stroke < 0.3f ? 0.55f : -0.12f);
                        hair[j] = twig[from] + new Vector3((f * MathF.Cos(trail) + belly * MathF.Sin(trail)) * (reach * k), 0f);
                    }
                    c.Thread(hair, 0.95f * u, 0.2f * u, Ink.Cytoplasm, 1.3f, 0.9f);
                }
            }
        }

        static Vector2 To2(Vector3 p) => new(p.X, p.Y);

        readonly Body _body = new(48);
        readonly Gut _gut = new(12f);
        readonly float _size, _hand, _seed;
        readonly int _clutch;
        Vector2 _speed;
        float _time, _grown, _brood, _stroke = 1f, _wait = 1f, _force = 1f, _aim, _spin, _deep, _hunger;
        int _hops = 3;
        static readonly Ink _shell = new(0.8f, 0.78f, 0.62f), _flesh = new(0.76f, 0.72f, 0.34f), _heart = new(0.85f, 0.6f, 0.45f), _bile = new(0.5f, 0.58f, 0.12f);
    }
}
