using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>A long diatom bent like an S. The one in the pond has a close relative in the sea.</summary>
    public sealed class Pleurosigma : Organism {
        public Pleurosigma(Vector2 position, float z, bool sea) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _sea = sea;
            _length = Rng.Range(110f, 170f);
            _seed = Rng.Next();
            _tilt = Rng.Range(-5f, 5f);
            Radius = _length * 0.55f;
            float width = _length * Rng.Range(0.07f, 0.09f);
            for (int i = 0; i < _body.N; i++) _body.Width[i] = MathF.Max(width * MathF.Pow(MathF.Max(MathF.Sin(MathF.PI * _body.At[i]), 0f), 0.62f), 0.05f);
            Shape();
        }
        public override string Name => _sea ? "Pleurosigma" : "Gyrosigma";
        public override float GoodView => _length * 1.2f;
        public override float Weight => 1.2f;
        public override Ink Tint => Ink.Golden;
        public override void Outline(Contacts c) => c.Add(_body);
        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            if (t.Depth < 1f || Vector2.Dot(t.Normal, Direction) * _go > -MathF.Abs(_go) * 0.4f) return;
            _go = -_go;
            _timer = Rng.Range(3f, 9f);
        }
        public override void Update(World w, float dt) {
            _timer -= dt;
            if (_timer < 0f) {
                _timer = Rng.Range(4f, 14f);
                _go = Rng.Next() < 0.25f ? 0f : Rng.Range(6f, 17f) * (Rng.Next() < 0.5f ? 1f : -1f);
            }
            _speed = Microscope.Approach(_speed, _go, 2.5f, dt);
            Heading += 0.004f * _speed * MathF.Sin(w.Time * 0.1f + _seed * 9f) * dt;
            Position += (Direction * _speed + w.Flow(Position, Z) * 0.12f) * dt;
            Shape();
        }
        void Shape() {
            _body.Bend(Position, Heading, _length, 0f, 0.15f, 1f, -MathHelper.PiOver2, 1f);
            for (int i = 0; i < _body.N; i++) _body.Depth[i] = Z + (_body.At[i] - 0.5f) * _tilt;
        }
        public override void Draw(Canvas c) {
            _body.Skin(c, Kind.Diatom, _amber, 0.24f, 0.85f, 1.25f, _seed);
            if (c.Detail < 1f) return;
            for (int i = 0; i < 9; i++) {
                float s = 0.16f + 0.085f * i, r = 0.9f + 0.9f * Rng.Hash(i + (int)(_seed * 900f));
                c.Bead(_body.Within(c, s, 0.7f * MathF.Sin(i * 2.2f + _seed * 9f), 0.2f, ref r), r, Ink.Cytoplasm, 1.3f, 0.3f);
            }
            float core = _length * 0.03f;
            c.Bead(_body.Within(c, 0.5f, 0f, 0f, ref core), core, Ink.Cytoplasm, 0.9f, 0.15f, 0f, 0.4f, 3);
        }

        readonly Body _body = new(50);
        readonly bool _sea;
        readonly float _length, _seed, _tilt;
        float _timer, _go, _speed;
        static readonly Ink _amber = new(0.68f, 0.52f, 0.08f);
    }

    /// <summary>Thin cells that hold on to each other by one end, like the spokes of a wheel. It floats and tumbles slowly.</summary>
    public sealed class Asterionella : Organism {
        public Asterionella(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _length = Rng.Range(44f, 66f);
            _spokes = new Vector3[8 + Rng.Int(8)];
            for (int i = 0; i < _spokes.Length; i++) {
                _spokes[i] = new Vector3((i + Rng.Range(-0.28f, 0.28f)) / _spokes.Length * MathHelper.TwoPi, Rng.Range(-0.3f, 0.3f), Rng.Range(0.95f, 1.03f));
            }
            _seed = Rng.Next() * 9f;
            _spin = Rng.Range(-0.05f, 0.05f);
            Radius = _length * 1.2f;
        }
        public override string Name => "Asterionella";
        public override float GoodView => _length * 2.9f;
        public override float Weight => 0.4f;
        public override void Outline(Contacts c) => c.Add(Position, _length * 0.75f, Z, 6f);
        public override void Update(World w, float dt) {
            _time = w.Time;
            Position += w.Flow(Position, Z) * dt * 0.8f;
            Heading += _spin * dt;
        }
        public override void Draw(Canvas c) {
            Vector3 at = c.At(Position, Z);
            float lean = 0.24f * MathF.Sin(_time * 0.11f + _seed), way = _seed + _time * 0.05f;
            float hub = _length * 0.075f;
            for (int i = 0; i < _spokes.Length; i++) {
                Vector3 s = _spokes[i];
                float a = s.X + Heading, rise = s.Y * 0.5f + lean * MathF.Cos(a - way), flat = MathF.Cos(rise);
                var d = new Vector2(MathF.Cos(a), MathF.Sin(a));
                var n = new Vector2(-d.Y, d.X);
                float l = _length * s.Z * flat;
                Vector3 step = new(d * l, _length * MathF.Sin(rise)), root = at + new Vector3(d * hub, 0f);
                // Wider at both ends, and widest where they hold on to each other.
                Vector3 last = root;
                float wide = 2.1f, arc = 0f;
                for (int k = 1; k < _shape.Length; k++) {
                    (float t, float w) = _shape[k];
                    Vector3 next = root + step * t;
                    c.Tube(Kind.Filament, last, next, n, n, wide, w, arc, t * l, arc / l, t, _glass.WithAlpha(0.2f), new Vector4(0.5f, 0.5f * _glass.Strength, 1e6f, 0.25f));
                    last = next;
                    wide = w;
                    arc = t * l;
                }
                int seed = i * 31 + (int)(_seed * 100f);
                for (int k = 0; k < 5; k++) {
                    float t = 0.15f + 0.155f * (k + 0.5f * Rng.Hash(seed + k));
                    c.Blob(root + step * t, _length * 0.066f, 0.95f, d, k % 3 == 1 ? Ink.Olive : Ink.Golden, 0.6f, 1.1f, 0f, 0.5f, k);
                }
            }
            c.Bead(at, hub * 1.1f, Ink.Cytoplasm, 0.8f, 0.35f, 1f);
        }
        static readonly (float, float)[] _shape = [(0f, 2.1f), (0.05f, 1.7f), (0.12f, 1.05f), (0.5f, 0.95f), (0.9f, 1f), (0.95f, 1.35f), (0.985f, 1.45f), (1f, 0.9f)];
        readonly Vector3[] _spokes;
        readonly float _length, _seed, _spin;
        float _time;
        static readonly Ink _glass = new(0.7f, 0.68f, 0.5f);
    }

    /// <summary>A raft of rods that slide along each other, from a flat pack to a long line and back, without ever letting go.</summary>
    public sealed class Bacillaria : Organism {
        public Bacillaria(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _length = Rng.Range(68f, 100f);
            _rods = 8 + Rng.Int(13);
            _seed = Rng.Next() * 20f;
            _pace = Rng.Range(0.2f, 0.34f);
            Radius = _length * (0.6f + 0.45f * _rods);
            _shift = new float[_rods];
        }
        public override string Name => "Bacillaria";
        public override float GoodView => 300f;
        public override float Weight => 3f;
        public override void Outline(Contacts c) {
            Vector2 f = Direction, n = new(-f.Y, f.X);
            for (int i = 0; i < _rods; i += 2) c.Add(World.Home(Position + f * _shift[i] + n * ((i - (_rods - 1) * 0.5f) * Wide * 2f)), Wide * 2f, Z, 4f, (float)i / _rods);
        }
        public override void Update(World w, float dt) {
            _time += dt;
            Position += w.Flow(Position, Z) * dt * 0.25f;
            Heading += 0.03f * MathF.Sin(_time * 0.09f + _seed) * dt;
            float sum = 0f, at = 0f;
            for (int i = 0; i < _rods; i++) {
                // Neighbors move almost together, so the change runs through the raft like a wave.
                float slide = MathF.Sin(_time * _pace + _seed + i * 0.13f) + 0.35f * MathF.Sin(_time * _pace * 2.3f + i * 0.4f);
                if (i > 0) at += _length * 0.82f * MathF.Tanh(slide * 1.5f);
                _shift[i] = at;
                sum += at;
            }
            for (int i = 0; i < _rods; i++) _shift[i] -= sum / _rods;
        }
        public override void Draw(Canvas c) {
            Vector2 f = Direction, n = new(-f.Y, f.X);
            Vector3 middle = c.At(Position, Z);
            for (int i = 0; i < _rods; i++) {
                Vector3 at = middle + new Vector3(f * _shift[i] + n * ((i - (_rods - 1) * 0.5f) * Wide * 2.02f), _shift[i] * 0.012f);
                Vector3 last = at - new Vector3(f * (_length * 0.5f), 0f);
                float wide = Wide * 0.45f, s = 0f;
                for (int k = 1; k < _ends.Length; k++) {
                    (float t, float w) = _ends[k];
                    Vector3 next = at + new Vector3(f * (_length * (t - 0.5f)), 0f);
                    c.Tube(Kind.Diatom, last, next, n, n, wide, Wide * w, s * _length, t * _length, s, t, Ink.Golden.WithAlpha(0f), new Vector4(0.35f, 0.8f * Ink.Golden.Strength, 1.5f, i * 0.37f));
                    last = next;
                    wide = Wide * w;
                    s = t;
                }
            }
        }
        const float Wide = 3.1f;
        static readonly (float, float)[] _ends = [(0f, 0.45f), (0.03f, 0.85f), (0.08f, 1f), (0.92f, 1f), (0.97f, 0.85f), (1f, 0.45f)];
        readonly int _rods;
        readonly float[] _shift;
        readonly float _length, _seed, _pace;
        float _time;
    }
}
