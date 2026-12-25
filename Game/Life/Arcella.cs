using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>An amoeba that carries a round shell, clear when it's young and brown when it's old. It creeps on clear fingers that reach out from under the edge.</summary>
    public sealed class Arcella : Organism {
        public Arcella(Vector2 position, float z, float age) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _size = Rng.Range(26f, 40f);
            _age = age;
            Radius = _size * 1.8f;
            _seed = Rng.Next() * 20f;
            for (int i = 0; i < _fingers.Length; i++) _fingers[i] = new Finger { Angle = Rng.Range(-1.2f, 1.2f), Phase = Rng.Next(), Length = Rng.Range(0.5f, 0.9f) };
        }

        public override string Name => "Arcella";
        public override float GoodView => 170f;
        public override float Weight => 12f;
        public override void Outline(Contacts c) => c.Add(Position, _size, Z, _size * 0.45f);

        struct Finger {
            public float Angle, Phase, Length;
        }

        static bool Prey(Organism o) => o is Chlamydomonas;
        public override bool Eats(Organism o) => Prey(o);
        public override float Grip => 3f;
        protected override void Door(Organism prey, out Vector2 at, out Vector2 way) => Edge(prey, _size, out at, out way);
        public override void Digest(Organism prey) {
            base.Digest(prey);
            _gut.Add(prey, prey.Bite * 1.3f, 0f, 0f, 6f);
        }

        public override void Update(World w, float dt) {
            _time += dt;
            _age = MathF.Min(_age + dt / 2400f, 1f);
            _gut.Update(dt);
            // It can wait for a very long time, so it goes hungry without dying.
            Energy = MathF.Max(Energy - dt / 900f, 0.1f);
            Heading += (MathF.Sin(_time * 0.06f + _seed) * 0.05f + MathF.Sin(_time * 0.023f + _seed * 2f) * 0.05f) * dt;
            Position += (Direction * (2.2f + 1.4f * MathF.Sin(_time * 0.4f + _seed)) + w.Flow(Position, Z) * 0.08f) * dt;
            for (int i = 0; i < _fingers.Length; i++) {
                ref Finger f = ref _fingers[i];
                f.Phase += dt / 11f;
                if (f.Phase > 1f) f = new Finger { Angle = Rng.Range(-1.2f, 1.2f), Length = Rng.Range(0.5f, 0.9f) };
            }
            _look -= dt;
            if (_look > 0f) return;
            _look = 0.5f;
            Energy = MathF.Min(Energy + 0.006f * w.Plankton.Eat(Position, Z, _size), 1.3f);
            if (Energy < 1.2f && w.Nearest(Position, Z, _size * 1.2f, 16f, Prey) is { } prey) prey.Captor = this;
            if (Energy > 1f && !w.InView(Position, 100f) && Rng.Next() < 0.01f && w.Room<Arcella>(9)) {
                Energy *= 0.5f;
                w.Add(new Arcella(World.Home(Position - Direction * _size * 1.6f), Z, 0f));
            }
        }

        public override void Draw(Canvas c) {
            Vector3 at = c.At(Position, Z);
            // The part that touches the glass, with its fingers.
            _foot[0] = new Vector4(0f, 0f, _size * 0.5f, 0f);
            for (int i = 0; i < _fingers.Length; i++) {
                Finger f = _fingers[i];
                float a = Heading + f.Angle, l = MathF.Sin(MathF.PI * f.Phase) * f.Length * _size;
                var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
                _foot[1 + i * 2] = new Vector4(dir * (_size * 0.5f + l * 0.35f), _size * 0.16f, 0f);
                _foot[2 + i * 2] = new Vector4(dir * (_size * 0.5f + l), _size * 0.14f, 0f);
            }
            c.Amoeba(at - new Vector3(0f, 0f, 1f), _size * 2.4f, Ink.Cytoplasm, new Vector4(0.3f, 0.6f, _time * 0.004f, _seed), _foot);
            // The body inside doesn't fill the shell, and hangs on to it with threads.
            float r = _size * 0.78f;
            c.Bead(at, r, Ink.Olive, 2.2f, 0.45f, 0f, 0.7f, 7, 0.75f);
            for (int i = 0; i < 26; i++) {
                float a = Heading + i * 2.4f, k = MathF.Sqrt(0.22f + 0.7f * Rng.Hash(i * 19 + (int)(_seed * 40f)));
                float s = _size * (0.03f + 0.075f * Rng.Hash(i * 37 + 5));
                Vector3 p = at + new Vector3(MathF.Cos(a) * k * r, MathF.Sin(a) * k * r, 1f);
                if (i % 3 != 0) {
                    c.Bead(p, s, i % 3 == 1 ? Ink.Golden : Ink.Olive, 1.6f, 0.7f, 0f, 0.4f, i);
                    continue;
                }
                c.Bead(p, s * 1.3f, Ink.Water, -0.9f, 0f);
                c.Bead(p, s * 1.3f, Ink.Cytoplasm, 0.4f, 0.3f, 1f);
            }
            for (int i = 0; i < _gut.Count; i++) {
                if (!_gut.Get(i, 0f, out _, out _, out _)) continue;
                float a = Heading + i * 2.4f + 1f;
                _gut.Draw(c, i, at + new Vector3(MathF.Cos(a), MathF.Sin(a), 0f) * (_size * 0.5f), new Vector2(MathF.Cos(Heading), MathF.Sin(Heading)), _size * 0.24f);
            }
            // The shell from above: a dome, darker toward the edge, with the round opening showing through.
            float tan = 0.35f + 1.9f * _age;
            c.Bead(at, _size, _shell, 2.6f, 0.28f * tan, 0f, 0.35f, 3);
            c.Bead(at, _size, _shell, 0.9f, 0.75f * tan, 0.85f);
            c.Bead(at, _size * 0.95f, _shell, 0.4f, 0.4f * tan, 0.9f);
            c.Bead(at, _size * 0.27f, _shell, 1.1f, 0.55f * tan, 0.85f);
            c.Bead(at, _size * 0.25f, Ink.Water, -1.2f, 0f);
        }

        readonly Vector4[] _foot = new Vector4[14];
        readonly Finger[] _fingers = new Finger[5];
        readonly Gut _gut = new();
        readonly float _size, _seed;
        float _age, _time, _look;
        static readonly Ink _shell = new(0.8f, 0.55f, 0.13f);
    }
}
