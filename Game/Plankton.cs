using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>The small stuff: bacteria that swim on their own, and specks that only drift.</summary>
    public sealed class Plankton {
        public enum Shape : byte { Rod, Pair, Spiral, Sphere, Speck, Flake }

        struct Item {
            public Vector2 Position, Velocity;
            public float Z, Angle, Spin, Size, Speed, Timer, Seed;
            public Shape Shape;
            public byte Tint;
            public bool Dead;
        }

        const int Bacteria = 4200;
        const int Specks = 3600;
        const int Slices = 8;

        static readonly Ink[] Tints = [
            new(0.86f, 0.85f, 0.82f), new(0.8f, 0.8f, 0.74f), new(0.55f, 0.42f, 0.2f), new(0.68f, 0.5f, 0.12f), new(0.36f, 0.56f, 0.12f), new(0.16f, 0.13f, 0.1f),
        ];

        public int Alive { get; private set; }

        public void Fill(World w) {
            for (int i = 0; i < _items.Length; i++) {
                ref Item b = ref _items[i];
                b.Position = new Vector2(Rng.Next(), Rng.Next()) * World.Size;
                b.Z = Rng.Range(-World.Depth, World.Depth);
                b.Angle = Rng.Angle();
                b.Spin = Rng.Range(-1f, 1f);
                b.Seed = Rng.Next();
                b.Timer = Rng.Range(0f, 3f);
                if (i < Bacteria) {
                    b.Dead = Rng.Next() < 0.25f;
                    if (!b.Dead) Alive++;
                    float kind = Rng.Next();
                    b.Shape = kind < 0.6f ? Shape.Rod : kind < 0.75f ? Shape.Pair : kind < 0.85f ? Shape.Spiral : Shape.Sphere;
                    b.Size = Rng.Range(0.8f, 1.25f);
                    b.Speed = b.Shape == Shape.Sphere ? 0f : b.Shape == Shape.Spiral ? Rng.Range(14f, 30f) : Rng.Next() < 0.35f ? 0f : Rng.Range(6f, 20f);
                    b.Tint = 0;
                    if (Rng.Next() < 0.45f) NearDebris(w, ref b);
                } else {
                    float big = Rng.Next();
                    b.Shape = Rng.Next() < 0.5f ? Shape.Speck : Shape.Flake;
                    b.Size = 0.35f + 0.8f * Rng.Next() + 3.2f * MathF.Pow(big, 9f);
                    b.Tint = (byte)(Rng.Next() < 0.6f ? Rng.Int(2) : Rng.Int(Tints.Length));
                }
            }
        }
        static void NearDebris(World w, ref Item b) {
            Organism o = w.Organisms[Rng.Int(w.Organisms.Count)];
            if (o is not Clump) return;
            b.Position = World.Home(o.Position + Rng.Disc() * o.Radius * 1.6f);
            b.Z = Math.Clamp(o.Z + Rng.Bell() * 12f, -World.Depth, World.Depth);
        }

        /// <summary>Removes the bacteria that are within reach and returns how many there were.</summary>
        public int Eat(Vector2 at, float z, float reach) {
            int eaten = 0;
            for (int i = 0; i < Bacteria; i++) {
                ref Item b = ref _items[i];
                if (b.Dead) continue;
                float dx = b.Position.X - at.X, dy = b.Position.Y - at.Y;
                if (dx * dx + dy * dy > reach * reach || MathF.Abs(b.Z - z) > 16f) continue;
                eaten++;
                b.Dead = true;
            }
            Alive -= eaten;
            return eaten;
        }

        /// <summary>One more bacterium, where there's something to eat.</summary>
        public void Bloom(Vector2 at, float z) {
            if (!Free(out int i)) return;
            int parent = Rng.Int(Bacteria);
            Divide(ref _items[i], _items[parent]);
            _items[i].Position = at;
            _items[i].Z = Math.Clamp(z, -World.Depth, World.Depth);
        }
        bool Free(out int i) {
            for (int n = 0; n < Bacteria; n++) {
                _free = (_free + 1) % Bacteria;
                if (!_items[_free].Dead) continue;
                i = _free;
                return true;
            }
            i = -1;
            return false;
        }
        void Divide(ref Item b, in Item parent) {
            b = parent;
            b.Dead = false;
            b.Seed = Rng.Next();
            b.Angle += MathF.PI + Rng.Bell() * 0.3f;
            b.Position = World.Home(parent.Position - new Vector2(MathF.Cos(parent.Angle), MathF.Sin(parent.Angle)) * (2.4f * parent.Size));
            Alive++;
        }
        void Grow(World w, float dt) {
            // They double quickly while there's room, and what died lately makes more room.
            float most = Bacteria * (0.72f + 0.28f * w.Nutrients);
            _births += dt * Alive * 0.011f * MathF.Max(1f - Alive / most, 0f) + dt * 0.2f;
            while (_births >= 1f) {
                _births -= 1f;
                if (!Free(out int i)) return;
                for (int tries = 0; tries < 20; tries++) {
                    int parent = Rng.Int(Bacteria);
                    if (_items[parent].Dead) continue;
                    Divide(ref _items[i], _items[parent]);
                    break;
                }
            }
        }

        public void Update(World w, float dt, Vector2 camera, Vector2 halfView) {
            halfView = Vector2.Max(halfView, new Vector2(20f));
            _slice = (_slice + 1) % Slices;
            Grow(w, dt);
            for (int i = 0; i < _items.Length; i++) {
                ref Item b = ref _items[i];
                if (b.Dead) continue;
                Vector2 d = World.Delta(camera, b.Position);
                bool near = MathF.Abs(d.X) < halfView.X + 60f && MathF.Abs(d.Y) < halfView.Y + 60f;
                if (near) Step(w, ref b, dt, w.FlowInView(d, halfView));
                else if (i % Slices == _slice) Step(w, ref b, dt * Slices, Vector2.Zero);
            }
        }
        static void Step(World w, ref Item b, float dt, Vector2 v) {
            // Small things get pushed around more by the water's molecules.
            float jitter = 1.5f / MathF.Sqrt(b.Size) * MathF.Sqrt(dt);
            b.Angle += Rng.Bell() * jitter * 0.5f + b.Spin * dt * 0.15f;
            if (b.Speed > 0f) {
                b.Timer -= dt;
                if (b.Timer < 0f) {
                    // Run and tumble.
                    b.Angle += Rng.Bell() * 2.2f;
                    b.Timer = Rng.Range(0.4f, 2.6f);
                    b.Spin = Rng.Range(-3f, 3f);
                }
                v += new Vector2(MathF.Cos(b.Angle), MathF.Sin(b.Angle)) * b.Speed;
                b.Z += MathF.Sin(b.Seed * 40f + w.Time * 0.3f) * b.Speed * 0.1f * dt;
                if (MathF.Abs(b.Z) > World.Depth) b.Z = MathF.Sign(b.Z) * World.Depth;
            }
            b.Position = World.Home(b.Position + v * dt + new Vector2(Rng.Bell(), Rng.Bell()) * jitter);
        }

        public void Draw(Canvas c) {
            for (int i = 0; i < _items.Length; i++) if (Shows(c, _items[i])) Draw(c, _items[i]);
        }
        static bool Shows(Canvas c, in Item b) => !b.Dead && b.Size * c.Detail >= 0.16f && c.Visible(b.Position, b.Size * 7f, b.Z);
        static void Draw(Canvas c, in Item b) {
            Vector3 at = c.At(b.Position, b.Z);
            var axis = new Vector2(MathF.Cos(b.Angle), MathF.Sin(b.Angle));
            Ink ink = Tints[b.Tint];
            switch (b.Shape) {
                case Shape.Rod:
                    c.Blob(at, 1.75f * b.Size, 0.62f * b.Size, axis, ink, 0.75f, 1.3f);
                    break;
                case Shape.Pair: {
                    var o = new Vector3(axis * 1.5f * b.Size, 0f);
                    c.Blob(at + o, 1.55f * b.Size, 0.62f * b.Size, axis, ink, 0.75f, 1.3f);
                    c.Blob(at - o, 1.55f * b.Size, 0.62f * b.Size, new Vector2(MathF.Cos(b.Angle + 0.3f), MathF.Sin(b.Angle + 0.3f)), ink, 0.75f, 1.3f);
                    break;
                }
                case Shape.Sphere:
                    c.Bead(at, 0.75f * b.Size, ink, 0.85f, 1.3f);
                    if (b.Seed > 0.3f) c.Bead(at + new Vector3(axis * 1.35f * b.Size, 0f), 0.75f * b.Size, ink, 0.85f, 1.3f);
                    break;
                case Shape.Spiral: {
                    if (c.Detail < 1.2f) {
                        c.Blob(at, 5f * b.Size, 0.5f, axis, ink, 0.4f, 0.8f);
                        break;
                    }
                    Span<Vector3> p = stackalloc Vector3[15];
                    var side = new Vector2(-axis.Y, axis.X);
                    for (int k = 0; k < p.Length; k++) {
                        float s = k / (p.Length - 1f) - 0.5f;
                        p[k] = at + new Vector3(axis * s * 13f * b.Size + side * MathF.Sin(s * 19f - c.Time * 14f + b.Seed * 9f) * 1.05f, 0f);
                    }
                    c.Thread(p, 0.42f, 0.34f, ink, 1.2f, 1.6f);
                    break;
                }
                case Shape.Speck:
                    c.Blob(at, b.Size, b.Size * (0.55f + b.Seed * 0.4f), axis, ink, 0.35f + b.Size * 0.4f, 0.7f, 0f, 0.6f, (int)(b.Seed * 60f));
                    break;
                default:
                    c.Blob(at, b.Size * 1.3f, b.Size * 0.5f, axis, ink, 0.4f + b.Size * 0.3f, 0.5f, b.Seed * 0.7f, 0.8f, (int)(b.Seed * 60f));
                    break;
            }
        }

        /// <summary>The one under the finger if it's a better match than `least`, or null.</summary>
        internal Mote Find(Canvas c, Probe p, ref float least) {
            int best = -1;
            for (int i = 0; i < _items.Length; i++) {
                ref Item b = ref _items[i];
                // Less than that is only a dot.
                if (!Shows(c, b) || b.Size * 800f < c.Span) continue;
                p.Start(true);
                Draw(c, b);
                float cost = p.Cost + World.Small(c, b.Size);
                if (!p.Hit || cost >= least) continue;
                least = cost;
                best = i;
            }
            if (best < 0) return null;
            Item found = _items[best];
            // Someone else gets its place once it's dead.
            return new Mote(Labels[(int)found.Shape], found.Size * 3f, () => _items[best].Dead || _items[best].Seed != found.Seed ? null : new Vector3(_items[best].Position, _items[best].Z));
        }
        static readonly string[] Labels = ["Rod-shaped bacterium", "Pair of bacteria", "Spiral bacterium", "Round bacteria", "Speck of debris", "Flake of debris"];

        readonly Item[] _items = new Item[Bacteria + Specks];
        int _slice, _free;
        float _births;
    }
}
