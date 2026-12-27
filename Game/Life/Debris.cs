using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>Loose organic debris, where most things eat, hide or attach themselves.</summary>
    public sealed class Clump : Organism {
        public Clump(Vector2 position, float z, float radius) {
            Position = position;
            Z = z;
            Radius = radius;
            Heading = Rng.Angle();
            _seed = Rng.Next() * 50f;
            Thickness = 6f + radius * 0.09f;
            _spin = Rng.Range(-0.006f, 0.006f);
            int n = 3 + (int)(radius / 32f);
            _parts = new Part[n];
            for (int i = 0; i < n; i++) {
                _parts[i] = new Part {
                    Offset = i == 0 ? Vector2.Zero : Rng.Disc() * radius * 0.62f,
                    Z = i == 0 ? 0f : Rng.Range(-1f, 1f) * Thickness,
                    Size = i == 0 ? radius * 0.8f : radius * Rng.Range(0.3f, 0.6f),
                    Angle = Rng.Angle(),
                    Ink = Rng.Next() < 0.6f ? _straw : Rng.Next() < 0.6f ? Ink.Golden : _grey,
                    Fill = Rng.Range(0.36f, 0.62f),
                };
            }
            _grains = new Part[(int)(radius * 1.1f)];
            for (int i = 0; i < _grains.Length; i++) {
                float kind = Rng.Next();
                _grains[i] = new Part {
                    Offset = Rng.Disc() * radius * 0.8f,
                    Z = Rng.Range(-1f, 1f) * Thickness,
                    Size = 0.8f + 4.5f * MathF.Pow(Rng.Next(), 4f),
                    Angle = Rng.Angle(),
                    Ink = kind < 0.35f ? _grey : kind < 0.6f ? Ink.Golden : kind < 0.75f ? Ink.Lime : kind < 0.87f ? Ink.Rust : Ink.Dark,
                    Fill = Rng.Next(),
                };
            }
        }

        public readonly float Thickness;
        public override string Label => "Debris";
        internal override bool Backdrop => true;
        // Some pieces stick out.
        public override float Extent => Radius * 1.25f;

        struct Part {
            public Vector2 Offset;
            public float Z, Size, Angle, Fill;
            public Ink Ink;
        }

        public override void Update(World w, float dt) {
            Position += w.Flow(Position, Z) * dt * 0.25f;
            Heading += _spin * dt;
        }

        public override void Draw(Canvas c) {
            Vector3 at = c.At(Position, Z);
            Vector2 u = Direction, v = new(-u.Y, u.X);
            for (int i = 0; i < _parts.Length; i++) {
                ref Part p = ref _parts[i];
                Vector3 o = at + new Vector3(u * p.Offset.X + v * p.Offset.Y, p.Z);
                float a = p.Angle + Heading;
                c.Plate(Kind.Clump, o, p.Size, new Vector2(MathF.Cos(a), MathF.Sin(a)), p.Ink, new Vector4(0.85f, 1f, p.Fill, _seed + i * 1.7f), p.Size * 0.12f);
            }
            for (int i = 0; i < _grains.Length; i++) {
                ref Part p = ref _grains[i];
                if (p.Size * c.Detail < 0.8f) continue;
                Vector3 o = at + new Vector3(u * p.Offset.X + v * p.Offset.Y, p.Z);
                float a = p.Angle + Heading;
                c.Blob(o, p.Size, p.Size * (0.5f + p.Fill * 0.45f), new Vector2(MathF.Cos(a), MathF.Sin(a)), p.Ink, 0.6f + p.Size * 0.55f, 0.75f, p.Fill > 0.8f ? 0.7f : 0f, 0.5f, i & 63);
            }
        }

        readonly Part[] _parts, _grains;
        readonly float _seed, _spin;
        static readonly Ink _straw = new(0.74f, 0.66f, 0.38f), _grey = new(0.76f, 0.74f, 0.68f);
    }

    /// <summary>Air trapped under the cover slip. Its edge bends light so much that nearly none of it comes back.</summary>
    public sealed class Bubble : Organism {
        public Bubble(Vector2 position, float z, float radius) {
            Position = position;
            Z = z;
            _size = radius;
            Radius = radius * 1.1f;
        }
        public override string Label => "Air bubble";
        public override float Weight => 1000f;
        public override void Outline(Contacts c) => c.Add(Position, _size, Z, _size);
        public override void Update(World w, float dt) => Position += w.Flow(Position, Z) * dt * 0.4f;
        public override void Draw(Canvas c) {
            Vector3 at = c.At(Position, Z);
            c.Bead(at, _size, Ink.Dark, -_size * 1.1f, 0.9f, 1f);
            c.Bead(at, _size * 0.93f, Ink.Dark, 0f, 0.35f, 1f);
            c.Bead(at, _size * 0.3f, Ink.Water, 1.5f, 0f, 0f, 0f, 0, 0f);
        }
        readonly float _size;
    }
}
