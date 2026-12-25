using System;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A crustacean folded up in a hairy shell with two halves, like a clam that swims. The antennae row it along in bouts. When
    /// something big bumps into it, everything goes inside and the shell shuts.
    /// </summary>
    public sealed class Ostracod : Organism {
        public Ostracod(Vector2 position, float z, float grown = 1f) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _full = Rng.Range(330f, 410f);
            _grown = grown;
            _hand = Rng.Next() < 0.5f ? -1f : 1f;
            _seed = Rng.Int(9999);
            _body.Flatness = 0.3f;
            _body.Girth = _full * 0.268f;
            for (int i = 0; i < _hairs.Length; i++) {
                float k = (i + Rng.Range(0.1f, 0.9f)) / _hairs.Length;
                // Around the back from the front to the rear, then along the belly.
                bool back = i < 74;
                float s = back ? 0.5f - 0.5f * MathF.Cos(MathF.PI * MathF.Min(i / 73f, 1f)) : 0.78f + 0.22f * (k - 0.72f) / 0.28f;
                float rear = Math.Clamp((s - 0.5f) * 2f, 0f, 1f), front = Math.Clamp((0.3f - s) * 3.4f, 0f, 1f);
                _hairs[i] = new Hair { S = Math.Clamp(s, 0.004f, 0.996f), Side = back ? -1f : 1f, Length = (0.065f + 0.075f * rear + 0.03f * front) * Rng.Range(0.6f, 1.25f), Lean = Rng.Range(-0.3f, 0.3f), Up = Rng.Range(-0.7f, 0.7f) };
            }
            Shape();
        }
        struct Hair {
            public float S, Side, Length, Lean, Up;
        }

        public override string Name => _grown < 0.7f ? "Ostracod, young" : "Ostracod";
        public override float GoodView => 200f + 380f * _grown;
        public override float Weight => 70f * _grown;
        public override float Girth => Size * 0.3f;
        public override void Outline(Contacts c) => c.Add(_body);
        float Size => _full * _grown;
        public override Moment Moment(World w) => _shut > 0.3f ? new Moment(0.6f, "closed up") : base.Moment(w);
        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            if (t.Depth < 4f || t.By.Weight < 5f) return;
            if (_shut <= 0f && _bold <= 0f) {
                _shut = Rng.Range(1.6f, 3.6f);
                // It gets used to being pushed around.
                _bold = Rng.Range(9f, 20f);
                w.Say(Cue.Snap, Position, Z, 0.6f);
            }
            _aim = Away(t) * 1.4f;
        }

        static bool Prey(Organism o) => o is Lingulodinium or Diatom { Long: false, Empty: false };
        public override bool Eats(Organism o) => Prey(o);
        public override float Grip => 0.8f;
        protected override void Door(Organism prey, out Vector2 at, out Vector2 way) {
            way = _body.SideAt(0.27f) * _hand;
            at = Mouth + way * prey.HalfLength;
        }
        public override void Digest(Organism prey) {
            base.Digest(prey);
            _gut.Add(prey, prey.Bite * 1.3f, 0f, 0f, 3f);
        }
        /// <summary>The way from the mouth to the end of the gut, from 0 to 1.</summary>
        static Vector2 Down(float k) => k < 0.25f ? Vector2.Lerp(new Vector2(0.27f, 0.7f), new Vector2(0.36f, 0.12f), k * 4f) : Vector2.Lerp(new Vector2(0.36f, 0.12f), new Vector2(0.82f, -0.3f), (k - 0.25f) / 0.75f);
        static readonly Func<float, Vector2> _down = Down;
        public override Vector2 Mouth => World.Home(To2(_body.Map(0.27f, 0.9f * _hand, 0f)));

        public override void Update(World w, float dt) {
            _time += dt;
            _gut.Update(dt);
            _wait -= dt;
            _shut -= dt;
            _bold -= dt;
            _open = Microscope.Approach(_open, _shut > 0f ? 0f : 1f, _shut > 0f ? 16f : 4f, dt);
            if (_wait < 0f) {
                _swims = !_swims;
                _wait = _swims ? Rng.Range(2.5f, 8f) : Rng.Range(3f, 9f);
                _aim = Rng.Bell() * 0.8f;
            }
            bool swims = _swims && _shut <= 0f;
            // At rest the legs still twitch in short bouts.
            float busy = swims ? 1f : 0.32f * Math.Clamp(MathF.Sin(_time * 1.9f + _seed) * 3f + MathF.Sin(_time * 0.83f) * 2f, 0f, 1f);
            _busy = Microscope.Approach(_busy, busy * _open, 5f, dt);
            _beat += dt * MathF.Tau * (0.5f + 5.2f * _busy);
            float pull = MathF.Max(MathF.Sin(_beat), 0f);
            if (swims) _speed += Direction * (1500f * (0.5f + 0.5f * _grown) * pull * dt);
            Vector2 away = w.Avoid(Position, Z, Size * 0.25f);
            if (away != Vector2.Zero) _aim = Math.Clamp(Toward(away), -1.2f, 1.2f);
            else if (_meal != null && !_meal.Gone) _aim = Math.Clamp(Toward(World.Delta(Mouth, _meal.Center)), -1.2f, 1.2f);
            _turn = Microscope.Approach(_turn, swims ? _aim : _aim * 0.06f, 2.5f, dt);
            Heading += (_turn + (swims ? MathF.Sin(_beat) * 0.35f : 0f)) * dt;
            _speed *= MathF.Exp(-3.6f * dt);
            Position += (_speed + new Vector2(0.1f, 1f) * (swims ? 0f : 3f) + w.Flow(Position, Z) * 0.25f) * dt;
            Z = Microscope.Approach(Z, MathF.Sin(_time * 0.07f + _seed) * 9f, 0.3f, dt);
            if (_speed.LengthSquared() > 100f) w.Stir(Position, Z, _speed * 0.75f, 66f * _grown);
            Vector2 mouth = Mouth;
            if (_busy > 0.1f) w.Stir(mouth, Z, World.Delta(mouth, Position) * (0.45f * _busy), 34f * _grown);

            _look -= dt;
            if (_look < 0f && _shut <= 0f) {
                _look = 0.4f;
                Energy = MathF.Min(Energy + 0.008f * w.Plankton.Eat(mouth, Z, 34f * _grown), 1.3f);
                _meal = null;
                if (Energy < 1.15f) {
                    if (w.Nearest(mouth, Z, 48f, 26f, Prey) is { } prey) prey.Captor = this;
                    _meal = w.Nearest(Position, Z, 700f, 90f, o => o is Remains { Fresh: true }) ?? w.Nearest(Position, Z, 260f, 40f, Prey);
                    if (_meal is Remains r && r.Nibble(mouth, 40f)) {
                        Energy += 0.05f;
                        FedAt = w.Time;
                    }
                }
            }
            _grown = MathF.Min(_grown + dt / 420f, 1f);
            if (_grown >= 1f && Energy > 0.75f && Rng.Chance(1f / 90f, dt) && !w.InView(Position, 250f) && w.Room<Ostracod>(5)) {
                Energy -= 0.2f;
                for (int i = 0; i < 2; i++) w.Add(new Ostracod(World.Home(Position + Rng.Disc() * 60f), Z, 0.36f) { Energy = 0.7f });
            }
            Live(w, dt, 380f);
            Shape();
        }
        protected override void Die(World w) => w.Add(new Remains(this, "Ostracod, dying", _body, _shell, 0.03f, 0.6f, 0f, Ink.Golden, Ink.Brown, 620));

        void Shape() {
            float length = Size;
            Radius = length * 0.95f;
            _body.Bend(Position, Heading, length, 0.5f * _hand);
            for (int i = 0; i < _body.N; i++) {
                float x = 2f * _body.At[i] - 1f, blunt = x < 0f ? 2.5f : 2.15f;
                _body.Width[i] = MathF.Max(0.268f * length * MathF.Pow(MathF.Max(1f - MathF.Pow(MathF.Abs(x), blunt), 0f), 0.52f) * (1f - 0.05f * x), 0.1f);
                _body.Depth[i] = Z;
            }
        }

        public override void Draw(Canvas c) {
            float u = Size / 370f, h = _hand, age = Math.Clamp((_grown - 0.36f) / 0.5f, 0f, 1f);
            Bristles(c, u);
            Limbs(c, u, -1f);
            _body.Skin(c, Kind.Ciliate, _shell, 0.028f, MathHelper.Lerp(0.3f, 0.6f, age), 40f, _seed * 0.01f, 0f);

            // What's inside: fat, then the gut with everything it ate.
            for (int i = 0; i < 13; i++) {
                float k = i / 12f, s = 0.13f + 0.74f * k, a = Rng.Hash(_seed + i);
                Ink ink = i % 3 == 0 ? _amber : Ink.Golden;
                c.Blob(_body.On(c, s, h * (0.1f * MathF.Sin(i * 2.1f + _seed) + 0.03f * MathF.Sin(_time * 0.6f + i)), 0f), (44f + 22f * a) * u, (_body.WidthAt(s) * 0.72f), _body.ForwardAt(s), ink, 1.5f, MathHelper.Lerp(0.14f, 0.5f, age), 0f, 0.6f, (i + _seed) & 63, 0.2f);
            }
            for (int i = 0; i < 16; i++) {
                float k = i / 15f, wave = 0.05f * MathF.Sin(_time * 0.5f - k * 5f);
                float s = 0.4f + 0.44f * k, t = -h * (0.24f + 0.2f * MathF.Sin(k * 3f) + 0.22f * (Rng.Hash(_seed + i * 3) - 0.5f) + wave * 0.4f);
                float r = (0.2f + 0.36f * MathF.Sin(0.35f + k * 2.5f)) * _body.WidthAt(s) * (0.85f + 0.3f * Rng.Hash(_seed + i));
                c.Bead(_body.On(c, s, t, 0f), r * 1.35f, Ink.Rust, 1f, MathHelper.Lerp(0.14f, 0.45f, age), 0f, 0.7f, i, 0.1f);
                c.Bead(_body.On(c, s + 0.012f, t, 0f), r * 0.95f, i % 4 == 3 ? Ink.Brown : Ink.Dark, 1.2f, MathHelper.Lerp(0.16f, 0.62f, age), 0f, 0.85f, i + 20, 0.35f);
            }
            for (int i = 0; i < 34; i++) {
                float s = 0.12f + 0.74f * Rng.Hash(_seed + i * 5), t = (Rng.Hash(_seed + i * 5 + 1) - 0.5f) * 1.3f, r = (1.5f + 5f * MathF.Pow(Rng.Hash(_seed + i * 5 + 2), 3f)) * u;
                if (r * c.Detail > 0.9f) c.Bead(_body.On(c, s, t, 0.3f), r, i % 3 == 0 ? _amber : Ink.Golden, 1.6f, 0.4f);
            }

            _gut.Draw(c, _body, _down, h);

            // The rims of the two halves, one a bit larger than the other.
            Span<Vector3> hem = stackalloc Vector3[26];
            for (int edge = 0; edge < 3; edge++) {
                for (int i = 0; i < hem.Length; i++) {
                    float k = i / (hem.Length - 1f), s = 0.006f + (0.984f - 0.004f * edge) * k;
                    float t = edge == 2 ? 0.96f : 0.97f - 0.03f * edge - (0.25f + 0.02f * edge) * MathF.Pow(MathF.Sin(k * MathF.PI), 0.6f);
                    hem[i] = _body.On(c, s, h * t, 0.6f);
                }
                c.Thread(hem, (edge == 0 ? 2.1f : 1.1f) * u, (edge == 0 ? 1.6f : 0.9f) * u, edge == 2 ? _shell : Ink.Brown, edge == 0 ? 1.6f : 1f, edge == 0 ? 0.7f : 0.45f);
            }
            if (c.Detail * u > 0.75f) {
                for (int i = 0; i < 90; i++) {
                    // Pores, mostly close to the edge.
                    float s = 0.03f + 0.93f * Rng.Hash(_seed + i * 9), q = Rng.Hash(_seed + i * 9 + 1), t = (i % 2 == 0 ? 1f : -1f) * (0.94f - 0.3f * q * q);
                    c.Bead(_body.On(c, s, t, 0.8f), 1.25f * u, Ink.Dark, 0.5f, 0.75f);
                }
            }
            Vector3 eye = _body.On(c, 0.15f, -0.34f * h, 0.3f);
            c.Bead(eye, 7f * u, Ink.Dark, 1.2f, 1.3f, 0f, 0.3f, 2, 0.8f);
            c.Bead(eye + new Vector3(2f * u, -1.5f * u, 1f), 2.4f * u, Ink.Rust, 1.6f, 0.4f);
            Limbs(c, u, 1f);
        }

        void Bristles(Canvas c, float u) {
            if (c.Detail * u < 0.5f) return;
            Span<Vector3> p = stackalloc Vector3[5];
            for (int i = 0; i < _hairs.Length; i++) {
                Hair b = _hairs[i];
                Vector2 f = _body.ForwardAt(b.S), n = new Vector2(-f.Y, f.X) * (_hand * b.Side);
                // The ends of the shell curve around, and the hair with them.
                float end = b.S < 0.5f ? 1f - MathF.Min(b.S / 0.2f, 1f) : -(1f - MathF.Min((1f - b.S) / 0.24f, 1f));
                Vector2 d = Vector2.Normalize(n * MathF.Sqrt(MathF.Max(1f - end * end * 0.96f, 0f)) + f * end);
                var across = new Vector2(-d.Y, d.X);
                float lean = b.Lean + 0.07f * MathF.Sin(_time * 2.3f + i) - 0.16f * b.Side * _hand, length = b.Length * Size;
                Vector3 root = _body.On(c, b.S, b.Side * _hand * 0.985f, b.Up);
                for (int j = 0; j < p.Length; j++) {
                    float k = j / (p.Length - 1f);
                    p[j] = root + new Vector3((d * k + across * (lean * k * k)) * length, 0f);
                }
                c.Thread(p, 0.85f * u, 0.22f * u, Ink.Cytoplasm, 1.35f, 0.75f);
            }
        }

        /// <summary>Each side has two antennae at the front and two legs under the belly. They fold into the shell when it shuts.</summary>
        void Limbs(Canvas c, float u, float near) {
            if (_open < 0.05f) return;
            float beat = _beat + (near > 0f ? 0f : 0.5f), swing = MathF.Sin(beat), late = MathF.Sin(beat - 0.9f), power = 0.25f + 0.75f * MathF.Min(_busy * 1.4f, 1f), v = u * _open;
            Vector2 f = _body.ForwardAt(0.14f), belly = new Vector2(-f.Y, f.X) * _hand;
            Vector2 Dir(float a) => f * MathF.Cos(a) + belly * MathF.Sin(a);
            Span<Vector3> hair = stackalloc Vector3[6], leg = stackalloc Vector3[7];

            // The first pair is a brush that points up and forward.
            Vector3 root;
            for (int i = 0; i < 7; i++) {
                root = _body.On(c, 0.03f + 0.004f * i, (-0.75f + 0.09f * i) * _hand, 0.3f * near);
                float a = -0.62f + 0.075f * (i - 3) * (1.4f + power) + 0.55f * power * late + 0.05f * near;
                for (int j = 0; j < hair.Length; j++) {
                    float k = j / (hair.Length - 1f);
                    hair[j] = root + new Vector3(Dir(a - 0.35f * k * power * swing + 0.05f * (i - 3) * k) * (k * (118f + 18f * MathF.Sin(i * 2.4f)) * v), near * k * 3f);
                }
                c.Thread(hair, 1.7f * u, 0.35f * u, Ink.Cytoplasm, 1.3f, 0.7f);
            }
            // The second pair does the rowing: three joints, claws, and a fan of bristles.
            root = _body.On(c, 0.12f, 0.72f * _hand, 0.3f * near);
            float bend = 1.15f - 0.75f * power * swing;
            leg[0] = root;
            for (int j = 1; j < leg.Length; j++) {
                float k = j / (leg.Length - 1f);
                leg[j] = leg[j - 1] + new Vector3(Dir(bend - 0.35f + 1.15f * k * (0.75f + 0.45f * late * power)) * (15.5f * v), near * 0.6f);
            }
            c.Thread(leg, 6.5f * u, 2.8f * u, _limb, 0.42f, 0.5f, 0.6f, 31f * u, true);
            for (int i = 0; i < 6; i++) {
                bool claw = i < 3;
                Vector3 at = claw ? leg[^1] : leg[^3];
                float a = bend + (claw ? 0.62f + 0.16f * i : 0.05f - 0.16f * (i - 3)) + 0.45f * late * power;
                for (int j = 0; j < hair.Length; j++) {
                    float k = j / (hair.Length - 1f);
                    hair[j] = at + new Vector3(Dir(a + (claw ? 0.5f : -0.45f * swing * power) * k) * (k * (claw ? 44f : 74f) * v), 0f);
                }
                c.Thread(hair, (claw ? 1.7f : 1f) * u, 0.3f * u, claw ? _limb : Ink.Cytoplasm, 1.4f, 0.8f);
            }
            // The legs are for walking. The last one ends in a long curved claw.
            for (int i = 0; i < 2; i++) {
                float s = 0.4f + 0.23f * i, step = MathF.Sin(beat * 0.5f + i * 2.4f + near), rest = i == 0 ? 0.62f : 1f;
                f = _body.ForwardAt(s);
                belly = new Vector2(-f.Y, f.X) * _hand;
                root = _body.On(c, s, 0.86f * _hand, 0.3f * near);
                float a = (i == 0 ? 1.7f : 1.95f) + 0.42f * step * power;
                leg[0] = root;
                for (int j = 1; j < leg.Length; j++) {
                    float k = j / (leg.Length - 1f);
                    // It goes down, then turns forward at the knee.
                    leg[j] = leg[j - 1] + new Vector3(Dir(a - 1.75f * Math.Clamp(k * 1.6f - 0.35f, 0f, 1f)) * (11.5f * rest * v), 0f);
                }
                c.Thread(leg, 4.4f * u * rest, 2f * u, _limb, 0.6f, 0.6f, 0.5f, 23f * u * rest, true);
                for (int j = 0; j < hair.Length; j++) {
                    float k = j / (hair.Length - 1f);
                    hair[j] = leg[^1] + new Vector3(Dir(a - 1.75f - 0.75f * k) * (k * 56f * rest * v), 0f);
                }
                c.Thread(hair, 1.9f * u, 0.4f * u, _limb, 1.5f, 0.8f);
            }
        }

        static Vector2 To2(Vector3 p) => new(p.X, p.Y);

        readonly Body _body = new(48);
        readonly Gut _gut = new(14f);
        readonly Hair[] _hairs = new Hair[102];
        readonly float _full, _hand;
        readonly int _seed;
        Vector2 _speed;
        float _grown, _time, _wait = 1f, _shut, _bold, _open = 1f, _busy, _beat, _aim, _turn, _look;
        bool _swims;
        Organism _meal;
        static readonly Ink _shell = new(0.88f, 0.76f, 0.4f), _amber = new(0.82f, 0.5f, 0.12f), _limb = new(0.82f, 0.76f, 0.56f);
    }
}
