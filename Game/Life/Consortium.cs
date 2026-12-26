using System;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// Bacteria that live together along the edge of the debris. Each green barrel is a bundle of rods that need light, wrapped around
    /// one that swims for all of them. The clear ones store grains of sulfur.
    /// </summary>
    public sealed class Consortium : Organism {
        public Consortium(Clump on) {
            _on = on;
            float a = Rng.Angle(), far = on.Radius * 0.62f;
            _offset = new Vector2(MathF.Cos(a), MathF.Sin(a)) * far;
            _out = MathF.Atan2(_offset.Y, _offset.X);
            _turned = on.Heading;
            Z = Math.Clamp(on.Z * 0.6f, -20f, 20f);
            Radius = 90f;
            for (int i = 0; i < _barrels.Length; i++) {
                Vector2 at = Edge(far, 58f, MathF.Abs(Rng.Bell()) * 13f - 1f);
                _barrels[i] = new Barrel { At = at, Home = at, Z = Rng.Bell() * 2.6f, Angle = Rng.Angle(), Roll = Rng.Angle(), Rest = Rng.Range(0f, 40f), Size = Rng.Range(0.85f, 1.15f), Rows = Rng.Next() < 0.16f ? 4 : 2 };
            }
            for (int i = 0; i < _sulfur.Length; i++) {
                // They hang around in small groups.
                Vector2 at = i % 4 == 0 ? Edge(far, 60f, 8f + 26f * Rng.Next()) : _sulfur[i - i % 4].At + Rng.Disc() * 17f;
                _sulfur[i] = new Sulfur { At = at, Z = Rng.Bell() * 3f, Size = Rng.Range(2.7f, 4.1f), Seed = Rng.Int(900), Twin = Rng.Next() < 0.35f, Angle = Rng.Angle() };
            }
            for (int i = 0; i < _mat.Length; i++) {
                float d = Rng.Next();
                Vector2 at = Edge(far, 62f, -11f + 19f * d * d);
                _mat[i] = new Vector4(at.X, at.Y, Rng.Bell() * 3f, 0.35f + 0.9f * MathF.Pow(Rng.Next(), 3f));
            }
            for (int i = 0; i < _slime.Length; i++) {
                Vector2 at = Edge(far, 60f, Rng.Range(-9f, 2f));
                _slime[i] = new Vector4(at.X, at.Y, Rng.Bell() * 2f, Rng.Range(4f, 8.5f));
            }
            Follow();
        }

        /// <summary>A place along the edge of the debris, from the middle of the group.</summary>
        Vector2 Edge(float far, float along, float beyond) {
            float a = _out + Rng.Bell() * along * 0.6f / MathF.Max(far, 20f), ripple = 2.5f * MathF.Sin(a * 9f);
            return new Vector2(MathF.Cos(a), MathF.Sin(a)) * (far + beyond + ripple) - _offset;
        }

        struct Barrel {
            public Vector2 At, Home;
            public float Z, Angle, Roll, Rest, Speed, Size;
            /// <summary>It has twice as many when it's about to divide.</summary>
            public int Rows;
        }
        struct Sulfur {
            public Vector2 At;
            public float Z, Size, Angle;
            public int Seed;
            public bool Twin;
        }

        public override string Name => "Chlorochromatium and sulfur bacteria";
        public override float GoodView => 95f;
        /// <summary>They let go when the glass shakes, then find their way back.</summary>
        public override void Tapped(World w) {
            foreach (ref Barrel b in _barrels.AsSpan()) {
                b.Rest = 0f;
                b.Angle = _out + Rng.Bell() * 1.1f;
                b.Speed = Rng.Range(20f, 60f);
            }
            w.Say(Cue.Twitch, Position, Z, 0.5f);
        }

        public override void Update(World w, float dt) {
            _time += dt;
            Follow();
            Vector2 light = World.Delta(Position, w.Light);
            // The ones that end up in the dark swim to the light, when it isn't too far.
            bool dark = w.Spot > 0f && light.Length() < w.Spot + 260f;
            light = Back(light);
            float widest = 0f;
            for (int i = 0; i < _barrels.Length; i++) {
                ref Barrel b = ref _barrels[i];
                b.Rest -= dt;
                Vector2 home = b.Home - b.At;
                if (dark && Vector2.Distance(b.Home, light) > w.Spot * 0.85f) {
                    float a = Rng.Hash(i * 17 + 3) * MathHelper.TwoPi, reach = w.Spot * 0.85f * MathF.Sqrt(Rng.Hash(i * 29 + 11));
                    home = light + new Vector2(MathF.Cos(a), MathF.Sin(a)) * reach - b.At;
                }
                float far = home.Length();
                widest = MathF.Max(widest, b.At.Length());
                bool strayed = far > 25f;
                if (strayed) b.Rest = MathF.Min(b.Rest, i % 9 * 0.6f);
                bool swims = b.Rest < 0f;
                if (swims) {
                    // It wanders off, turns around, and holds on again when it's back.
                    float turn = MathHelper.WrapAngle(MathF.Atan2(home.Y, home.X) - b.Angle);
                    b.Angle += (Rng.Bell() * 9f + (b.Rest < -3f ? Math.Clamp(turn, -1f, 1f) * 3.5f : 0f)) * dt;
                    if (b.Rest < -4f && far < 2.5f) b.Rest = Rng.Range(8f, 60f);
                } else {
                    b.Angle += 0.25f * MathF.Sin(_time * 1.3f + i * 2.1f) * dt;
                }
                b.Speed = Microscope.Approach(b.Speed, swims ? strayed ? 24f : 11f : 0f, b.Speed > 12f ? 1.8f : 5f, dt);
                b.Roll += (swims ? 5f : 0.15f) * dt;
                b.At += new Vector2(MathF.Cos(b.Angle), MathF.Sin(b.Angle)) * (b.Speed * dt);
            }
            Radius = 90f + widest;
        }
        void Follow() {
            Heading = _on.Heading - _turned;
            Position = World.Home(_on.Position + Turn(_offset));
        }
        Vector2 Turn(Vector2 p) {
            Vector2 u = Direction;
            return new Vector2(p.X * u.X - p.Y * u.Y, p.X * u.Y + p.Y * u.X);
        }

        Vector2 Back(Vector2 p) {
            Vector2 u = Direction;
            return new Vector2(p.X * u.X + p.Y * u.Y, p.Y * u.X - p.X * u.Y);
        }

        public override void Draw(Canvas c) {
            Vector3 origin = c.At(Position, Z);
            for (int i = 0; i < _slime.Length; i++) {
                Vector4 g = _slime[i];
                float a = i * 1.9f + Heading;
                c.Blob(origin + new Vector3(Turn(new Vector2(g.X, g.Y)), g.Z), g.W * 1.3f, g.W * 0.85f, new Vector2(MathF.Cos(a), MathF.Sin(a)), i % 3 == 0 ? Ink.Olive : Ink.Golden, 1.6f, 0.42f, 0f, 0.98f, i & 31, 0.15f);
            }
            for (int i = 0; i < _mat.Length; i++) {
                Vector4 g = _mat[i];
                if (g.W * c.Detail < 0.8f) continue;
                c.Bead(origin + new Vector3(Turn(new Vector2(g.X, g.Y)), g.Z), g.W, i % 7 == 0 ? Ink.Rust : i % 3 == 0 ? Ink.Olive : Ink.Golden, 0.9f, 0.5f, 0f, 0.6f, i & 31, 0.7f);
            }
            foreach (ref Barrel b in _barrels.AsSpan()) Draw(c, origin, b);
            for (int i = 0; i < _sulfur.Length; i++) Draw(c, origin, _sulfur[i], i);
        }

        void Draw(Canvas c, Vector3 origin, in Barrel b) {
            Vector3 at = origin + new Vector3(Turn(b.At), b.Z);
            float a = b.Angle + Heading, half = 0.5f * b.Rows;
            var way = new Vector2(MathF.Cos(a), MathF.Sin(a));
            var side = new Vector2(-way.Y, way.X);
            if (c.Detail < 3f) {
                c.Blob(at, (half + 0.95f) * b.Size, 1.35f * b.Size, way, _rod, 1.4f, 0.85f);
                return;
            }
            c.Blob(at, (half + 0.6f) * b.Size, 0.8f * b.Size, way, Ink.Cytoplasm, 0.8f, 0.3f);
            for (int row = 0; row < b.Rows; row++) {
                // Two that are about to come apart leave a gap in the middle.
                float along = (row - half + 0.5f) * 1.75f + (b.Rows > 2 ? (row < half ? -0.2f : 0.2f) : 0f);
                for (int k = 0; k < 6; k++) {
                    (float sin, float cos) = MathF.SinCos(b.Roll + k * MathHelper.TwoPi / 6f + row * 0.35f);
                    c.Blob(at + new Vector3((way * (along + 0.12f * MathF.Sin(k * 2.3f + row)) + side * (cos * 0.95f)) * b.Size, sin * 0.6f), 0.98f * b.Size, 0.5f * b.Size, way, _rod, 1.15f, 0.46f, 0.3f, 0.1f, k);
                }
            }
        }

        void Draw(Canvas c, Vector3 origin, in Sulfur s, int n) {
            float a = s.Angle + Heading + 0.3f * MathF.Sin(_time * 0.23f + s.Seed);
            var drift = new Vector2(MathF.Sin(_time * 0.31f + s.Seed), MathF.Cos(_time * 0.23f + s.Seed * 1.7f)) * 1.6f;
            Vector3 at = origin + new Vector3(Turn(s.At) + drift, s.Z);
            var apart = new Vector3(MathF.Cos(a), MathF.Sin(a), 0f) * (s.Size * 0.62f);
            for (int half = 0; half < (s.Twin ? 2 : 1); half++) {
                Vector3 p = s.Twin ? at + apart * (half * 2f - 1f) : at;
                float r = s.Size * (s.Twin ? 0.86f : 1f);
                c.Bead(p, r, _cell, 1.5f, 0.14f, 0.35f);
                if (r * c.Detail < 3f) {
                    c.Bead(p, r * 0.7f, _grain, 1.4f, 0.7f);
                    continue;
                }
                int grains = 4 + (s.Seed + half) % 4;
                float turn = _time * 0.35f * (n % 2 == 0 ? 1f : -1f) + s.Seed;
                for (int i = 0; i < grains; i++) {
                    float h = 1f - 2f * (i + 0.5f) / grains, o = MathF.Sqrt(1f - h * h), q = i * 2.4f + turn, size = r * (0.2f + 0.13f * Rng.Hash(s.Seed + i * 7 + half));
                    var d = new Vector3(MathF.Cos(q) * o, h, 0.4f * MathF.Sin(q) * o) * (r * 0.6f);
                    c.Bead(p + d, size, _grain, 2.6f, 0.85f, 0.2f);
                    // The grains bend light so much that their middle shines.
                    c.Bead(p + d, size * 0.45f, Ink.Water, 1.2f, -0.35f);
                }
            }
        }

        readonly Clump _on;
        readonly Vector2 _offset;
        readonly float _turned, _out;
        readonly Barrel[] _barrels = new Barrel[54];
        readonly Sulfur[] _sulfur = new Sulfur[17];
        readonly Vector4[] _mat = new Vector4[620];
        readonly Vector4[] _slime = new Vector4[26];
        float _time;
        static readonly Ink _cell = new(0.78f, 0.66f, 0.6f), _grain = new(0.96f, 0.5f, 0.05f), _rod = new(0.36f, 0.68f, 0.04f);
    }
}
