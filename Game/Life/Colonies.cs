using System;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A few cells that swim together. `Gonium` is a flat plate and `Eudorina` a ball, both green. When they're ripe, every cell
    /// turns into a small colony, and the old one falls apart. `Synura` is a golden bunch of cells that hold on by their tails.
    /// </summary>
    public sealed class Colony : Organism {
        public enum Kin { Gonium, Eudorina, Synura }

        /// <param name="grown">1 for a full size colony, less for one that was just released.</param>
        public Colony(Kin kind, Vector2 position, float z, float grown = 1f) {
            Kind = kind;
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _grown = grown;
            _ripe = grown < 1f ? 0f : Rng.Next() * 0.95f;
            _full = kind switch { Kin.Gonium => Rng.Range(30f, 38f), Kin.Eudorina => Rng.Range(36f, 48f), _ => Rng.Range(24f, 34f) };
            _seed = Rng.Next() * 20f;
            _spin = Rng.Next() < 0.5f ? -1f : 1f;
            _turn = Rng.Angle();
            _tip = Rng.Angle();
            _deep = MathF.Asin(Math.Clamp(z / 16f, -1f, 1f)) - _seed;
            _cells = new Vector3[kind switch { Kin.Gonium => 16, Kin.Eudorina => 32, _ => 26 + Rng.Int(14) }];
            for (int i = 0; i < _cells.Length; i++) _cells[i] = Seat(i) + new Vector3(Rng.Bell(), Rng.Bell(), Rng.Bell()) * 0.025f;
        }

        public readonly Kin Kind;
        public override string Name => _open > 0f ? null : Kind.ToString();
        public override string Label => _open > 0f ? $"{Kind}, empty" : Name;
        float Size => _full * _grown;
        public override float GoodView => MathF.Max(Size * 4.2f, 60f);
        public override float Weight => _open > 0f ? 0f : 2f * _grown * _grown;
        public override float Girth => Size;
        public override float Sunny => 0.8f;
        public override void Outline(Contacts c) => c.Add(Position, Size * 0.95f, Z, Size * (Kind == Kin.Gonium ? 0.4f : 0.6f));
        public override Moment Moment(World w) => _ripe > 0.97f && _open <= 0f ? new Moment(0.8f, "releasing young colonies") : default;

        /// <summary>Where a cell sits, from -1 to 1.</summary>
        Vector3 Seat(int i) {
            if (Kind == Kin.Gonium) {
                // Four in the middle, and three along each side.
                float a = i < 4 ? (i + 0.5f) * MathHelper.PiOver2 : (i - 4 + 0.5f) * MathHelper.TwoPi / 12f, r = i < 4 ? 0.32f : 0.82f;
                return new Vector3(MathF.Cos(a) * r, MathF.Sin(a) * r, i < 4 ? 0.08f : -0.04f);
            }
            if (Kind == Kin.Eudorina) {
                // Rings of 4, 8, 8, 8, and 4 from the front to the back.
                (int Ring, int First, int Count) = i switch { < 4 => (0, 0, 4), < 12 => (1, 4, 8), < 20 => (2, 12, 8), < 28 => (3, 20, 8), _ => (4, 28, 4) };
                float x = (Ring - 2) * 0.4f, r = MathF.Sqrt(1f - x * x) * 0.8f, a = (i - First + 0.5f * (Ring % 2)) * MathHelper.TwoPi / Count;
                return new Vector3(x * 1.02f, MathF.Cos(a) * r, MathF.Sin(a) * r);
            }
            float y = 1f - 2f * (i + 0.5f) / _cells.Length, w = MathF.Sqrt(1f - y * y), b = i * 2.39996f;
            return new Vector3(MathF.Cos(b) * w, y, MathF.Sin(b) * w);
        }

        public override void Update(World w, float dt) {
            _time += dt;
            if (_open > 0f) {
                _open += dt;
                Melted = MathF.Min(_open / 14f, 1f);
                Gone = Melted >= 1f;
                Position += w.Flow(Position, Z) * (0.4f * dt);
                return;
            }
            bool splits = Kind != Kin.Synura;
            if (_grown < 1f) _grown = MathF.Min(_grown + dt / 260f, 1f);
            else if (splits) _ripe += dt / 420f;
            Radius = Size * 1.5f + 18f;
            int most = Kind == Kin.Gonium ? 7 : 9;
            if (_ripe >= 1f) Release(w);
            else if (_grown < 0.9f && !w.InView(Position, 200f) && Rng.Chance(0.04f, dt) && w.Count<Colony>(o => o.Kind == Kind) > most) Gone = true;

            float go = Kind switch { Kin.Gonium => 20f, Kin.Eudorina => 24f, _ => 38f } * (0.35f + 0.65f * _grown);
            _turn += _spin * dt * (Kind == Kin.Synura ? 1.1f : 0.65f);
            // The plate wobbles, and flips over every now and then.
            _tip += dt * (0.1f + 0.5f * MathF.Pow(0.5f + 0.5f * MathF.Sin(_time * 0.11f + _seed), 6f));
            Heading += (0.35f * MathF.Sin(_time * 0.31f + _seed) + 0.25f * MathF.Sin(_time * 0.13f + _seed * 2f)) * dt;
            Vector2 away = w.Avoid(Position, Z, Size);
            if (away != Vector2.Zero) Heading += Math.Clamp(Toward(away), -1f, 1f) * 0.8f * dt;
            Vector2 v = Direction * go;
            Position += (v + w.Flow(Position, Z) * 0.5f) * dt;
            w.Stir(Position, Z, v * 0.5f, Size * 0.7f);
            _deep += dt * 0.04f;
            Z = Microscope.Approach(Z, MathF.Sin(_deep + _seed) * 16f, 0.15f, dt);
        }

        void Release(World w) {
            bool seen = w.InView(Position, 120f);
            Matrix m = Pose();
            for (int i = 0; i < _cells.Length; i++) {
                if (!seen && i % 8 != 0) continue;
                Vector3 p = Vector3.TransformNormal(_cells[i], m) * Size;
                w.Add(new Colony(Kind, World.Home(Position + new Vector2(p.X, p.Y)), Z + p.Z * 0.28f, 0.25f) { Heading = MathF.Atan2(p.Y, p.X) + Rng.Bell() * 0.5f });
            }
            w.Say(Cue.Divide, Position, Z);
            _open = 0.001f;
        }

        Matrix Pose() => Kind switch {
            Kin.Gonium => Matrix.CreateRotationZ(_turn) * Matrix.CreateRotationX(MathF.Sin(_tip) * 1.1f) * Matrix.CreateRotationZ(Heading),
            Kin.Eudorina => Matrix.CreateRotationX(_turn) * Matrix.CreateRotationZ(Heading),
            _ => Matrix.CreateRotationX(_turn) * Matrix.CreateRotationZ(Heading + 0.5f * MathF.Sin(_time * 0.2f + _seed)),
        };

        public override void Draw(Canvas c) {
            Vector3 at = c.At(Position, Z);
            Matrix m = Pose();
            float size = Size;
            if (Kind == Kin.Eudorina) {
                c.Blob(at, size * 1.22f, size * 1.14f, Direction, _gel, 1.8f * _grown, 0.14f * _grown, 0.9f);
                c.Blob(at, size * 1.2f, size * 1.12f, Direction, _gel, 3.2f * _grown, 0.06f * _grown);
            }
            if (_open > 0f) return;
            for (int i = 0; i < _cells.Length; i++) {
                Vector3 n = Vector3.TransformNormal(_cells[i], m);
                Vector3 p = at + new Vector3(n.X * size, n.Y * size, n.Z * size * 0.28f);
                if (Kind == Kin.Synura) Golden(c, p, n, i);
                else Green(c, p, n, i);
            }
        }

        void Green(Canvas c, Vector3 p, Vector3 n, int i) {
            var out2 = new Vector2(n.X, n.Y);
            float far = out2.Length();
            Vector2 way = far > 0.01f ? out2 / far : Vector2.UnitX;
            float young = Math.Clamp((_ripe - 0.62f) / 0.3f, 0f, 1f);
            float r = Size * (Kind == Kin.Gonium ? 0.19f : 0.2f) * (1f + 0.16f * young) * (0.95f + 0.1f * Rng.Hash(i));
            c.Bead(p, r * 1.2f, _gel, 0.7f, 0.22f, 1f);
            c.Bead(p, r, Ink.Chlorophyll, 2f, (0.72f - 0.2f * young) * (1.8f - 0.8f * _grown), 0.25f, 0.55f, i & 31, 0.9f);
            if (young > 0f) {
                // The cell divides over and over, until it's a small colony itself.
                int dots = 1 << (1 + (int)(young * 3.99f));
                for (int k = 0; k < dots; k++) {
                    float y = 1f - 2f * (k + 0.5f) / dots, l = MathF.Sqrt(1f - y * y), a = k * 2.39996f + i + _time * 0.1f;
                    float wide = r * 1.05f / MathF.Cbrt(dots) * 0.85f;
                    c.Bead(p + new Vector3(MathF.Cos(a) * l, y, 0.3f * MathF.Sin(a) * l) * (r - wide * 0.7f), wide, Ink.Chlorophyll, 1.1f * young, 0.42f * young, 0.2f, 0.3f, k);
                }
            } else if (r * c.Detail > 5f) {
                // A round grain where it stores starch, and an eye.
                c.Bead(p - new Vector3(way * r * 0.3f, 0f), r * 0.3f, _starch, 1.5f, 0.35f, 0.5f);
                c.Bead(p + new Vector3(way * r * 0.62f + new Vector2(-way.Y, way.X) * r * 0.35f, 0f), r * 0.11f, Ink.Red, 0.4f, 1.6f);
            }
            if (c.Detail < 2.4f || far < 0.4f || young > 0.5f) return;
            Span<Vector3> whip = stackalloc Vector3[8];
            float beat = MathF.Sin(_time * 19f + i * 1.7f), long1 = Size * 0.42f + 5f;
            for (int side = -1; side <= 1; side += 2) {
                for (int k = 0; k < whip.Length; k++) {
                    float t = k / (whip.Length - 1f);
                    Vector2 lean = new Vector2(-way.Y, way.X) * (side * (0.25f * t + 0.55f * t * t * (0.6f + 0.6f * beat)));
                    whip[k] = p + new Vector3(way * (r + long1 * t * (1f - 0.25f * t * beat)) + lean * long1, 0f);
                }
                c.Thread(whip, 0.17f, 0.1f, Ink.Cytoplasm, 1.3f, 1.1f);
            }
        }

        void Golden(Canvas c, Vector3 p, Vector3 n, int i) {
            var flat = new Vector2(n.X, n.Y);
            float far = flat.Length();
            Vector2 way = far > 0.01f ? flat / far : Vector2.UnitX, side = new(-way.Y, way.X);
            // Each cell points outward, so the ones in the middle look round.
            float wide = Size * 0.17f, l = wide * (1f + 0.75f * far);
            p -= new Vector3(way * (Size * 0.3f * far), 0f);
            c.Blob(p, l * 1.12f, wide * 1.12f, way, _scales, 1.3f, 0.3f, 0.85f, 0.4f, i);
            // Two golden plates on either side of a clear middle.
            for (int k = -1; k <= 1; k += 2) c.Blob(p + new Vector3(side * (wide * 0.46f * k) - way * (l * 0.08f), 0f), l * 0.82f, wide * 0.44f, way, _gold, 1.6f, 1.05f, 0f, 0.45f, i * 2 + k + 1);
            c.Bead(p - new Vector3(way * (l * 0.62f), 0f), wide * 0.42f, _starch, 1.1f, 0.3f);
            if (c.Detail < 2.4f || far < 0.5f) return;
            Span<Vector3> whip = stackalloc Vector3[9];
            for (int q = 0; q < whip.Length; q++) {
                float t = q / (whip.Length - 1f);
                whip[q] = p + new Vector3(way * (l + 13f * t) + side * (2.4f * t * MathF.Sin(t * 7f - _time * 26f + i)), 0f);
            }
            c.Thread(whip, 0.2f, 0.1f, Ink.Cytoplasm, 1.3f, 1.1f);
        }

        readonly Vector3[] _cells;
        readonly float _full, _seed, _spin;
        float _time, _grown, _turn, _tip, _deep;
        /// <summary>From 0 to 1, how far along the next generation is. `_open` counts the seconds since it left.</summary>
        float _ripe, _open;
        static readonly Ink _gel = new(0.86f, 0.9f, 0.82f), _starch = new(0.7f, 0.76f, 0.5f), _gold = new(0.66f, 0.46f, 0.05f), _scales = new(0.7f, 0.6f, 0.3f);
    }

    /// <summary>A flat star of green cells that drifts around. The cells on the outside have two horns each.</summary>
    public sealed class Pediastrum : Organism {
        /// <param name="lace">The kind with big holes between its cells.</param>
        public Pediastrum(Vector2 position, float z, bool lace) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            int rings = lace ? 1 + (Rng.Next() < 0.7f ? 1 : 0) : 2 + Rng.Int(2);
            _size = (rings + 1.05f) * Rng.Range(11f, 15f);
            _shape = rings + (lace ? Rng.Range(0.13f, 0.19f) : Rng.Range(0.01f, 0.05f));
            _seed = Rng.Next() * 9f;
            _spin = Rng.Range(-0.06f, 0.06f);
            Radius = _size * 1.1f;
        }
        public override string Name => "Pediastrum";
        public override float GoodView => _size * 3.4f;
        public override float Weight => 1.5f;
        public override void Outline(Contacts c) => c.Add(Position, _size * 0.85f, Z, 4f);
        public override void Update(World w, float dt) {
            _time += dt;
            Position += w.Flow(Position, Z) * (0.6f * dt);
            Heading += _spin * dt;
        }
        public override void Draw(Canvas c) =>
            c.Plate(Kind.Star, c.At(Position, Z), _size, Direction, _green, new Vector4(1f, 1.25f, _shape, _seed), MathF.Sin(_time * 0.13f + _seed) * _size * 0.12f);

        readonly float _size, _shape, _seed, _spin;
        float _time;
        static readonly Ink _green = new(0.3f, 0.58f, 0.04f);
    }
}
