using System;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>The ones that make the sea sparkle. They flash blue when something touches them or when the water around them gets stirred.</summary>
    public abstract class Dinoflagellate : Organism {
        /// <summary>How long the light takes to fade, in seconds.</summary>
        protected virtual float Fades => 0.5f;
        /// <summary>How fast the light spreads through the cell, in micrometers per second.</summary>
        protected virtual float Spreads => 900f;

        /// <summary>Starts a flash from one side of the cell. It needs a while to be able to do it again.</summary>
        protected void Kindle(World w, Vector2 from, float loud = 1f) {
            if (_age < _rest) return;
            _age = 0f;
            _rest = Rng.Range(1.6f, 4f);
            _from = from;
            w.Say(Cue.Glow, Position, Z, loud);
        }
        protected bool Lit => _age < Fades * 5f && Limp < 1f;
        /// <summary>How bright it is at a point, which is relative to the middle of the cell.</summary>
        protected float Light(Vector2 at) {
            float t = _age - Vector2.Distance(at, _from) / Spreads;
            return t < 0f ? 0f : MathF.Min(t / 0.07f, 1f) * MathF.Exp(-t / Fades) * (1f - Limp);
        }
        protected void Feel(World w, float dt) {
            _age += dt;
            _feel -= dt;
            if (_feel > 0f) return;
            _feel = Rng.Range(0.08f, 0.16f);
            if (w.Flow(Position, Z) is var v && v.LengthSquared() > 19f * 19f) Kindle(w, -Vector2.Normalize(v) * Girth, 0.7f);
        }
        public override Moment Moment(World w) => Lit ? new Moment(0.45f, "glowing") : base.Moment(w);
        public override void Tapped(World w) => Kindle(w, Vector2.Zero);
        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            if (t.Depth > 1f) Kindle(w, -t.Normal * Girth);
        }

        float _age = 100f, _rest = 2f, _feel;
        Vector2 _from;
        protected static readonly Vector3 Blue = new(0.03f, 0.36f, 1f), Core = new(0.2f, 0.75f, 1f);
        /// <summary>Glass armor, and the plastids that show through it.</summary>
        protected static readonly Ink Armor = new(0.74f, 0.76f, 0.7f), Gold = new(0.8f, 0.55f, 0.08f), Moss = new(0.72f, 0.6f, 0.08f);
    }

    /// <summary>A small brown one in angular armor. It swims in a corkscrew, and everyone else eats it.</summary>
    public sealed class Lingulodinium : Dinoflagellate {
        public Lingulodinium(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _size = _full = Rng.Range(13f, 18f);
            _seed = Rng.Int(9999);
            _roll = Rng.Angle();
            _speed = Rng.Range(26f, 46f);
            Radius = 80f;
        }
        public override string Name => "Lingulodinium";
        public override float GoodView => 130f;
        public override float Weight => 0.4f;
        public override float Sunny => 1.4f;
        public override float Girth => _size;
        public override float Meat => 0.11f;
        public override float Bite => _size * 0.55f;
        public override Ink Tint => Ink.Golden;
        public override void Outline(Contacts c) => c.Add(Position, _size, Z, _size);

        public override void Update(World w, float dt) {
            Feel(w, dt);
            _size = MathF.Min(_size + dt * 0.05f, _full);
            if (_size >= _full * 0.98f && Rng.Chance(1f / 80f, dt) && w.Room<Lingulodinium>(62) && !w.InView(Position, 40f)) {
                _size *= 0.78f;
                var side = new Vector2(-Direction.Y, Direction.X) * _size;
                Position += side;
                w.Add(new Lingulodinium(World.Home(Position - side * 2f), Z) { _size = _size, Heading = Heading + 0.5f });
            }
            _timer -= dt;
            if (_timer < 0f) {
                _timer = Rng.Range(1f, 5f);
                _turn = Rng.Bell() * 0.9f;
            }
            _roll += dt * 2.6f;
            // The path winds around its own direction.
            Heading += (_turn + MathF.Cos(_roll) * 0.9f) * dt;
            Position += (Direction * _speed + w.Flow(Position, Z) * 0.7f) * dt;
            Z = Math.Clamp(Z + MathF.Sin(_roll) * 5f * dt + MathF.Sin(w.Time * 0.05f + _seed) * dt, -World.Depth, World.Depth);
        }
        public override void Draw(Canvas c) {
            Vector3 at = c.At(Position, Z);
            Vector2 f = Direction, side = new(-f.Y, f.X);
            float r = _size, near = MathF.Sin(_roll), over = MathF.Cos(_roll);
            c.Blob(at, r, r * 0.93f, f, Armor, 2.6f, 0.4f, 0.3f);
            c.Blob(at, r * 0.86f, r * 0.8f, f, Gold, 1.4f, 0.55f, 0.15f, 0.7f, _seed & 63);
            // The half in front of the groove is a little pointed.
            c.Blob(at + new Vector3(f * r * 0.42f, 0f), r * 0.62f, r * 0.6f, f, Armor, 0.9f, 0.14f);
            if (Lit) {
                for (int i = 0; i < 5; i++) {
                    Vector2 p = Out(Rng.Hash(_seed + i) * MathHelper.TwoPi) * (r * 0.6f);
                    c.Glow(at + new Vector3(p, 0f), r * 0.35f, Core, 0.9f * Light(p));
                }
                c.Glow(at, r * 1.9f, Blue, 1.2f * Light(Vector2.Zero));
            }
            if (c.Detail < 0.9f) return;
            for (int i = 0; i < 16; i++) {
                float a = Rng.Hash(_seed + i * 3) * MathHelper.TwoPi, q = MathF.Sqrt(Rng.Hash(_seed + i * 3 + 1)) * 0.72f;
                float t = q * MathF.Sin(a) * over + MathF.Sqrt(1f - q * q) * 0.6f * near * MathF.Cos(a);
                c.Bead(at + new Vector3((f * (q * MathF.Cos(a)) + side * t) * r, 0f), r * (0.1f + 0.09f * Rng.Hash(_seed + i)), i % 4 == 0 ? Ink.Rust : Gold, 0.7f, 0.6f);
            }
            c.Blob(at - new Vector3(f * r * 0.35f, 0f) + new Vector3(side * r * 0.2f * near, 0f), r * 0.3f, r * 0.42f, f, Ink.Cytoplasm, 1.2f, 0.12f);
            Span<Vector3> line = stackalloc Vector3[9];
            for (int edge = -1; edge <= 1; edge += 2) {
                for (int i = 0; i < line.Length; i++) {
                    float t = i / 4f - 1f, up = MathF.Sqrt(MathF.Max(1f - t * t, 0f));
                    line[i] = at + new Vector3(f * (r * (0.07f * edge - 0.02f + 0.16f * up * near + 0.05f * t * over)) + side * (t * r * 0.88f), up * 2f);
                }
                c.Thread(line, 0.42f, 0.42f, Ink.Brown, 0.9f, 0.8f);
            }
            if (Limp < 1f) Tail(c, at - new Vector3(f * r * 0.7f, 0f), -f, side, r * 2.6f * (1f - Limp), _roll * 7f);
        }
        /// <summary>A whip that trails behind and beats in waves.</summary>
        internal static void Tail(Canvas c, Vector3 root, Vector2 d, Vector2 side, float length, float phase) {
            Span<Vector3> p = stackalloc Vector3[22];
            for (int i = 0; i < p.Length; i++) {
                float k = i / (p.Length - 1f);
                p[i] = root + new Vector3(d * (k * length) + side * (MathF.Sin(k * 9f - phase) * length * 0.07f * MathF.Min(k * 3f, 1f)), 0f);
            }
            c.Thread(p, 0.26f, 0.14f, Ink.Cytoplasm, 1.7f, 1.3f);
        }
        static Vector2 Out(float a) => new(MathF.Cos(a), MathF.Sin(a));

        readonly float _full, _speed;
        readonly int _seed;
        float _size, _roll, _timer, _turn;
    }

    /// <summary>Armor drawn out into long horns, which keep it from sinking and make it hard to swallow.</summary>
    public sealed class Ceratium : Dinoflagellate {
        public Ceratium(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _length = Rng.Range(170f, 230f);
            _seed = Rng.Int(9999);
            _roll = Rng.Angle();
            _hand = Rng.Next() < 0.5f ? -1f : 1f;
            _third = Rng.Next() < 0.6f ? Rng.Range(0.5f, 1f) : 0f;
            _speed = Rng.Range(22f, 38f);
            _bend = Rng.Range(-0.25f, 0.25f);
            _body.Flatness = 0.4f;
            Radius = _length * 0.95f;
            for (int i = 0; i < _plastids.Length; i++) {
                float s = 0.525f + Rng.Bell() * 0.12f;
                _plastids[i] = new Vector4(s, Rng.Range(-0.88f, 0.88f), Rng.Range(-0.8f, 0.8f), Rng.Range(0.009f, 0.019f));
            }
            Shape();
        }
        public override string Name => "Ceratium";
        public override float GoodView => _length * 1.3f;
        public override float Weight => 1.4f;
        public override float Sunny => 0.6f;
        public override float Girth => _length * 0.13f;
        public override float Bite => 9f;
        public override Ink Tint => Gold;
        protected override float Fades => 0.4f;
        public override void Outline(Contacts c) => c.Add(_body);

        public override void Update(World w, float dt) {
            Feel(w, dt);
            if (Rng.Chance(1f / 200f, dt) && !w.InView(Position, 150f) && w.Room<Ceratium>(26)) w.Add(new Ceratium(World.Home(Position + Rng.Disc() * 60f), Z));
            _timer -= dt;
            if (_timer < 0f) {
                _timer = Rng.Range(2f, 8f);
                _turn = Rng.Bell() * 0.35f;
            }
            _roll += dt * 0.75f * _hand;
            Heading += (_turn + MathF.Sin(_roll) * 0.1f) * dt;
            Vector2 away = w.Avoid(Position, Z, 30f);
            if (away != Vector2.Zero) Heading += Math.Clamp(Toward(away), -0.6f, 0.6f) * dt;
            Position += (Direction * _speed + w.Flow(Position, Z) * 0.6f) * dt;
            Z = Microscope.Approach(Z, MathF.Sin(w.Time * 0.04f + _seed) * 24f, 0.15f, dt);
            Shape();
        }
        public override void Carried() => Shape();

        void Shape() {
            _body.Bend(Position, Heading, _length, _bend);
            // The body is flat, so it gets narrow when it turns its edge to the light.
            float turn = MathF.Cos(_roll), wide = MathF.Sqrt(0.4f + 0.6f * turn * turn) * _length;
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i];
                float belly = Step(0.3f, 0.555f, s) * (1f - Step(0.565f, 0.75f, s));
                float horn = (0.011f + 0.02f * s * MathF.Max(1f - s * 0.9f, 0f)) * Math.Min(1f, s * 30f) * MathF.Min((1f - s) * 24f, 1f);
                _body.Width[i] = MathF.Max(horn * _length + 0.125f * belly * wide, 0.12f);
                _body.Depth[i] = Z + (0.5f - s) * 7f * MathF.Sin(_roll * 0.5f + _seed);
            }
        }
        static float Step(float a, float b, float x) {
            x = Math.Clamp((x - a) / (b - a), 0f, 1f);
            return x * x * (3f - 2f * x);
        }

        public override void Draw(Canvas c) {
            float turn = MathF.Cos(_roll), near = MathF.Sin(_roll), u = _length / 200f;
            _body.Skin(c, Kind.Ciliate, Armor, 0.16f, 0.42f, 17f, _roll, 0.9f);
            Horn(c, _left, -1f, turn, 74f * u, 0.36f, 7.5f * u);
            if (_third > 0f) Horn(c, _right, 1f, turn, (30f + 26f * _third) * u, 0.5f, 6f * u);

            for (int i = 0; i < _plastids.Length; i++) {
                Vector4 p = _plastids[i];
                float t = p.Y * turn - p.Z * near * 0.7f, up = p.Z * turn + p.Y * near;
                // A window next to the groove, where the whips come out.
                float dx = (p.X - 0.605f) * 9f, dt = t - 0.3f * turn;
                if (up > -0.2f && dx * dx + dt * dt < 0.07f) continue;
                float r = p.W * _length;
                c.Bead(_body.Within(c, p.X, t, up, ref r), r, i % 9 == 0 ? Ink.Rust : i % 3 == 0 ? Gold : Moss, 0.75f, 0.42f, 0f, 0.4f, i & 63, 0.8f);
            }
            c.Blob(_body.On(c, 0.53f, 0.05f, 0f), 17f * u, _body.WidthAt(0.53f) * 0.8f, _body.ForwardAt(0.53f), Moss, 1.2f, 0.3f, 0f, 0.8f, _seed & 63, 0.3f);

            if (Lit) {
                for (int i = 0; i < 18; i++) {
                    float s = 0.08f + 0.87f * Rng.Hash(_seed + i);
                    Vector3 p = _body.On(c, s, (Rng.Hash(_seed + i * 7) - 0.5f) * 1.4f, 0f);
                    float light = Light(Rel(c, p));
                    c.Glow(p, (2f + 3f * Rng.Hash(i + 5)) * u, Core, 0.8f * light);
                    if (i % 4 == 0) c.Glow(p, 17f * u, Blue, 0.4f * light);
                }
                c.Glow(_body.On(c, 0.53f, 0f, 0f), 34f * u, Blue, 0.95f * Light(Vector2.Zero));
            }
            if (c.Detail < 0.8f) return;
            Span<Vector3> line = stackalloc Vector3[11];
            for (int edge = -1; edge <= 1; edge += 2) {
                for (int i = 0; i < line.Length; i++) {
                    float t = i / 5f - 1f, over = MathF.Sqrt(MathF.Max(1f - t * t, 0f));
                    line[i] = _body.On(c, 0.558f + 0.011f * edge + 0.03f * over * near, t * 0.97f, over * 0.8f);
                }
                c.Thread(line, 0.55f * u, 0.55f * u, Ink.Brown, 1f, 0.55f);
            }
            Vector2 back = -_body.ForwardAt(0.62f);
            Lingulodinium.Tail(c, _body.On(c, 0.6f, 0.25f * turn, 0.5f), Vector2.Normalize(back + _body.Side[_body.N / 2] * 0.35f * turn), new Vector2(-back.Y, back.X), 120f * u, _roll * 14f * _hand);
        }
        Vector2 Rel(Canvas c, Vector3 p) {
            Vector3 o = c.At(Position, Z);
            return new Vector2(p.X - o.X, p.Y - o.Y);
        }
        /// <summary>The horns at the back grow out of the armor and curve toward the tail.</summary>
        void Horn(Canvas c, Body horn, float side, float turn, float length, float lean, float width) {
            float a = lean * side * turn;
            Vector2 back = -_body.ForwardAt(0.64f);
            Vector3 root = _body.Map(0.585f, side * turn * 0.42f, 0.2f * side);
            horn.Bend(Vector2.Zero, MathF.Atan2(back.Y, back.X) - a, length, a * 0.8f);
            horn.Anchor(new Vector2(root.X, root.Y));
            for (int i = 0; i < horn.N; i++) {
                float k = 1f - horn.At[i], open = MathF.Min(k / 0.34f, 1f), tip = MathF.Min((1f - k) * 14f, 1f);
                horn.Width[i] = MathF.Max(width * (1f - 0.8f * k) * MathF.Sqrt(open * (2f - open)) * MathF.Sqrt(tip * (2f - tip)), 0.08f);
                horn.Depth[i] = root.Z + side * k * 4f;
            }
            horn.Skin(c, Kind.Ciliate, Armor, 0.16f, 0.36f, 13f, _roll + side, 0.9f);
            for (int i = 0; i < 9; i++) {
                float r = width * (0.24f + 0.16f * Rng.Hash(_seed + i));
                c.Bead(horn.Within(c, 0.92f - 0.42f * Rng.Hash(_seed + i * 3), Rng.Hash(_seed + i * 5) * 1.6f - 0.8f, 0f, ref r), r, i % 2 == 0 ? Gold : Moss, 0.6f, 0.4f, 0f, 0.3f, i, 0.8f);
            }
        }

        readonly Body _body = new(46), _left = new(20), _right = new(20);
        readonly Vector4[] _plastids = new Vector4[150];
        readonly float _length, _hand, _third, _speed, _bend;
        readonly int _seed;
        float _roll, _timer, _turn;
    }

    /// <summary>A crescent that only drifts. The living part is the round thing in the middle, with rays of plastids around its nucleus.</summary>
    public sealed class Pyrocystis : Dinoflagellate {
        public Pyrocystis(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _size = Rng.Range(56f, 76f);
            _seed = Rng.Int(9999);
            _spin = Rng.Range(-0.04f, 0.04f);
            _lean = Rng.Range(-0.25f, 0.25f);
            Radius = _size * 1.2f + 8f;
        }
        public override string Name => "Pyrocystis lunula";
        public override float GoodView => _size * 2.7f;
        public override float Weight => 1.6f;
        public override float Girth => _size * 0.35f;
        protected override float Fades => 0.75f;
        protected override float Spreads => 260f;
        public override void Outline(Contacts c) {
            Vector2 f = Direction, up = new(-f.Y, f.X);
            for (int i = -2; i <= 2; i++) c.Add(Position + f * (i * 0.36f * _size) + up * ((0.02f + 0.04f * i * i) * _size), _size * (0.33f - 0.05f * i * i), Z, _size * 0.25f);
        }
        public override void Update(World w, float dt) {
            Feel(w, dt);
            _time += dt;
            Heading += _spin * dt;
            Position += w.Flow(Position, Z) * dt * 0.6f;
            Z = Math.Clamp(Z + MathF.Sin(w.Time * 0.03f + _seed) * 0.6f * dt, -World.Depth, World.Depth);
        }
        /// <summary>The outside of the wall for -1 to 1 along the crescent, on its round or its hollow side.</summary>
        Vector2 Wall(float k, bool round) {
            float a = k * MathHelper.PiOver2, x = MathF.Sin(a), dip = MathF.Max(MathF.Cos(a), 0f);
            return new Vector2(x * (1f + 0.05f * _lean), round ? 0.26f - 0.74f * MathF.Pow(dip, 0.85f) : 0.26f - 0.24f * dip * dip + _lean * 0.3f * x * dip) * _size;
        }
        public override void Draw(Canvas c) {
            Vector3 at = c.At(Position, Z);
            Vector2 f = Direction, up = new(-f.Y, f.X);
            Vector3 Put(Vector2 p, float z = 0f) => at + new Vector3(f * p.X + up * p.Y, z);
            Span<Vector3> line = stackalloc Vector3[45];
            for (int side = 0; side < 2; side++) {
                for (int i = 0; i < line.Length; i++) line[i] = Put(Wall(i / 22f - 1f, side == 0));
                c.Thread(line, 0.55f, 0.55f, Armor, 1.7f, 0.9f);
            }

            var middle = new Vector2(0.06f * _size * _lean, -0.13f * _size);
            float r = _size * 0.335f;
            Vector3 cell = Put(middle);
            c.Bead(cell, r, Ink.Cytoplasm, 1.5f, 0.12f, 1f);
            Span<Vector3> ray = stackalloc Vector3[3];
            for (int i = 0; i < 26; i++) {
                float a = i * MathHelper.TwoPi / 26f + (Rng.Hash(_seed + i) - 0.5f) * 0.2f, bend = a + 0.12f * MathF.Sin(_time * 0.3f + i);
                for (int j = 0; j < 3; j++) ray[j] = cell + new Vector3(new Vector2(MathF.Cos(j == 1 ? bend : a), MathF.Sin(j == 1 ? bend : a)) * (r * (0.5f + 0.24f * j)), 0f);
                c.Thread(ray, 0.4f, 0.18f, Ink.Cytoplasm, 0.9f, 0.7f);
            }
            int n = c.Detail < 1f ? 60 : 130;
            for (int i = 0; i < n; i++) {
                // The plastids slide in and out along the rays.
                float a = Rng.Hash(_seed + i * 3) * MathHelper.TwoPi, q = Rng.Hash(_seed + i * 3 + 1);
                float reach = 0.18f + 0.44f * MathF.Sqrt(q) * (1f + 0.1f * MathF.Sin(_time * 0.4f + i)) + (i % 9 == 0 ? 0.2f * q : 0f);
                c.Blob(cell + new Vector3(new Vector2(MathF.Cos(a), MathF.Sin(a)) * (reach * r), (Rng.Hash(i) - 0.5f) * 6f), r * 0.075f, r * 0.042f, new Vector2(MathF.Cos(a), MathF.Sin(a)), i % 5 == 0 ? Ink.Cytoplasm : i % 3 == 1 ? Gold : Moss, 0.9f, 0.7f);
            }
            c.Bead(cell, r * 0.42f, Ink.Rust, 1.6f, 1f, 0f, 0.8f, _seed & 63, 0.35f);

            if (!Lit) return;
            for (int i = 0; i < 40; i++) {
                float a = Rng.Hash(_seed + i * 5) * MathHelper.TwoPi, q = MathF.Sqrt(Rng.Hash(_seed + i * 5 + 1));
                Vector2 p = middle + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (q * r);
                if (i % 3 == 0) p = Vector2.Lerp(Wall(Rng.Hash(i + _seed) * 1.7f - 0.85f, true), Wall(Rng.Hash(i + _seed) * 1.7f - 0.85f, false), 0.2f + 0.6f * q);
                c.Glow(Put(p), _size * (0.035f + 0.04f * Rng.Hash(i + 3)), Core, 0.75f * Light(f * p.X + up * p.Y));
            }
            c.Glow(cell, _size * 0.62f, Blue, 1.1f * Light(Vector2.Zero));
            for (int side = -1; side <= 1; side += 2) c.Glow(Put(new Vector2(side * 0.55f, 0f) * _size), _size * 0.35f, Blue, 0.5f * Light(f * (side * 0.55f * _size)));
        }

        readonly float _size, _spin, _lean;
        readonly int _seed;
        float _time;
    }

    /// <summary>
    /// A bag of water with one living knot in it, big enough to see without a microscope. It can't swim. A sticky tentacle sweeps back
    /// and forth, and brings what it catches to the mouth next to the knot.
    /// </summary>
    public sealed class Noctiluca : Dinoflagellate {
        public Noctiluca(Vector2 position, float z, float grown = 1f) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _full = Rng.Range(135f, 185f);
            _size = _full * grown;
            _seed = Rng.Int(999);
            _swing = Rng.Angle();
            _spin = Rng.Range(-0.02f, 0.02f);
            Radius = _full * 2f;
            for (int i = 0; i < _strands.Length; i++) {
                float a = MathHelper.Pi + (i - (_strands.Length - 1) * 0.5f) * 0.42f + Rng.Range(-0.13f, 0.13f);
                _strands[i] = new Strand { Angle = a, Bend = Rng.Range(-0.3f, 0.3f), Reach = Rng.Range(0.6f, 0.93f), Width = Rng.Range(0.8f, 2.2f), Fork = Rng.Range(0.3f, 0.6f) };
            }
            Sweep();
        }
        struct Strand {
            public float Angle, Bend, Reach, Width, Fork;
        }

        public override string Name => "Noctiluca scintillans";
        public override float GoodView => _size * 3.1f;
        public override float Weight => 30f;
        public override float Girth => _size;
        protected override float Fades => 0.55f;
        protected override float Spreads => 700f;
        public override void Outline(Contacts c) => c.Add(Position, _size * 0.93f, Z, _size * 0.2f);
        public override Moment Moment(World w) => _held != null ? new Moment(0.7f, "feeding") : Lit ? new Moment(0.45f, "glowing") : base.Moment(w);

        static bool Prey(Organism o) => o is Lingulodinium or Diatom { Long: false, Empty: false };
        public override bool Eats(Organism o) => Prey(o);
        public override float Grip => 6f;
        /// <summary>The knot, relative to the middle. The mouth is right in front of it.</summary>
        Vector2 Knot => Direction * (_size * 0.5f);
        public override Vector2 Mouth => World.Home(Position + Direction * (_size * 0.66f));

        public override void Update(World w, float dt) {
            Feel(w, dt);
            _time += dt;
            _gut.Update(dt);
            Live(w, dt, 640f);
            _size = MathF.Min(_size + dt * 0.25f, _full);
            if (_held != null && (_held.Gone || _held.Captor != this)) _held = null;
            _curl = Microscope.Approach(_curl, _held != null ? 1f : 0f, _held != null ? 0.9f : 1.6f, dt);
            _swing += dt * (_held != null ? 0.4f : 1.36f);
            Heading += (_spin + MathF.Sin(_time * 0.11f + _seed) * 0.03f) * dt;
            Position += w.Flow(Position, Z) * (0.45f * dt);
            Z = Microscope.Approach(Z, MathF.Sin(_time * 0.05f + _seed) * 10f, 0.1f, dt);
            Sweep();
            if (_held == null && Energy < 1.35f) {
                _look -= dt;
                if (_look < 0f) {
                    _look = 0.06f;
                    // Anything that touches the outer half sticks to it.
                    Vector2 middle = World.Home(Position + _arm[11]);
                    if (w.Nearest(middle, Z, _size * 0.55f, 26f, Prey) is { } o) {
                        Vector2 d = World.Delta(Position, o.Position);
                        for (int i = 7; i < _arm.Length; i++) {
                            if (Vector2.DistanceSquared(d, _arm[i]) > 15f * 15f) continue;
                            o.Captor = this;
                            o.Caught = 0f;
                            _held = o;
                            _at = i;
                            w.Say(Cue.Twitch, o.Position, o.Z, 0.8f);
                            break;
                        }
                    }
                }
            }
            if (Energy > 1.05f && _size >= _full && !w.InView(Position, 400f) && Rng.Chance(1f / 30f, dt) && w.Room<Noctiluca>(9)) {
                Energy *= 0.5f;
                w.Add(new Noctiluca(World.Home(Position + Rng.Disc() * _size), Z, 0.6f) { Energy = Energy });
            }
        }
        internal override bool Take(World w, Organism prey, float dt) {
            prey.Caught += dt;
            // It stays glued to the tentacle, then the mouth opens and it slides in.
            float k = Math.Clamp((prey.Caught - 3.4f) / 2.6f, 0f, 1f);
            k = k * k * (3f - 2f * k);
            Vector2 to = Vector2.Lerp(_arm[_at], Knot, k);
            prey.Position = World.Home(prey.Position + World.Delta(prey.Position, World.Home(Position + to)) * (1f - MathF.Exp(-9f * dt)));
            prey.Z = Microscope.Approach(prey.Z, Z + 6f, 3f, dt);
            prey.Carried();
            if (prey.Caught < Grip) return false;
            w.Say(Cue.Gulp, Mouth, Z, 1f);
            return true;
        }
        public override void Digest(Organism prey) {
            base.Digest(prey);
            _held = null;
            _gut.Add(prey, prey.Bite * 1.35f, Rng.Range(0.12f, 0.35f), Rng.Range(-0.9f, 0.9f), 5f);
        }
        protected override void Die(World w) {
            var bag = new Body(40) { Flatness = 0.2f };
            bag.Bend(Position, Heading, _size * 1.86f, 0f);
            for (int i = 0; i < bag.N; i++) {
                float x = bag.At[i] * 2f - 1f;
                bag.Width[i] = MathF.Max(MathF.Sqrt(MathF.Max(1f - x * x, 0f)) * _size * 0.93f, 0.1f);
                bag.Depth[i] = Z;
            }
            w.Add(new Remains(this, "Noctiluca scintillans, dying", bag, _skin, 0.01f, 0.2f, 0f, Ink.Cytoplasm, Ink.Golden, 420));
        }

        /// <summary>Lays the tentacle down, relative to the middle.</summary>
        void Sweep() {
            float swing = MathF.Sin(_swing), length = _size * 0.95f / (_arm.Length - 1);
            Vector2 p = Direction * (_size * 0.7f);
            // The tip follows late, so it bends like an oar that's pulled through water.
            float late = MathF.Sin(_swing - 1.25f);
            for (int i = 0; i < _arm.Length; i++) {
                _arm[i] = p;
                float k = i / (_arm.Length - 1f);
                float a = Heading + MathHelper.Lerp(MathHelper.Lerp(swing * 0.75f, late * 1.35f, k), 0.3f + 4.3f * k * k, _curl) + 0.16f * MathF.Sin(k * 7f - _swing * 2f);
                p += new Vector2(MathF.Cos(a), MathF.Sin(a)) * length;
            }
        }

        public override void Draw(Canvas c) {
            Vector3 at = c.At(Position, Z);
            Vector2 f = Direction, side = new(-f.Y, f.X);
            float u = _size / 160f;
            Vector3 Put(Vector2 p, float z = 0f) => at + new Vector3(f * p.X + side * p.Y, z);
            c.Plate(Kind.Bladder, at, _size, f, _skin, new Vector4(1f, 1f, 0.5f, _seed));

            // The groove runs from the edge to the knot.
            Span<Vector3> line = stackalloc Vector3[12];
            for (int edge = 0; edge < 2; edge++) {
                for (int i = 0; i < line.Length; i++) {
                    float k = i / (line.Length - 1f);
                    line[i] = Put(new Vector2(0.845f - 0.31f * k - 0.05f * edge * MathF.Sin(k * 3.1f), (0.33f - 0.12f * edge) * (1f - k) * (1f - k * 0.4f) * (edge == 0 ? 1f : -1f)) * _size, 3f);
                }
                c.Thread(line, 1.1f * u, 1.7f * u, Ink.Brown, 1.6f, 0.6f, 0.3f);
            }

            Vector2 knot = new(0.5f * _size, 0f);
            Span<Vector3> vein = stackalloc Vector3[10], twig = stackalloc Vector3[6];
            for (int i = 0; i < _strands.Length; i++) {
                Strand s = _strands[i];
                float reach = Reach(knot, s.Angle) * s.Reach, sway = 0.05f * MathF.Sin(_time * 0.35f + i * 2f);
                Vector2 Along(float k, float extra) {
                    float a = s.Angle + (s.Bend + extra) * k * k + sway * k;
                    return knot + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (reach * k);
                }
                for (int j = 0; j < vein.Length; j++) vein[j] = Put(Along(j / 9f, 0f), 2f);
                c.Thread(vein, s.Width * 1.9f * u, 0.4f * u, _knot, 0.5f, 0.5f, 0.8f);
                for (int b = 0; b < 2; b++) {
                    float way = b == 0 ? 0.42f : -0.36f, from = s.Fork + b * 0.17f;
                    for (int j = 0; j < twig.Length; j++) {
                        float k = from + (1f - from) * j / 5f;
                        twig[j] = Put(Along(k, way * (k - from) / (k * k)), 2f);
                    }
                    c.Thread(twig, s.Width * 0.75f * u, 0.3f * u, _knot, 0.6f, 0.5f, 0.6f);
                }
                if (c.Detail < 0.7f) continue;
                for (int j = 0; j < 5; j++) {
                    // Grains travel out along the strands and back.
                    float k = MathF.Abs((Rng.Hash(_seed + i * 9 + j) * 2f + _time * (0.02f + 0.02f * Rng.Hash(i + j * 5))) % 2f - 1f);
                    c.Bead(Put(Along(0.08f + 0.9f * k, 0f), 3f), (0.9f + 1.3f * Rng.Hash(i * 5 + j)) * u, j % 2 == 0 ? Ink.Golden : _knot, 1f, 0.8f);
                }
            }
            for (int i = 0; i < 60; i++) {
                float a = Rng.Hash(_seed + i * 7) * MathHelper.TwoPi, r = MathF.Sqrt(Rng.Hash(_seed + i * 7 + 1)) * 0.86f, size = (0.7f + 1.7f * MathF.Pow(Rng.Hash(_seed + i * 7 + 2), 3f)) * u;
                if (size * c.Detail < 0.7f) continue;
                c.Bead(Put(new Vector2(MathF.Cos(a), MathF.Sin(a)) * (r * _size), (Rng.Hash(i) - 0.5f) * 18f), size, i % 5 == 0 ? Ink.Rust : _knot, 1f, 0.7f, i % 4 == 0 ? 0.8f : 0f);
            }

            for (int i = 0; i < 9; i++) {
                float a = i * 2.4f + _seed, r = 0.045f * MathF.Sqrt(i) * _size;
                Vector2 p = knot + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
                c.Bead(Put(p), (17f - i * 0.8f) * u, i % 3 == 1 ? Ink.Brown : _knot, 1.6f, i < 5 ? 1.05f : 0.55f, 0f, 0.8f, i, 0.4f);
            }
            c.Bead(Put(knot + new Vector2(4f, 3f) * u, 2f), 11f * u, Ink.Dark, 1.4f, 0.8f, 0f, 0.6f, 3, 0.4f);
            for (int i = 0; i < _gut.Count; i++) {
                if (!_gut.Get(i, 0.5f, out float s, out float t, out float r)) continue;
                float a = MathHelper.Pi + t * 1.3f;
                _gut.Draw(c, i, Put(knot + new Vector2(MathF.Cos(a), MathF.Sin(a)) * ((0.14f + s) * _size), 2f), f);
            }

            Span<Vector3> arm = stackalloc Vector3[_arm.Length];
            for (int i = 0; i < arm.Length; i++) arm[i] = at + new Vector3(_arm[i], 7f + i * 0.2f);
            c.Thread(arm, 3.6f * u, 1.5f * u, _knot, 0.45f, 0.75f, 0.5f, 2.6f * u, true);

            if (!Lit) return;
            for (int i = 0; i < 150; i++) {
                float a = Rng.Hash(_seed + i * 11) * MathHelper.TwoPi, r = MathF.Pow(Rng.Hash(_seed + i * 11 + 1), 0.42f) * 0.93f;
                Vector2 p = new Vector2(MathF.Cos(a), MathF.Sin(a)) * (r * _size);
                float light = Light(p), h = Rng.Hash(_seed + i * 11 + 2);
                if (light < 0.01f) continue;
                c.Glow(at + new Vector3(p, 0f), (1.6f + 3.2f * h * h) * u, Core, (0.35f + 0.7f * h) * light);
                if (i % 6 == 0) c.Glow(at + new Vector3(p, 0f), 42f * u, Blue, 0.5f * light);
            }
        }
        /// <summary>How far the wall is from a point inside, in a direction.</summary>
        float Reach(Vector2 from, float angle) {
            var d = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            float b = Vector2.Dot(from, d), r = _size * 0.93f;
            return -b + MathF.Sqrt(MathF.Max(b * b + r * r - from.LengthSquared(), 0f));
        }

        readonly Vector2[] _arm = new Vector2[18];
        readonly Strand[] _strands = new Strand[11];
        readonly Gut _gut = new();
        readonly float _full, _spin;
        readonly int _seed;
        Organism _held;
        int _at;
        float _size, _time, _swing, _curl, _look;
        static readonly Ink _skin = new(0.8f, 0.76f, 0.62f), _knot = new(0.58f, 0.46f, 0.27f);
    }
}
