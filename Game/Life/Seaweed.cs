using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>A torn off piece of seaweed. The red kind is a bundle of cells side by side, and the brown one a single row of long cells.</summary>
    public sealed class Seaweed : Organism {
        public Seaweed(Vector2 position, float z, bool red) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _red = red;
            _seed = Rng.Next() * 40f;
            float length = red ? Rng.Range(420f, 720f) : Rng.Range(700f, 1100f), width = red ? Rng.Range(20f, 30f) : Rng.Range(14f, 19f);
            int forks = red ? 5 + Rng.Int(4) : 3 + Rng.Int(3);
            _stems = new Stem[1 + forks];
            _stems[0] = new Stem(null, 1f, 0f, length, width, Rng.Range(-0.5f, 0.5f));
            float side = Rng.Next() < 0.5f ? 1f : -1f;
            for (int i = 1; i < _stems.Length; i++) {
                // The branches take turns on both sides, and some of them have branches of their own.
                Stem on = i > 3 && Rng.Next() < 0.4f ? _stems[1 + Rng.Int(3)] : _stems[0];
                float s = on == _stems[0] ? 0.12f + 0.76f * (i - 0.5f + Rng.Range(-0.3f, 0.3f)) / forks : Rng.Range(0.35f, 0.7f);
                side = -side;
                _stems[i] = new Stem(on, s, side * Rng.Range(0.55f, 1f), on.Length * (0.25f + 0.4f * s) * Rng.Range(0.7f, 1.1f), on.Body.WidthAt(s) * Rng.Range(0.6f, 0.85f), side * Rng.Range(-0.5f, 0.1f));
            }
            Radius = length * 0.75f;
            _riders = new Rider[red ? 26 : 14];
            for (int i = 0; i < _riders.Length; i++) {
                _riders[i] = new Rider {
                    On = Rng.Int(_stems.Length), S = Rng.Range(0.1f, 0.95f), Side = Rng.Next() < 0.5f ? 1f : -1f, Lean = Rng.Range(-0.7f, 0.7f),
                    Length = Rng.Range(14f, 38f), Count = 1 + Rng.Int(4), Up = Rng.Range(-0.6f, 0.9f),
                };
            }
        }

        sealed class Stem {
            public Stem(Stem on, float s, float angle, float length, float width, float bend) {
                (On, S, Angle, Length, Bend, Seed) = (on, s, angle, length, bend, Rng.Next() * 9f);
                for (int i = 0; i < Body.N; i++) {
                    float a = Body.At[i], tip = MathF.Min(a * length / (width * 1.4f), 1f), root = on == null ? MathF.Min((1f - a) * length / (width * 0.4f), 1f) : 1f;
                    Wide[i] = Body.Width[i] = width * (0.55f + 0.45f * a) * MathF.Sqrt(MathF.Max(tip * (2f - tip) * root * (2f - root), 0.0004f));
                }
            }
            /// <summary>Cuts the root along the side of the stem, so that nothing shows through it.</summary>
            /// <param name="along">Which way the stem goes.</param>
            public void Join(Vector2 along) {
                float across = Vector2.Dot(Body.Side[^1], along), sin = MathF.Max(MathF.Abs(across), 0.4f);
                Vector2 cut = along * (MathF.Sign(across) / sin);
                // A slanted cut takes a longer stretch to straighten out, or the cells would fold over.
                float reach = Wide[^1] * (0.5f + 2f * MathF.Sqrt(1f - sin * sin) / sin);
                for (int i = 0; i < Body.N; i++) {
                    Vector2 side = Vector2.Lerp(Body.Side[i], cut, MathF.Max(1f - (1f - Body.At[i]) * Length / reach, 0f));
                    float l = side.Length();
                    Body.Side[i] = side / l;
                    Body.Width[i] = Wide[i] * l;
                }
            }
            public readonly float[] Wide = new float[30];
            public readonly Body Body = new(30, 1.3f);
            public readonly Stem On;
            public readonly float S, Angle, Length, Bend, Seed;
        }
        struct Rider {
            public int On, Count;
            public float S, Side, Lean, Length, Up;
        }

        public override string Name => _red ? "Polysiphonia" : "Ectocarpus";
        public override float GoodView => _red ? 330f : 480f;
        public override float Weight => 400f;
        public override void Outline(Contacts c) {
            foreach (Stem s in _stems) c.Add(s.Body);
        }

        public override void Update(World w, float dt) {
            Position += w.Flow(Position, Z) * dt * 0.2f;
            foreach (Stem s in _stems) {
                float sway = MathF.Sin(w.Time * 0.21f + s.Seed) * 0.05f;
                if (s.On == null) {
                    s.Body.Bend(Position, Heading, s.Length, s.Bend + sway);
                    for (int i = 0; i < s.Body.N; i++) s.Body.Depth[i] = Z + (s.Body.At[i] - 0.5f) * 10f;
                    continue;
                }
                Vector2 f = s.On.Body.ForwardAt(s.S);
                Vector3 root = s.On.Body.Map(s.S, MathF.Sign(s.Angle) * 0.99f, 0f);
                s.Body.Bend(Vector2.Zero, MathF.Atan2(f.Y, f.X) + s.Angle + s.Bend * 0.5f + sway, s.Length, s.Bend);
                s.Body.Anchor(new Vector2(root.X, root.Y));
                s.Join(f);
                for (int i = 0; i < s.Body.N; i++) s.Body.Depth[i] = root.Z + (1f - s.Body.At[i]) * MathF.Sin(s.Seed) * 12f;
            }
        }
        public override void Draw(Canvas c) {
            for (int i = 0; i < _stems.Length; i++) {
                Stem s = _stems[i];
                float width = s.Body.WidthAt(0.9f);
                if (_red) s.Body.Skin(c, Kind.Cells, _pink, 0.12f, 0.5f, width * 1.7f, _seed + i, 8f / 16f);
                else s.Body.Skin(c, Kind.Cells, _brown, 0.1f, 0.95f, width * 5.5f, _seed + i, 1f / 16f);
            }
            if (c.Detail < 0.8f) return;
            foreach (Rider r in _riders) {
                Body b = _stems[r.On].Body;
                Vector2 f = b.ForwardAt(r.S), n = new Vector2(-f.Y, f.X) * r.Side;
                Vector3 root = b.On(c, r.S, r.Side * 0.95f, r.Up);
                for (int k = 0; k < r.Count; k++) {
                    // They fan out from one spot of glue.
                    float a = r.Lean + (k - (r.Count - 1) * 0.5f) * 0.3f, length = r.Length * (1f - 0.13f * (k & 1));
                    Vector2 d = n * MathF.Cos(a) + f * MathF.Sin(a), across = new(-d.Y, d.X);
                    Vector3 tip = root + new Vector3(d * length, 1.5f);
                    float w = 1.6f + r.Length * 0.045f;
                    c.Tube(Kind.Diatom, root, tip, across, across, w * 0.8f, w, 0f, length, 0f, 1f, Ink.Golden.WithAlpha(0f), new Vector4(0.2f, 0.7f * Ink.Golden.Strength, 1.7f, k + r.S));
                }
            }
        }

        readonly bool _red;
        readonly float _seed;
        readonly Stem[] _stems;
        readonly Rider[] _riders;
        static readonly Ink _pink = new(0.84f, 0.36f, 0.42f), _brown = new(0.66f, 0.40f, 0.08f);
    }

    /// <summary>A round glass box, with its golden plates along the edge.</summary>
    public sealed class Coscinodiscus : Organism {
        public Coscinodiscus(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _size = Rng.Range(30f, 52f);
            _seed = Rng.Int(9999);
            _spin = Rng.Range(-0.03f, 0.03f);
            Radius = _size * 1.1f;
        }
        public override string Name => "Coscinodiscus";
        public override float GoodView => _size * 3.4f;
        public override float Weight => 5f;
        public override Ink Tint => Ink.Golden;
        public override void Outline(Contacts c) => c.Add(Position, _size, Z, _size * 0.3f);
        public override void Update(World w, float dt) {
            Position += w.Flow(Position, Z) * dt * 0.5f;
            Heading += _spin * dt;
        }
        public override void Draw(Canvas c) {
            Vector3 at = c.At(Position, Z);
            c.Bead(at, _size, _glass, 2.4f, 0.5f, 1f);
            c.Bead(at, _size * 0.95f, _glass, 1.2f, 0.25f, 0.4f);
            int n = c.Detail < 1f ? 70 : 190;
            for (int i = 0; i < n; i++) {
                // Most of them sit along the edge, and a few hang around the nucleus.
                float a = Heading + Rng.Hash(_seed + i * 5) * MathHelper.TwoPi, q = Rng.Hash(_seed + i * 5 + 1), kind = Rng.Hash(_seed + i * 5 + 2);
                float r = i % 5 == 0 ? q * 0.24f : i % 7 == 0 ? 0.25f + q * 0.4f : 0.68f + 0.25f * MathF.Sqrt(q);
                float size = _size * (0.025f + 0.04f * Rng.Hash(_seed + i * 5 + 3));
                Vector3 p = at + new Vector3(MathF.Cos(a) * r * _size, MathF.Sin(a) * r * _size, (kind - 0.5f) * _size * 0.16f);
                if (kind < 0.62f) c.Bead(p, size * 1.25f, Ink.Golden, 0.6f, 1f, 0f, 0.3f, i & 63);
                else c.Bead(p, size, Ink.Water, 1.8f, 0.3f);
            }
            c.Bead(at, _size * 0.12f, Ink.Cytoplasm, 0.9f, 0.35f);
        }
        readonly float _size, _spin;
        readonly int _seed;
        static readonly Ink _glass = new(0.62f, 0.66f, 0.55f);
    }

    /// <summary>Glass boxes that hold on to each other by the corners.</summary>
    public sealed class Grammatophora : Organism {
        public Grammatophora(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _boxes = new Box[4 + Rng.Int(6)];
            _length = Rng.Range(34f, 52f);
            _wide = _length * 0.13f;
            for (int i = 0; i < _boxes.Length; i++) _boxes[i] = new Box { Angle = Rng.Range(0.55f, 0.78f), Count = 1 + Rng.Int(4), Seed = Rng.Int(999) };
            Radius = _boxes.Length * _length * 0.5f + _length;
            _phase = Rng.Next() * 9f;
        }
        struct Box {
            public float Angle;
            public int Count, Seed;
        }
        public override string Name => "Grammatophora";
        public override float GoodView => MathF.Min(_boxes.Length * _length * 0.8f, 260f);
        public override void Update(World w, float dt) {
            Position += w.Flow(Position, Z) * dt * 0.5f;
            Heading += MathF.Sin(w.Time * 0.1f + _phase) * 0.012f * dt;
            _time = w.Time;
        }
        public override void Draw(Canvas c) {
            Vector2 p = Vector2.Zero, sum = Vector2.Zero;
            // The first pass only finds the middle of the chain.
            for (int pass = 0; pass < 2; pass++) {
                Vector3 at = c.At(Position, Z) - new Vector3(sum / _boxes.Length, 0f);
                p = Vector2.Zero;
                for (int i = 0; i < _boxes.Length; i++) {
                    float side = i % 2 == 0 ? 1f : -1f, a = Heading + side * (_boxes[i].Angle + MathF.Sin(_time * 0.3f + _phase + i) * 0.04f);
                    var d = new Vector2(MathF.Cos(a), MathF.Sin(a));
                    // Outward from the corner, so that neighbors don't end up on top of each other.
                    var n = new Vector2(-d.Y, d.X) * side;
                    if (pass == 0) sum += p + d * _length * 0.5f;
                    else {
                        for (int k = 0; k < _boxes[i].Count; k++) Glass(c, at + new Vector3(p + n * (_wide * (1f + 2f * k)), i * 0.4f), d, n, _boxes[i].Seed + k * 50);
                    }
                    p += d * _length;
                }
            }
        }
        void Glass(Canvas c, Vector3 a, Vector2 d, Vector2 n, int seed) {
            Vector3 b = a + new Vector3(d * _length, 0f);
            c.Tube(Kind.Filament, a, b, n, n, _wide, _wide, 0f, _length, 0f, 1f, _glass.WithAlpha(0f), new Vector4(0.14f, 0.35f * _glass.Strength, 1e6f, 0.25f));
            c.Blob(a, _wide, 0.5f, n, _glass, 0.8f, 0.6f);
            c.Blob(b, _wide, 0.5f, n, _glass, 0.8f, 0.6f);
            for (int i = 0; i < 16; i++) {
                float s = 0.09f + 0.82f * (i / 2 + 0.3f + 0.4f * Rng.Hash(seed + i)) / 8f, t = (i % 2 == 0 ? 0.42f : -0.42f) + (Rng.Hash(seed + i * 3) - 0.5f) * 0.3f;
                // The middle stays clear, where the nucleus is.
                if (MathF.Abs(s - 0.5f) < 0.07f) continue;
                c.Bead(a + new Vector3(d * (s * _length) + n * (t * _wide), 0f), _wide * (0.3f + 0.16f * Rng.Hash(seed + i * 7)), Ink.Golden, 0.6f, 1f, 0f, 0.4f, i);
            }
        }
        readonly Box[] _boxes;
        readonly float _length, _wide, _phase;
        float _time;
        static readonly Ink _glass = new(0.7f, 0.7f, 0.6f);
    }
}
