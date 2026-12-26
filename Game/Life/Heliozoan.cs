using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>A ball of foam with long stiff needles all around. It barely moves. What bumps into a needle sticks to it and gets reeled in.</summary>
    public sealed class Heliozoan : Organism {
        public Heliozoan(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _size = Rng.Range(21f, 34f);
            Radius = _size + 112f;
            _needles = new Needle[46];
            for (int i = 0; i < _needles.Length; i++) {
                float up = Rng.Range(-0.85f, 0.85f);
                _needles[i] = new Needle { Angle = (i + Rng.Range(-0.4f, 0.4f)) * MathHelper.TwoPi / _needles.Length, Up = up, Length = Rng.Range(62f, 108f), Phase = Rng.Next() * 20f };
            }
            _foam = new Vector4[44];
            for (int i = 0; i < _foam.Length; i++) {
                // Big bubbles right under the skin, small ones further in.
                float a = Rng.Angle(), r = i < 26 ? Rng.Range(0.8f, 0.88f) : Rng.Range(0f, 0.65f);
                if (i < 26) a = (i + Rng.Range(-0.2f, 0.2f)) * MathHelper.TwoPi / 26f;
                _foam[i] = new Vector4(MathF.Cos(a) * r, MathF.Sin(a) * r, Rng.Range(-0.5f, 0.5f), i < 26 ? Rng.Range(0.09f, 0.14f) : Rng.Range(0.06f, 0.15f));
            }
        }

        public override string Name => "Actinophrys sol";
        public override float GoodView => 230f;
        public override float Weight => 12f;
        public override void Outline(Contacts c) => c.Add(Position, _size, Z, _size);
        public override float Grip => 6f;

        /// <summary>It swells up around a big meal.</summary>
        float Swollen => MathF.Max(_size, _gut.Largest + 2f);

        struct Needle {
            public float Angle, Up, Length, Phase;
        }

        static bool Prey(Organism o) => o is Chlamydomonas or Euglena or SmallCiliate;
        public override bool Eats(Organism o) => Prey(o);
        protected override void Door(Organism prey, out Vector2 at, out Vector2 way) => Edge(prey, _size, out at, out way);
        public override void Digest(Organism prey) {
            base.Digest(prey);
            _gut.Add(prey, prey.Bite * 1.5f, 0f, 0f, 7f);
        }

        public override void Update(World w, float dt) {
            _time += dt;
            Heading += 0.012f * MathF.Sin(_time * 0.05f + _size) * dt;
            Position += (Direction * 0.7f + w.Flow(Position, Z) * 0.25f) * dt;
            _gut.Update(dt);
            Radius = Swollen + 112f;
            // It can wait for a very long time, so it goes hungry without dying.
            Energy = MathF.Max(Energy - dt / 700f, 0.1f);
            _look -= dt;
            if (_look > 0f) return;
            _look = 0.25f;
            if (Energy < 1.2f && w.Nearest(Position, Z, _size + 52f, 20f, Prey) is { } prey) prey.Captor = this;
            if (Energy > 1f && !w.InView(Position, 200f) && Rng.Next() < 0.01f && w.Room<Heliozoan>(8)) {
                Energy *= 0.5f;
                w.Add(new Heliozoan(World.Home(Position + Direction * _size * 2f), Z));
            }
        }

        public override void Draw(Canvas c) {
            Vector3 at = c.At(Position, Z);
            float size = Swollen;
            Span<Vector3> line = stackalloc Vector3[3];
            for (int i = 0; i < _needles.Length; i++) {
                ref Needle n = ref _needles[i];
                float a = Heading + n.Angle + 0.03f * MathF.Sin(_time * 0.4f + n.Phase), flat = MathF.Sqrt(1f - n.Up * n.Up);
                var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
                float bend = 2.5f * MathF.Sin(_time * 0.23f + n.Phase * 2f);
                float reach = (size + n.Length) * flat;
                line[0] = at + new Vector3(dir * size * 0.6f * flat, size * 0.5f * n.Up);
                line[1] = at + new Vector3(dir * (reach * 0.6f) + new Vector2(-dir.Y, dir.X) * bend, n.Up * 16f);
                line[2] = at + new Vector3(dir * reach, n.Up * 26f);
                c.Thread(line, 0.62f, 0.14f, Ink.Cytoplasm, 0.75f, 0.55f);
                // Grains travel along the needles.
                float k = (_time * 0.035f + n.Phase) % 1f;
                Vector3 p = k < 0.5f ? Vector3.Lerp(line[0], line[1], k * 2f) : Vector3.Lerp(line[1], line[2], k * 2f - 1f);
                c.Bead(p, 0.85f, Ink.Cytoplasm, 0.8f, 0.5f);
            }
            c.Bead(at, size, Ink.Cytoplasm, 3.4f, 0.62f, 0f, 0.55f, 5);
            c.Bead(at, size * 0.66f, _core, 1.8f, 0.7f, 0f, 0.8f, 11, 0.4f);
            float cos = MathF.Cos(Heading), sin = MathF.Sin(Heading);
            for (int i = 0; i < _foam.Length; i++) {
                Vector4 f = _foam[i];
                Vector3 p = at + new Vector3(f.X * cos - f.Y * sin, f.X * sin + f.Y * cos, f.Z) * size;
                c.Bead(p, f.W * size, Ink.Water, -0.7f, 0f);
                c.Bead(p, f.W * size, Ink.Cytoplasm, 0.35f, 0.3f, 1f);
            }
            for (int i = 0; i < _gut.Count; i++) {
                if (!_gut.Get(i, 0f, out _, out _, out float r)) continue;
                float a = Heading + i * 2.4f, off = Math.Clamp(size * 0.94f - r, 0f, size * 0.45f);
                _gut.Draw(c, i, at + new Vector3(MathF.Cos(a), MathF.Sin(a), 0.2f) * off, Direction, size * 0.9f);
            }
            // The vacuole that pumps water out bulges through the skin before it empties.
            float fill = _time * 0.028f % 1f;
            Vector3 v = at + new Vector3(MathF.Cos(Heading + 1f), MathF.Sin(Heading + 1f), 0.1f) * (size * 0.96f);
            float vr = size * 0.3f * MathF.Sqrt(fill) * MathF.Min((1f - fill) * 30f, 1f);
            c.Bead(v, vr, Ink.Water, -1.2f * fill, 0f);
            c.Bead(v, vr, Ink.Cytoplasm, 0.4f, 0.3f, 1f);
        }

        readonly Needle[] _needles;
        readonly Vector4[] _foam;
        readonly Gut _gut = new();
        readonly float _size;
        float _time, _look;
        static readonly Ink _core = new(0.62f, 0.62f, 0.52f);
    }
}
