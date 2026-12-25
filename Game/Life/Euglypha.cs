using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>An amoeba in a glass vase that it builds out of hundreds of little plates. Thin threads come out of the opening and pull it along.</summary>
    public sealed class Euglypha : Organism {
        public Euglypha(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _length = Rng.Range(66f, 98f);
            _seed = Rng.Next() * 20f;
            Radius = _length * 1.2f;
            _body.Flatness = 0.85f;
            for (int i = 0; i < _threads.Length; i++) _threads[i] = new Vector3(Rng.Range(-0.9f, 0.9f), Rng.Next(), Rng.Range(0.35f, 0.8f));
            Shape();
        }
        public override string Name => "Euglypha";
        public override float GoodView => 150f;
        public override float Weight => 2f;
        public override void Outline(Contacts c) => c.Add(_body);
        public override Vector2 Mouth => World.Home(_body.Spine[0]);
        public override float Grip => 3f;
        protected override void Door(Organism prey, out Vector2 at, out Vector2 way) {
            way = _body.Forward[0];
            at = Mouth + way * prey.HalfLength;
        }
        static bool Prey(Organism o) => o is Chlamydomonas;
        public override bool Eats(Organism o) => Prey(o);
        public override void Digest(Organism prey) {
            base.Digest(prey);
            _gut.Add(prey, 6f, 0.42f, Rng.Range(-0.4f, 0.4f), 5f);
        }

        public override void Update(World w, float dt) {
            _time += dt;
            _gut.Update(dt);
            // It seals its vase and waits when there's nothing to eat.
            Energy = MathF.Max(Energy - dt / 800f, 0.1f);
            Heading += (MathF.Sin(_time * 0.05f + _seed) * 0.06f + MathF.Sin(_time * 0.021f + _seed * 2f) * 0.05f) * dt;
            Position += (Direction * (1.8f + 1.3f * MathF.Sin(_time * 0.5f + _seed)) + w.Flow(Position, Z) * 0.1f) * dt;
            for (int i = 0; i < _threads.Length; i++) {
                _threads[i].Y += dt / 16f;
                if (_threads[i].Y > 1f) _threads[i] = new Vector3(Rng.Range(-0.9f, 0.9f), 0f, Rng.Range(0.35f, 0.8f));
            }
            Shape();
            _look -= dt;
            if (_look > 0f) return;
            _look = 0.5f;
            Energy = MathF.Min(Energy + 0.01f * w.Plankton.Eat(Mouth, Z, _length * 0.5f), 1.3f);
            if (Energy < 1.2f && w.Nearest(Mouth, Z, _length * 0.5f, 16f, Prey) is { } prey) prey.Captor = this;
            if (Energy > 1f && !w.InView(Position, 100f) && Rng.Next() < 0.01f && w.Room<Euglypha>(14)) {
                Energy *= 0.5f;
                w.Add(new Euglypha(World.Home(Position + Direction * _length), Z));
            }
        }
        public override void Carried() => Shape();

        void Shape() {
            _body.Bend(Position, Heading, _length, 0f);
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i], end = Math.Clamp((s - 0.62f) / 0.38f, 0f, 1f);
                float wide = 0.4f + 0.6f * MathF.Pow(MathF.Sin(MathF.Min(s / 0.62f, 1f) * MathHelper.PiOver2), 1.3f);
                _body.Width[i] = MathF.Max(_length * 0.255f * wide * MathF.Sqrt(MathF.Max(1f - end * end, 0f)), 0.1f);
                _body.Depth[i] = Z;
            }
        }

        public override void Draw(Canvas c) {
            Span<Vector3> p = stackalloc Vector3[8];
            Vector2 f = _body.Forward[0], n = new(-f.Y, f.X);
            for (int i = 0; i < _threads.Length; i++) {
                Vector3 t = _threads[i];
                float reach = MathF.Sin(MathF.PI * MathF.Min(t.Y, 0.999f)) * t.Z * _length, a = t.X;
                if (reach < 2f) continue;
                Vector3 at = _body.On(c, 0.01f, t.X * 0.5f, 0f);
                for (int k = 0; k < p.Length; k++) {
                    p[k] = at;
                    at += new Vector3((f * MathF.Cos(a) + n * MathF.Sin(a)) * (reach / 7f), 0f);
                    a += 0.12f * MathF.Sin(k + i * 2f + _time * 0.3f);
                }
                c.Thread(p, 0.9f, 0.2f, Ink.Cytoplasm, 0.9f, 0.6f);
            }
            // The body hangs in the back of the vase, with the nucleus at the far end.
            for (int i = 0; i < 9; i++) {
                float s = 0.2f + i * 0.072f, r = _body.WidthAt(s) * (0.55f + 0.03f * i);
                c.Blob(_body.On(c, s, 0.08f * MathF.Sin(i * 2f + _seed), 0f), r * 1.15f, r, f, i % 3 == 1 ? Ink.Olive : Ink.Cytoplasm, 1.2f, 0.24f, 0f, 0.8f, i, 0.4f);
            }
            int seed = (int)(_seed * 100f);
            for (int i = 0; i < 34; i++) {
                float s = 0.3f + 0.5f * Rng.Hash(seed + i * 4), r = 0.8f + 2.4f * MathF.Pow(Rng.Hash(seed + i * 4 + 1), 3f);
                Vector3 at = _body.Within(c, s, Rng.Hash(seed + i * 4 + 2) * 1.5f - 0.75f, Rng.Hash(seed + i * 4 + 3) - 0.5f, ref r);
                c.Bead(at, r, i % 3 == 0 ? Ink.Golden : i % 3 == 1 ? Ink.Lime : Ink.Olive, 1.1f, 0.7f, 0f, 0.4f, i);
            }
            float core = _length * 0.1f;
            Vector3 nucleus = _body.Within(c, 0.8f, 0f, 0f, ref core);
            c.Bead(nucleus, core, Ink.Cytoplasm, 1.3f, 0.4f, 0f, 0.4f, 3);
            c.Bead(nucleus, core * 0.45f, Ink.Olive, 1f, 0.5f);
            _gut.Draw(c, _body, 0.6f);

            _body.Skin(c, Kind.Filament, _glass, 0.2f, 0.28f, 1e6f, 0.25f, 0.2f);
            if (c.Detail < 1.6f) return;
            // The plates overlap like shingles, in rows that wind around.
            const int tiers = 15, around = 8;
            for (int i = 0; i < tiers; i++) {
                float s = 0.035f + 0.92f * i / tiers, size = _length * 0.043f;
                for (int k = 0; k < around; k++) {
                    float a = (k + 0.5f * (i & 1) + 0.25f) / around * MathF.PI - MathHelper.PiOver2;
                    c.Blob(_body.On(c, s, MathF.Sin(a) * 0.96f, MathF.Cos(a) * 0.35f), size * 1.3f, size * MathF.Max(MathF.Cos(a), 0.3f), f, _glass, 1.2f, 0.8f, 1f);
                }
            }
            // Teeth around the opening.
            for (int k = -2; k <= 2; k++) c.Blob(_body.On(c, 0.004f, k * 0.42f, 0f) + new Vector3(f * 1.2f, 0f), 2.1f, 0.9f, f, _glass, 1f, 1f);
        }

        readonly Body _body = new(30);
        readonly Gut _gut = new();
        readonly Vector3[] _threads = new Vector3[7];
        readonly float _length, _seed;
        float _time, _look;
        static readonly Ink _glass = new(0.72f, 0.7f, 0.56f);
    }
}
