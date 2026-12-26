using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>A leaf of moss. It's a sheet of cells, one cell thick, with a sharp tip.</summary>
    public sealed class Leaf {
        public Leaf(float length, float width, float bend, float alive) {
            Length = length;
            Bend = bend;
            _wide = width;
            _alive = alive;
            _seed = Rng.Next() * 9f;
            Body.Flatness = 0.05f;
            for (int i = 0; i < Body.N; i++) {
                float s = Body.At[i], tip = MathF.Min(s / 0.62f, 1f), root = Math.Clamp((s - 0.62f) / 0.38f, 0f, 1f);
                float wide = tip * (1.4f - 0.4f * tip) * (1f - 0.62f * root * root * (3f - 2f * root));
                // It tears off along the cells, so the end is blunt.
                float end = MathF.Min((1f - s) / 0.03f, 1f);
                Body.Width[i] = MathF.Max(width * wide * MathF.Sqrt(MathF.Max(end * (2f - end), 0f)), 0.3f);
            }
        }
        public readonly Body Body = new(40, 1.2f);
        public readonly float Length, Bend;

        public void Draw(Canvas c) => Body.Skin(c, Kind.Leaf, _green, 1f, 1.25f, _wide, _seed, _alive);

        readonly float _wide, _alive, _seed;
        static readonly Ink _green = new(0.36f, 0.6f, 0.03f);
    }

    /// <summary>A leaf that came off.</summary>
    public sealed class LooseLeaf : Organism {
        public LooseLeaf(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            float length = Rng.Range(420f, 760f);
            _leaf = new Leaf(length, length * Rng.Range(0.12f, 0.16f), Rng.Range(-0.5f, 0.5f), Rng.Next() < 0.25f ? 0.64f : 0.88f);
            _tilt = Rng.Range(-26f, 26f);
            _phase = Rng.Next() * 9f;
            // `Center` is closer to the root.
            Radius = length * 0.85f;
        }
        public override string Name => "Moss leaf";
        public override float GoodView => 300f;
        public override Vector2 Center => World.Home(new Vector2(_leaf.Body.Spine[14].X, _leaf.Body.Spine[14].Y));
        public override float CenterZ => _leaf.Body.Depth[14];
        public override void Update(World w, float dt) {
            Position += w.Flow(Position, Z) * dt * 0.12f;
            _leaf.Body.Bend(Position, Heading, _leaf.Length, _leaf.Bend + 0.03f * MathF.Sin(w.Time * 0.13f + _phase));
            for (int i = 0; i < _leaf.Body.N; i++) _leaf.Body.Depth[i] = Z + (_leaf.Body.At[i] - 0.4f) * _tilt;
        }
        public override void Draw(Canvas c) => _leaf.Draw(c);

        readonly Leaf _leaf;
        readonly float _tilt, _phase;
    }

    /// <summary>A piece of a moss plant: a stem, leaves on both sides, and brown threads that used to hold on to the ground.</summary>
    public sealed class Moss : Organism {
        public Moss(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _length = Rng.Range(700f, 1000f);
            _bend = Rng.Range(-0.7f, 0.7f);
            _seed = Rng.Next() * 9f;
            for (int i = 0; i < _stem.N; i++) {
                float s = _stem.At[i];
                _stem.Width[i] = MathF.Max((13f + 12f * s) * MathF.Sqrt(Math.Clamp(s / 0.02f, 0.001f, 1f) * Math.Clamp((1f - s) / 0.02f, 0.02f, 1f)), 0.3f);
            }
            _leaves = new Leaf[13 + Rng.Int(4)];
            _set = new Vector3[_leaves.Length];
            for (int i = 0; i < _leaves.Length; i++) {
                float k = (i + Rng.Range(-0.2f, 0.2f)) / _leaves.Length, length = Rng.Range(300f, 440f) * (0.62f + 0.5f * k);
                float side = i % 2 == 0 ? 1f : -1f;
                _leaves[i] = new Leaf(length, length * Rng.Range(0.12f, 0.17f), -side * Rng.Range(0.1f, 0.8f), k > 0.8f ? 0.64f : 0.9f);
                _set[i] = new Vector3(Math.Clamp(0.04f + 0.78f * k, 0.03f, 0.84f), side * Rng.Range(0.25f, 1.15f) * (0.35f + 0.8f * k), (i % 3 - 1) * 22f + Rng.Range(-9f, 9f));
            }
            for (int i = 0; i < _roots.Length; i++) {
                _roots[i] = new Vector4(Rng.Range(0.84f, 0.99f), (i % 2 == 0 ? 1f : -1f) * Rng.Range(0.2f, 1.5f), Rng.Range(260f, 620f), Rng.Next() * 20f);
            }
            Radius = _length * 0.5f + 640f;
        }
        public override string Name => "Moss";
        public override float GoodView => 700f;
        public override float Weight => 400f;
        public override void Outline(Contacts c) => c.Add(_stem);

        public override void Update(World w, float dt) {
            Position += w.Flow(Position, Z) * dt * 0.1f;
            _time = w.Time;
            _stem.Bend(Position, Heading, _length, _bend + 0.02f * MathF.Sin(_time * 0.1f + _seed));
            for (int i = 0; i < _stem.N; i++) _stem.Depth[i] = Z + (_stem.At[i] - 0.5f) * 8f;
            for (int i = 0; i < _leaves.Length; i++) {
                Leaf l = _leaves[i];
                Vector3 at = _stem.Map(_set[i].X, MathF.Sign(_set[i].Y) * 0.5f, 0f);
                Vector2 f = _stem.ForwardAt(_set[i].X);
                l.Body.Bend(Vector2.Zero, MathF.Atan2(f.Y, f.X) + _set[i].Y + 0.015f * MathF.Sin(_time * 0.17f + i * 2f), l.Length, l.Bend);
                l.Body.Anchor(new Vector2(at.X, at.Y));
                for (int k = 0; k < l.Body.N; k++) l.Body.Depth[k] = at.Z + _set[i].Z * (1.15f - l.Body.At[k]);
            }
        }

        public override void Draw(Canvas c) {
            Roots(c);
            _stem.Skin(c, Kind.Cells, _bark, 0.22f, 0.7f, 52f, _seed, 6f / 16f);
            foreach (Leaf l in _leaves) l.Draw(c);
        }

        void Roots(Canvas c) {
            Span<Vector3> p = stackalloc Vector3[22];
            for (int i = 0; i < _roots.Length; i++) {
                Vector4 r = _roots[i];
                Vector3 at = _stem.On(c, r.X, MathF.Sign(r.Y) * 0.7f, 0f);
                Vector2 f = -_stem.ForwardAt(r.X);
                float a = MathF.Atan2(f.Y, f.X) - r.Y * 0.75f, step = r.Z / (p.Length - 1f);
                float wide = 1.7f + 1.7f * Rng.Hash(i * 7 + (int)(_seed * 50f));
                for (int k = 0; k < p.Length; k++) {
                    p[k] = at;
                    a += 0.17f * MathF.Sin(k * 0.55f + r.W) + 0.1f * MathF.Sin(k * 1.3f + r.W * 2f) + 0.003f * MathF.Sin(_time * 0.2f + k * 0.3f + r.W);
                    at += new Vector3(MathF.Cos(a) * step, MathF.Sin(a) * step, step * 0.05f * MathF.Sin(r.W * 3f));
                }
                c.Thread(p, wide, wide * 0.7f, _thread, 0.35f, 0.3f, 0.3f, 130f);
                if (c.Detail < 1.2f) continue;
                // Little pegs on the inside of the wall.
                int seed = i * 997 + (int)(_seed * 100f);
                for (int k = 0; k < 70; k++) {
                    float at0 = (p.Length - 1.01f) * Rng.Hash(seed + k * 3), t = Rng.Hash(seed + k * 3 + 1) * 1.7f - 0.85f;
                    int j = (int)at0;
                    Vector3 d = p[j + 1] - p[j], n = Vector3.Normalize(new Vector3(-d.Y, d.X, 0f));
                    c.Blob(Vector3.Lerp(p[j], p[j + 1], at0 - j) + n * (t * wide * 0.85f), 1.1f, 0.5f, new Vector2(n.X, n.Y), Ink.Brown, 0.7f, 0.7f);
                }
            }
        }

        readonly Body _stem = new(40);
        readonly Leaf[] _leaves;
        /// <summary>Where each leaf sits on the stem, its angle, and how far its tip is above it.</summary>
        readonly Vector3[] _set;
        readonly Vector4[] _roots = new Vector4[15];
        readonly float _length, _bend, _seed;
        float _time;
        static readonly Ink _bark = new(0.55f, 0.38f, 0.1f), _thread = new(0.7f, 0.5f, 0.22f);
    }
}
