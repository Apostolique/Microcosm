using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>Budding yeast. The cells push each other apart as the colony grows.</summary>
    public sealed class Yeast : Organism {
        public Yeast(Vector2 position, float z, int cells) {
            Position = position;
            Z = z;
            for (int i = 0; i < cells; i++) {
                // Each new cell shows up next to one that's already there, so colonies come out lumpy.
                Vector2 at = _cells.Count == 0 ? Vector2.Zero : _cells[Rng.Int(_cells.Count)].At + Vector2.Normalize(Rng.Disc() + new Vector2(0.001f, 0f)) * 5.8f;
                _cells.Add(NewCell(at, Rng.Range(0.8f, 1f)));
            }
            for (int i = 0; i < 60; i++) Settle(0.4f);
            Radius = Reach() + 8f;
        }

        const int Most = 150;
        public override string Name => "Saccharomyces cerevisiae";
        public override float GoodView => 95f;
        public override float Weight => 30f;
        public override void Outline(Contacts c) {
            foreach (Cell a in _cells) c.Add(Position + a.At, a.Size, Z, a.Size);
        }

        sealed class Cell {
            public Vector2 At;
            public float Z, Grown, Size, Long, Angle, Wait, Seed;
            /// <summary>The bud and its mother stay stuck together until it's nearly full size.</summary>
            public Cell Mother;
        }
        static Cell NewCell(Vector2 at, float grown) => new() { At = at, Z = Rng.Range(-0.9f, 0.9f), Grown = grown, Size = Rng.Range(2.6f, 3.5f), Long = Rng.Range(1f, 1.25f), Angle = Rng.Angle(), Wait = Rng.Range(4f, 60f), Seed = Rng.Next() };

        public override void Update(World w, float dt) {
            Position += w.Flow(Position, Z) * dt * 0.15f;
            for (int i = _cells.Count - 1; i >= 0; i--) {
                Cell a = _cells[i];
                a.At += new Vector2(Rng.Bell(), Rng.Bell()) * 0.12f * MathF.Sqrt(dt);
                if (a.Grown < 1f) {
                    a.Grown = MathF.Min(a.Grown + dt / 34f, 1f);
                    if (a.Grown > 0.85f) a.Mother = null;
                } else if (_cells.Count < Most) {
                    a.Wait -= dt;
                    if (a.Wait < 0f) {
                        a.Wait = Rng.Range(45f, 120f);
                        float angle = a.Angle + Rng.Range(-0.7f, 0.7f) + (Rng.Next() < 0.5f ? MathF.PI : 0f);
                        Cell bud = NewCell(a.At + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * a.Size, 0.12f);
                        bud.Mother = a;
                        bud.Angle = angle;
                        _cells.Add(bud);
                    }
                }
            }
            Settle(MathF.Min(dt * 6f, 0.4f));
            if (Rng.Chance(1f, dt)) Radius = Reach() + 8f;
        }
        void Settle(float amount) {
            for (int i = 0; i < _cells.Count; i++) {
                Cell a = _cells[i];
                for (int j = i + 1; j < _cells.Count; j++) {
                    Cell b = _cells[j];
                    Vector2 d = b.At - a.At;
                    float r = (a.Size * MathF.Pow(a.Grown, 0.6f) + b.Size * MathF.Pow(b.Grown, 0.6f)) * 0.99f;
                    float l2 = d.LengthSquared();
                    bool family = a.Mother == b || b.Mother == a;
                    if (l2 < 0.0001f || (l2 > r * r && !family)) continue;
                    float l = MathF.Sqrt(l2);
                    Vector2 push = d / l * ((r - l) * 0.5f * amount);
                    a.At -= push;
                    b.At += push;
                }
            }
        }
        float Reach() {
            float r = 0f;
            foreach (Cell a in _cells) r = MathF.Max(r, a.At.Length());
            return r;
        }

        public override void Draw(Canvas c) {
            Vector3 at = c.At(Position, Z);
            foreach (Cell a in _cells) {
                Vector3 p = at + new Vector3(a.At, a.Z);
                float r = a.Size * MathF.Pow(a.Grown, 0.6f);
                var axis = new Vector2(MathF.Cos(a.Angle), MathF.Sin(a.Angle));
                c.Blob(p, r * a.Long, r, axis, _wall, r * 0.85f, 0.35f, 0f, 0.2f, (int)(a.Seed * 60f));
                c.Blob(p, r * a.Long, r, axis, _wall, 0.5f, 0.6f, 1f);
                if (c.Detail < 2.5f || a.Grown < 0.4f) continue;
                Vector2 o = new Vector2(a.Seed - 0.5f, Rng.Hash((int)(a.Seed * 999f)) - 0.5f) * r * 0.55f;
                c.Bead(p + new Vector3(o, 0f), r * 0.46f, Ink.Water, -0.6f, 0f);
                c.Bead(p + new Vector3(o, 0f), r * 0.46f, _wall, 0.05f, 0.15f, 1f);
                c.Bead(p + new Vector3(-o * 1.7f, 0.4f), r * 0.16f, Ink.Golden, 0.5f, 0.5f);
                c.Bead(p + new Vector3(new Vector2(-o.Y, o.X) * 1.6f, 0.4f), r * 0.11f, Ink.Brown, 0.4f, 0.5f);
            }
        }

        readonly List<Cell> _cells = [];
        static readonly Ink _wall = new(0.74f, 0.74f, 0.56f);
    }

    /// <summary>A mold spreading from a spore: threads that grow at their tips, branch, and end in heads covered in chains of new spores.</summary>
    public sealed class Mycelium : Organism {
        public Mycelium(Vector2 position, float z) {
            Position = position;
            Z = z;
            _limit = 420;
            _nodes.Add(new Node { Width = 2.6f, Parent = -1 });
            int arms = 3 + Rng.Int(3);
            float turn = Rng.Angle();
            for (int i = 0; i < arms; i++) _tips.Add(new Tip { From = 0, Angle = turn + i * MathHelper.TwoPi / arms + Rng.Bell() * 0.3f, Order = 0, Width = 2.5f });
            float age = Rng.Range(200f, 420f);
            for (float t = 0f; t < age; t += 0.25f) Grow(0.25f);
        }

        const float Step = 9f;
        public override string Name => "Aspergillus";
        public override float GoodView => 340f;
        public override Vector2 Center => World.Home(Position + _look);

        struct Node {
            public Vector2 At, Way;
            public float Z, Width, Arc;
            public int Parent;
            public bool Branch;
        }
        sealed class Tip {
            public int From, Order;
            public float Angle, Grown, Width;
            public bool New = true;
        }
        struct Head {
            public int Node;
            public float Angle, Grown;
        }

        public override void Update(World w, float dt) => Grow(dt);

        void Grow(float dt) {
            for (int i = _tips.Count - 1; i >= 0; i--) {
                Tip t = _tips[i];
                t.Grown += dt * (t.Order == 0 ? 2.3f : 1.5f) / Step;
                if (t.Grown < 1f) continue;
                t.Grown = 0f;
                Node from = _nodes[t.From];
                t.Angle += Rng.Bell() * 0.13f;
                var dir = new Vector2(MathF.Cos(t.Angle), MathF.Sin(t.Angle));
                var node = new Node {
                    At = from.At + dir * Step,
                    Z = Math.Clamp(from.Z + Rng.Bell() * 1.6f, -24f, 24f),
                    Width = t.Width,
                    Arc = from.Arc + Step,
                    Parent = t.From,
                };
                node.Way = dir;
                node.Branch = t.New;
                // The thread bends smoothly through the last node, so its direction there is between the two pieces.
                if (!t.New) {
                    from.Way = Vector2.Normalize(from.Way + dir);
                    _nodes[t.From] = from;
                }
                t.New = false;
                _nodes.Add(node);
                t.From = _nodes.Count - 1;
                _reach = MathF.Max(_reach, node.At.Length());

                if (_nodes.Count > _limit || (t.Order > 0 && Rng.Next() < 0.035f)) {
                    if (_heads.Count < 11 && (_heads.Count == 0 || Rng.Next() < 0.6f)) {
                        _heads.Add(new Head { Node = t.From, Angle = t.Angle });
                        if (_heads.Count == 1) _look = node.At;
                    }
                    _tips.RemoveAt(i);
                    _ends.Add(t);
                } else if (Rng.Next() < (t.Order == 0 ? 0.17f : 0.06f) && t.Order < 3) {
                    float side = Rng.Next() < 0.5f ? 1f : -1f;
                    _tips.Add(new Tip { From = t.From, Angle = t.Angle + side * Rng.Range(0.7f, 1.25f), Order = t.Order + 1, Width = t.Width * Rng.Range(0.78f, 0.92f) });
                }
            }
            for (int i = 0; i < _heads.Count; i++) {
                Head h = _heads[i];
                h.Grown = MathF.Min(h.Grown + dt / 60f, 1f);
                _heads[i] = h;
            }
            // The heads stick out, and `Center` is on one of them.
            Radius = _reach + _look.Length() + 45f;
        }

        public override void Draw(Canvas c) {
            Vector3 o = c.At(Position, Z);
            Color color = _wall.WithAlpha(0.95f);
            var p = new Vector4(0.4f, 0.75f * _wall.Strength, 41f, 0.3f);
            c.Bead(o, 5.4f, _wall, 3f, 0.4f, 0.2f, 0.5f, 4);
            for (int i = 1; i < _nodes.Count; i++) {
                Node b = _nodes[i], a = _nodes[b.Parent];
                Vector3 pa = o + new Vector3(a.At, a.Z), pb = o + new Vector3(b.At, b.Z);
                if (MathF.Abs(pa.X) > c.HalfView.X + 40f || MathF.Abs(pa.Y) > c.HalfView.Y + 40f) continue;
                // A branch leaves its parent at an angle, so it starts with its own direction rather than the parent's.
                Vector2 way = b.Branch ? Vector2.Normalize(b.At - a.At) : a.Way;
                float wa = MathF.Min(a.Width, b.Width * 1.1f);
                Vector3 last = pa;
                Vector2 lastSide = new(-way.Y, way.X);
                float lastWidth = b.Branch ? b.Width * 0.4f : wa, lastK = 0f;
                int pieces = c.Detail > 1.3f ? 4 : 2;
                for (int j = 1; j <= pieces; j++) {
                    // The first piece of a branch is short and narrow, which keeps its corners inside the parent.
                    float k = b.Branch && j == 1 ? 0.2f : (float)j / pieces;
                    float k2 = k * k, k3 = k2 * k;
                    Vector2 at = (2f * k3 - 3f * k2 + 1f) * a.At + (k3 - 2f * k2 + k) * Step * way + (3f * k2 - 2f * k3) * b.At + (k3 - k2) * Step * b.Way;
                    Vector2 slope = (6f * k2 - 6f * k) * (a.At - b.At) + ((3f * k2 - 4f * k + 1f) * way + (3f * k2 - 2f * k) * b.Way) * Step;
                    slope.Normalize();
                    Vector3 next = o + new Vector3(at, MathHelper.Lerp(a.Z, b.Z, k));
                    var nextSide = new Vector2(-slope.Y, slope.X);
                    float width = MathHelper.Lerp(wa, b.Width, k);
                    c.Tube(Kind.Filament, last, next, lastSide, nextSide, lastWidth, width, a.Arc + Step * lastK, a.Arc + Step * k, 0f, 1f, color, p);
                    last = next;
                    lastSide = nextSide;
                    lastWidth = width;
                    lastK = k;
                }
                var side = new Vector2(-b.Way.Y, b.Way.X);
                if (c.Detail > 2f) {
                    float h = Rng.Hash(i), g = Rng.Hash(i + 5000);
                    float s = (h + c.Time * 0.05f * (0.4f + g)) % 1f;
                    c.Bead(Vector3.Lerp(pa, pb, s) + new Vector3(side * (g - 0.5f) * b.Width, 0f), 0.5f + g * 0.55f, Ink.Golden, 0.8f, 0.35f);
                    if (i % 3 == 0) c.Blob(Vector3.Lerp(pa, pb, 1f - s) + new Vector3(side * (0.5f - g) * b.Width * 0.6f, 0f), 2.6f, b.Width * 0.5f, b.Way, Ink.Water, -0.6f, 0f);
                }
            }
            foreach (Tip t in _tips) {
                Node a = _nodes[t.From];
                var dir = new Vector2(MathF.Cos(t.Angle), MathF.Sin(t.Angle));
                var side = new Vector2(-dir.Y, dir.X);
                Vector3 pa = o + new Vector3(a.At, a.Z), pb = pa + new Vector3(dir * Step * t.Grown, 0f);
                c.Tube(Kind.Filament, pa, pb, side, side, t.New ? t.Width * 0.4f : t.Width, t.Width * 0.94f, a.Arc, a.Arc + Step * t.Grown, 0f, 1f, color, p);
                c.Cap(pb, dir, t.Width * 0.94f, _wall, 0.4f, 0.75f);
            }
            foreach (Tip t in _ends) {
                Node a = _nodes[t.From];
                c.Cap(o + new Vector3(a.At, a.Z), a.Way, a.Width, _wall, 0.4f, 0.75f);
            }
            foreach (Head h in _heads) DrawHead(c, o, h);
        }

        void DrawHead(Canvas c, Vector3 o, Head h) {
            Node n = _nodes[h.Node];
            var dir = new Vector2(MathF.Cos(h.Angle), MathF.Sin(h.Angle));
            Vector3 at = o + new Vector3(n.At + dir * 6f, n.Z);
            float size = 8.5f * MathF.Sqrt(h.Grown);
            c.Bead(at, size, _wall, 3.2f * h.Grown, 0.45f, 0.35f, 0.4f, 9);
            int chains = 34;
            int spores = (int)(h.Grown * 7.99f);
            for (int i = 0; i < chains; i++) {
                float a = h.Angle + (i / (chains - 1f) - 0.5f) * 5.2f, lift = (Rng.Hash(i * 3 + h.Node) - 0.5f) * 1.5f;
                float cos = MathF.Cos(lift);
                var d = new Vector2(MathF.Cos(a), MathF.Sin(a)) * cos;
                float up = MathF.Sin(lift);
                c.Blob(at + new Vector3(d * (size + 2.6f), up * size), 3.1f * h.Grown, 1.25f * h.Grown, d / cos, _wall, 0.9f, 0.45f);
                for (int k = 0; k < spores; k++) {
                    float r = size + 6.6f + k * 3.2f;
                    float bend = (Rng.Hash(i + h.Node * 7) - 0.5f) * 0.03f * k * k * 0.4f;
                    var q = new Vector2(d.X - d.Y * bend, d.Y + d.X * bend);
                    c.Bead(at + new Vector3(q * r, up * r), 1.72f, _spore, 1.25f, 0.62f, 0.15f);
                }
            }
        }

        readonly List<Node> _nodes = [];
        readonly List<Tip> _tips = [];
        readonly List<Tip> _ends = [];
        readonly List<Head> _heads = [];
        readonly int _limit;
        Vector2 _look;
        float _reach;
        static readonly Ink _wall = new(0.76f, 0.76f, 0.64f), _spore = new(0.42f, 0.52f, 0.3f);
    }
}
