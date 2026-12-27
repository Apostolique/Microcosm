using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>Ciliates that made themselves a shell to wait for better days, stuck together on a piece of debris. They still turn around in there.</summary>
    public sealed class Cysts : Organism {
        public Cysts(Clump on, int count) {
            _on = on;
            float a = Rng.Angle();
            _offset = new Vector2(MathF.Cos(a), MathF.Sin(a)) * (on.Radius * 0.72f);
            Vector2 outward = _offset / MathF.Max(_offset.Length(), 0.01f);
            _turned = on.Heading;
            Z = Math.Clamp(on.Z * 0.6f, -20f, 20f);
            _cells = new Cell[count];
            for (int i = 0; i < count; i++) {
                ref Cell c = ref _cells[i];
                c.Size = Rng.Range(14f, 21f);
                c.Seed = i + Rng.Int(500);
                c.Spin = Rng.Next() < 0.7f ? Rng.Bell() * 0.5f : 0f;
                c.Empty = Rng.Next() < 0.14f;
                c.Pale = Rng.Next();
                // Each one goes right next to one that's already there.
                for (int tries = 0; tries < 30 && i > 0; tries++) {
                    ref Cell by = ref _cells[Rng.Int(i)];
                    float b = MathF.Atan2(outward.Y, outward.X) + Rng.Bell() * 1.9f;
                    c.At = by.At + new Vector3(MathF.Cos(b), MathF.Sin(b), Rng.Bell() * 0.5f) * ((by.Size + c.Size) * 0.94f);
                    bool free = true;
                    for (int k = 0; k < i && free; k++) free = Vector3.Distance(_cells[k].At, c.At) > (_cells[k].Size + c.Size) * 0.88f;
                    if (free) break;
                }
                Radius = MathF.Max(i == 0 ? 0f : Radius, new Vector2(c.At.X, c.At.Y).Length() + c.Size);
            }
            Follow();
        }

        struct Cell {
            public Vector3 At;
            public float Size, Spin, Pale;
            public int Seed;
            public bool Empty;
        }

        public override string Name => "Ciliate cysts";
        public override float GoodView => MathF.Max(Radius * 3.4f, 200f);
        public override float Extent => Radius + 4f;

        public override void Update(World w, float dt) {
            _time += dt;
            Follow();
        }
        void Follow() {
            Heading = _on.Heading - _turned;
            Position = World.Home(_on.Position + Turn(_offset));
        }
        Vector2 Turn(Vector2 p) {
            Vector2 u = Direction;
            return new Vector2(p.X * u.X - p.Y * u.Y, p.X * u.Y + p.Y * u.X);
        }

        public override void Draw(Canvas c) {
            Vector3 origin = c.At(Position, Z);
            foreach (ref Cell cell in _cells.AsSpan()) {
                Vector2 p = Turn(new Vector2(cell.At.X, cell.At.Y));
                Vector3 at = origin + new Vector3(p, cell.At.Z);
                float r = cell.Size, sway = 0.03f * MathF.Sin(_time * 0.7f + cell.Seed);
                c.Bead(at, r, _wall, 1.1f, 0.5f, 1f);
                c.Bead(at, r * 0.97f, _wall, 1.6f, 0.12f);
                if (cell.Empty) continue;
                c.Bead(at, r * 0.9f, cell.Pale < 0.3f ? _pale : _gold, 3f, cell.Pale < 0.3f ? 0.35f : 0.85f, 0f, 0.55f, cell.Seed & 63);
                // What it ate last turns around with it.
                int meals = 2 + cell.Seed % 5;
                float turn = _time * cell.Spin + cell.Seed;
                (float sin, float cos) = MathF.SinCos(turn);
                for (int i = 0; i < meals; i++) {
                    float a = i * 2.4f + cell.Seed, h = 0.7f * (2f * Rng.Hash(cell.Seed * 7 + i) - 1f), o = 0.56f * MathF.Sqrt(1f - h * h);
                    var d = new Vector3(MathF.Cos(a) * o, h * 0.6f + sway, MathF.Sin(a) * o);
                    var q = new Vector3(d.X * cos + d.Z * sin, d.Y, d.Z * cos - d.X * sin);
                    float size = r * (0.17f + 0.13f * Rng.Hash(cell.Seed * 3 + i));
                    bool green = (cell.Seed + i) % 4 == 0;
                    c.Bead(at + q * r, size, green ? Ink.Olive : _meal, 1.4f, green ? 1.3f : 1.15f, 0f, 0.5f, (cell.Seed + i) & 63, 0.85f);
                }
                if (r * c.Detail < 14f) continue;
                for (int i = 0; i < 16; i++) {
                    float a = i * 2.4f + cell.Seed, h = 1f - 2f * (i + 0.5f) / 16f, o = 0.74f * MathF.Sqrt(1f - h * h);
                    var d = new Vector3(MathF.Cos(a) * o, h * 0.74f, MathF.Sin(a) * o);
                    var q = new Vector3(d.X * cos + d.Z * sin, d.Y, d.Z * cos - d.X * sin);
                    c.Bead(at + q * r, r * (0.05f + 0.05f * Rng.Hash(cell.Seed + i * 11)), _gold, 0.9f, 0.55f);
                }
            }
        }

        readonly Clump _on;
        readonly Vector2 _offset;
        readonly float _turned;
        readonly Cell[] _cells;
        float _time;
        static readonly Ink _wall = new(0.8f, 0.7f, 0.42f), _gold = new(0.84f, 0.64f, 0.2f), _pale = new(0.86f, 0.78f, 0.6f), _meal = new(0.34f, 0.2f, 0.08f);
    }

    /// <summary>A loose mesh of thin threads that bacteria and fungi left around a piece of debris.</summary>
    public sealed class Web : Organism {
        public Web(Clump on, int threads) {
            _on = on;
            Position = on.Position;
            Z = 0f;
            Radius = 0f;
            _points = new Vector3[threads * Joints];
            float way = Rng.Angle();
            for (int i = 0; i < threads; i++) {
                float a = Rng.Next() < 0.6f ? way + Rng.Bell() * 0.5f : Rng.Angle(), bend = Rng.Bell() * 0.12f, more = Rng.Bell() * 0.03f, step = Rng.Range(16f, 40f);
                Vector2 p = Rng.Disc() * (on.Radius * 0.6f + 150f);
                float z = Rng.Bell() * 20f, rise = Rng.Bell() * 1.6f;
                p -= new Vector2(MathF.Cos(a), MathF.Sin(a)) * (step * Joints * 0.5f);
                for (int k = 0; k < Joints; k++) {
                    _points[i * Joints + k] = new Vector3(p, Math.Clamp(z + rise * (k - Joints / 2), -38f, 38f));
                    Radius = MathF.Max(Radius, p.Length() + 4f);
                    p += new Vector2(MathF.Cos(a), MathF.Sin(a)) * step;
                    a += bend + Rng.Bell() * 0.08f;
                    bend += more;
                }
            }
        }
        const int Joints = 13;

        public override string Label => "Threads of bacteria and fungi";
        internal override bool Backdrop => true;
        public override float GoodView => 300f;

        public override void Update(World w, float dt) {
            _time += dt;
            Position = _on.Position;
        }
        public override void Draw(Canvas c) {
            Vector3 origin = c.At(Position, Z);
            Span<Vector3> p = stackalloc Vector3[Joints];
            for (int i = 0; i < _points.Length; i += Joints) {
                bool seen = false;
                for (int k = 0; k < Joints; k++) {
                    Vector3 at = _points[i + k];
                    at.X += 1.6f * MathF.Sin(_time * 0.31f + at.Y * 0.02f + i);
                    at.Y += 1.6f * MathF.Sin(_time * 0.27f + at.X * 0.02f + i);
                    p[k] = origin + at;
                    seen |= MathF.Abs(p[k].X) < c.HalfView.X + 40f && MathF.Abs(p[k].Y) < c.HalfView.Y + 40f;
                }
                if (seen) c.Thread(p, 0.42f, 0.3f, Ink.Cytoplasm, 1.3f, 0.8f);
            }
        }

        readonly Clump _on;
        readonly Vector3[] _points;
        float _time;
    }
}
