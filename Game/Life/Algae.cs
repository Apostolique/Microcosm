using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>A hollow ball of a few hundred cells that rolls through the water, with the next generation growing inside.</summary>
    public sealed class Volvox : Organism {
        public Volvox(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _size = Rng.Range(120f, 185f);
            Radius = _size * 1.03f + 16f;
            _axis = Vector3.Normalize(new Vector3(Rng.Bell(), Rng.Bell(), Rng.Bell() + 0.3f));
            _turn = Rng.Angle();
            int n = (int)(_size * 4.4f);
            _cells = new Vector3[n];
            for (int i = 0; i < n; i++) {
                float y = 1f - 2f * (i + 0.5f) / n, r = MathF.Sqrt(1f - y * y), a = i * 2.39996f;
                _cells[i] = Vector3.Normalize(new Vector3(MathF.Cos(a) * r, y, MathF.Sin(a) * r) + new Vector3(Rng.Bell(), Rng.Bell(), Rng.Bell()) * 0.022f);
            }
            int daughters = 4 + Rng.Int(5);
            _daughters = new Vector4[daughters];
            for (int i = 0; i < daughters; i++) {
                float y = Rng.Range(-0.85f, 0.35f), r = MathF.Sqrt(1f - y * y), a = i * 2.4f + Rng.Range(-0.3f, 0.3f);
                _daughters[i] = new Vector4(new Vector3(MathF.Cos(a) * r, y, MathF.Sin(a) * r) * 0.66f, _size * Rng.Range(0.13f, 0.23f));
            }
        }

        public override string Name => "Volvox aureus";
        public override float Sunny => 0.15f;
        public override float Girth => _size;
        public override float Weight => 60f;
        public override void Outline(Contacts c) => c.Add(Position, _size, Z, _size * 0.62f);
        public override float GoodView => _size * 2.9f;

        public override void Update(World w, float dt) {
            _turn += dt * 0.22f;
            Heading += MathF.Sin(w.Time * 0.05f + _size) * 0.04f * dt;
            Vector2 v = Direction * 9f;
            Position += (v + w.Flow(Position, Z) * 0.3f) * dt;
            w.Stir(Position, Z, v * 1.5f, _size * 0.8f);
            Z = Microscope.Approach(Z, MathF.Sin(w.Time * 0.03f + _size) * 15f, 0.1f, dt);
        }

        public override void Draw(Canvas c) {
            Vector3 at = c.At(Position, Z);
            Matrix m = Matrix.CreateFromAxisAngle(_axis, _turn);
            const float squash = 0.62f;
            c.Bead(at, _size * 1.02f, _gel, 2.5f, 0.12f, 0.75f);
            c.Bead(at, _size, _gel, 5f, 0.1f);
            float cell = 2.9f;
            for (int i = 0; i < _cells.Length; i++) {
                Vector3 p = Vector3.TransformNormal(_cells[i], m);
                // Cells seen from the side overlap toward the edge.
                Vector2 outward = new(p.X, p.Y);
                float l = outward.Length();
                Vector2 axis = l > 0.01f ? new Vector2(-outward.Y, outward.X) / l : Vector2.UnitX;
                float r = cell * (0.85f + 0.3f * Rng.Hash(i));
                var o = at + new Vector3(p.X * _size, p.Y * _size, p.Z * _size * squash);
                c.Blob(o, r, r * (0.62f + 0.38f * MathF.Abs(p.Z)), axis, Ink.Chlorophyll, 1.1f, 0.85f, 0f, 0.35f, i & 63);
                if (c.Detail > 3.2f) {
                    c.Bead(o, r * 2.3f, _gel, 0.25f, 0.12f, 1f);
                    if (l > 0.55f) {
                        Vector2 n = outward / l;
                        float beat = MathF.Sin(c.Time * 17f + i * 0.6f + _cells[i].Y * 9f);
                        Flagellum(c, o, n, axis * 0.9f, beat);
                        Flagellum(c, o, n, axis * -0.9f, beat);
                    }
                }
            }
            for (int i = 0; i < _daughters.Length; i++) {
                Vector4 d = _daughters[i];
                Vector3 p = Vector3.TransformNormal(new Vector3(d.X, d.Y, d.Z), m);
                var o = at + new Vector3(p.X * _size, p.Y * _size, p.Z * _size * squash);
                c.Bead(o, d.W * 1.06f, _gel, 1.2f, 0.25f, 1f);
                c.Bead(o, d.W, Ink.Chlorophyll, 3f, 0.42f, 0.35f, 0.75f, i + 4);
                int dots = (int)(d.W * 2.6f);
                for (int k = 0; k < dots; k++) {
                    float y = 1f - 2f * (k + 0.5f) / dots, r = MathF.Sqrt(1f - y * y), a = k * 2.39996f + _turn;
                    c.Bead(o + new Vector3(MathF.Cos(a) * r, y, MathF.Sin(a) * r * squash) * d.W * 0.94f, 1.9f, Ink.Chlorophyll, 0.9f, 0.6f);
                }
            }
        }
        static void Flagellum(Canvas c, Vector3 at, Vector2 n, Vector2 lean, float beat) {
            Span<Vector3> p = stackalloc Vector3[9];
            for (int k = 0; k < p.Length; k++) {
                float s = k / (p.Length - 1f);
                p[k] = at + new Vector3(n * (s * 11f + 2f) + lean * (s * 4f + beat * s * s * 5f), 0f);
            }
            c.Thread(p, 0.16f, 0.1f, Ink.Cytoplasm, 1.4f, 1.2f);
        }

        readonly Vector3[] _cells;
        readonly Vector4[] _daughters;
        readonly Vector3 _axis;
        readonly float _size;
        float _turn;
        static readonly Ink _gel = new(0.86f, 0.9f, 0.82f);
    }

    /// <summary>Long green threads, with chloroplasts wound like springs inside every cell.</summary>
    public sealed class Spirogyra : Organism {
        public Spirogyra(Vector2 position, float z, float heading) {
            Position = position;
            Z = z;
            Heading = heading;
            _length = Rng.Range(900f, 1500f);
            Radius = _length * 0.56f;
            _width = Rng.Range(17f, 24f);
            _cell = Rng.Range(95f, 150f);
            _seed = Rng.Next() * 6f;
            _bend = Rng.Range(-0.9f, 0.9f);
            _tilt = Rng.Range(-26f, 26f);
            for (int i = 0; i < _body.N; i++) _body.Width[i] = _width * (1f - MathF.Pow(MathF.Abs(_body.At[i] * 2f - 1f), 60f) * 0.6f);
        }

        public override string Name => "Spirogyra";
        public override float Weight => 400f;
        public override void Outline(Contacts c) => c.Add(_body);
        public override float GoodView => 250f;

        public override void Update(World w, float dt) {
            Position += w.Flow(Position, Z) * dt * 0.2f;
            _body.Bend(Position, Heading + MathF.Sin(w.Time * 0.05f + _seed) * 0.03f, _length, _bend + MathF.Sin(w.Time * 0.07f + _seed) * 0.12f);
            for (int i = 0; i < _body.N; i++) _body.Depth[i] = Z + (_body.At[i] - 0.5f) * 2f * _tilt;
        }
        public override void Draw(Canvas c) {
            _body.Skin(c, Kind.Spirogyra, Ink.Chlorophyll, 0.1f, 0.8f, _cell, _seed);
            for (int i = 0; i * _cell < _length; i++) {
                float s = (i + 0.5f - _seed % 1f) * _cell / _length;
                if (s < 0.01f || s > 0.99f) continue;
                Vector3 p = _body.On(c, s, 0f, 0f);
                c.Blob(p, 7f, 5f, _body.ForwardAt(s), Ink.Cytoplasm, 1.8f, 0.3f);
                c.Bead(p, 2.2f, Ink.Cytoplasm, 0.9f, 0.4f);
            }
        }

        readonly Body _body = new(44);
        readonly float _length, _width, _cell, _seed, _bend, _tilt;
    }

    /// <summary>A stack of flat cells that glides back and forth along its own path.</summary>
    public sealed class Oscillatoria : Organism {
        public Oscillatoria(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _width = Rng.Range(3.4f, 5.6f);
            _step = Rng.Range(9f, 15f);
            _n = 16 + Rng.Int(Nodes - 15);
            _seed = Rng.Next() * 9f;
            Vector2 p = position;
            float a = Heading, k = Rng.Range(-0.05f, 0.05f);
            for (int i = 0; i < Nodes; i++) {
                _chain[i] = p;
                a += k + Rng.Bell() * 0.03f;
                p -= new Vector2(MathF.Cos(a), MathF.Sin(a)) * _step;
            }
            _tilt = Rng.Range(-16f, 16f);
            _go = Rng.Next() < 0.5f ? 1f : -1f;
            Measure();
        }
        /// <summary>The back half of one that broke in two.</summary>
        Oscillatoria(Oscillatoria from, int first) {
            _width = from._width;
            _step = from._step;
            _seed = Rng.Next() * 9f;
            _tilt = from._tilt;
            _go = -from._go;
            _n = from._n - first;
            Array.Copy(from._chain, first, _chain, 0, _n);
            _trimBack = from._trimBack;
            Z = from.Z;
            Measure();
        }
        void Measure() {
            Position = _chain[_n / 2];
            // `Center` is closer to the front.
            Radius = _step * _n * 0.82f + 10f;
        }

        const int Nodes = 28;
        /// <summary>Something has one of its ends, so it can't glide.</summary>
        internal bool Held;
        public float Wide => _width;
        int Last(bool front) => front ? 0 : _n - 1;
        int Inner(bool front) => front ? 1 : _n - 2;
        public Vector2 End(bool front) => World.Home(Vector2.Lerp(_chain[Last(front)], _chain[Inner(front)], (front ? _trimFront : _trimBack) / _step));
        public float EndZ(bool front) => Z + (front ? 0.5f : -0.5f) * _tilt;
        /// <summary>Points from an end into the rest of it.</summary>
        public Vector2 Along(bool front) => Vector2.Normalize(_chain[Inner(front)] - _chain[Last(front)]);
        /// <summary>Moves one end, and the rest gets dragged along.</summary>
        internal void Pull(bool front, Vector2 to) {
            Held = true;
            _chain[Last(front)] += World.Delta(End(front), to);
            Follow(Last(front), front ? 1 : -1);
        }
        /// <summary>Takes some of its length off. Returns false once there's nothing left worth eating.</summary>
        internal bool Shorten(bool front, float length) {
            ref float trim = ref front ? ref _trimFront : ref _trimBack;
            trim += length;
            while (trim >= _step && _n > 3) {
                trim -= _step;
                if (front) Array.Copy(_chain, 1, _chain, 0, _n - 1);
                _n--;
            }
            if (_n <= 3) Gone = true;
            Measure();
            return !Gone;
        }
        void Follow(int lead, int inner) {
            for (int k = 1; k < _n; k++) {
                int i = lead + k * inner, p = i - inner;
                Vector2 d = _chain[i] - _chain[p];
                float l = d.Length();
                if (l > 0.001f) _chain[i] = _chain[p] + d / l * _step;
            }
        }
        void Grow(World w, float dt) {
            _trimFront = MathF.Max(_trimFront - dt * 0.3f, 0f);
            _trimBack -= dt * 0.6f;
            if (_trimBack < 0f) {
                if (_n < Nodes) {
                    _chain[_n] = _chain[_n - 1] * 2f - _chain[_n - 2];
                    _n++;
                    _trimBack += _step;
                } else {
                    _trimBack = 0f;
                    if (Rng.Chance(1f / 90f, dt) && !w.InView(Position, Radius) && w.Room<Oscillatoria>(12)) {
                        w.Add(new Oscillatoria(this, _n / 2));
                        _n -= _n / 2;
                    }
                }
            }
            Measure();
        }

        public override string Name => "Oscillatoria";
        public override float Weight => 5f;
        public override void Outline(Contacts c) {
            for (int i = 0; i < _n; i++) c.Add(_chain[i], _width, Z + _tilt * (0.5f - i / (float)Nodes), _width, i / (_n - 1f));
        }
        public override void Touched(World w, in Touch t, float dt) {
            // Only the part that was touched gives way, and the rest gets dragged along.
            int at = (int)(t.At * (_n - 1));
            for (int i = 0; i < _n; i++) {
                float near = (i - at) / 4f;
                _chain[i] += t.Push * MathF.Exp(-near * near);
            }
            Position = _chain[_n / 2];
            Z += t.Lift;
            int lead = _go > 0f ? 0 : _n - 1, inner = _go > 0f ? 1 : _n - 2;
            if (_go != 0f && MathF.Abs(at - lead) < 4 && Vector2.Dot(_chain[lead] - _chain[inner], t.Normal) < -0.5f * _step) {
                _go = -_go;
                _timer = Rng.Range(9f, 28f);
            }
        }
        public override float GoodView => 210f;
        public override Vector2 Center => World.Home(_chain[_n / 5]);

        public override void Update(World w, float dt) {
            _time += dt;
            if (Held) {
                Held = false;
                _speed = 0f;
                return;
            }
            Grow(w, dt);
            _timer -= dt;
            if (_timer < 0f) {
                _timer = Rng.Range(9f, 28f);
                _go = Rng.Next() < 0.2f ? 0f : -MathF.Sign(_go == 0f ? 1f : _go);
            }
            _speed = Microscope.Approach(_speed, _go * 7f, 0.8f, dt);
            bool forward = _speed >= 0f;
            int lead = forward ? 0 : _n - 1, inner = forward ? 1 : -1;
            Vector2 dir = Vector2.Normalize(_chain[lead] - _chain[lead + inner]);
            float wave = MathF.Sin(_time * 0.55f + _seed) * 0.6f + MathF.Sin(_time * 0.23f) * 0.5f;
            Vector2 side = new(-dir.Y, dir.X);
            _chain[lead] += (dir * MathF.Abs(_speed) + side * wave * MathF.Abs(_speed) * 0.45f) * dt;
            Follow(lead, inner);
            // A few passes of smoothing, since the cells resist bending.
            for (int i = 1; i < _n - 1; i++) _chain[i] = Vector2.Lerp(_chain[i], (_chain[i - 1] + _chain[i + 1]) * 0.5f, MathF.Min(dt * 1.2f, 0.3f));
            Position = _chain[_n / 2];
        }

        public override void Draw(Canvas c) {
            Span<Vector3> p = stackalloc Vector3[_n];
            p[0] = c.At(World.Home(_chain[0]), Z + _tilt * 0.5f);
            for (int i = 1; i < _n; i++) p[i] = p[i - 1] + new Vector3(_chain[i] - _chain[i - 1], -_tilt / Nodes);
            p[0] = Vector3.Lerp(p[0], p[1], _trimFront / _step);
            p[^1] = Vector3.Lerp(p[^1], p[^2], _trimBack / _step);
            c.Thread(p, _width, _width * 0.96f, Ink.BlueGreen, 0.2f, 0.95f, 0.5f, 2.9f, true);
        }

        readonly Vector2[] _chain = new Vector2[Nodes];
        readonly float _width, _step, _seed, _tilt;
        int _n;
        float _time, _timer, _speed, _go, _trimFront, _trimBack;
    }

    /// <summary>A glass boat that slides along without any visible engine.</summary>
    public sealed class Diatom : Organism {
        public Diatom(Vector2 position, float z, bool? slender = null, bool empty = false) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _long = slender ?? Rng.Next() < 0.35f;
            _length = _long ? Rng.Range(95f, 150f) : Rng.Range(38f, 78f);
            _width = _long ? _length * 0.085f : _length * Rng.Range(0.12f, 0.17f);
            _rib = _long ? 2.3f : 1.35f;
            _seed = Rng.Next();
            _empty = empty;
            Radius = _length * 0.55f;
            _tilt = Rng.Range(-3f, 3f);
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i];
                float a = MathF.Max(MathF.Sin(MathF.PI * s), 0f);
                _body.Width[i] = _long ? _width * MathF.Pow(a, 0.28f) * (1f + 0.11f * Bump(s, 0.5f, 0.19f)) : _width * MathF.Pow(a, 0.92f);
            }
        }

        public bool Long => _long;
        public bool Empty => _empty;
        public override float Meat => 0.12f;
        public override float Bite => MathF.Min(_length * 0.14f, 9f);
        public override Ink Tint => Ink.Golden;
        public override float Girth => _width;
        public override float HalfLength => _length * 0.5f;
        public override string Name => _long ? "Pinnularia viridis" : "Navicula";
        public override string Label => _empty ? $"{Name}, empty shell" : Name;
        public override float Weight => _long ? 1.5f : 0.7f;
        public override void Outline(Contacts c) {
            int n = _long ? 4 : 2;
            for (int i = -n; i <= n; i++) {
                float s = (float)i / n;
                c.Add(Position + Direction * (s * _length * 0.45f), _width * (_long ? 0.95f : 1f - 0.6f * s * s), Z, _width * 0.75f, 0.5f - s * 0.5f);
            }
        }
        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            // It goes back the way it came.
            if (t.Depth < 1f || Vector2.Dot(t.Normal, Direction) * _go > -MathF.Abs(_go) * 0.4f) return;
            _go = -_go;
            _timer = Rng.Range(3f, 9f);
        }
        public override float GoodView => _length * 1.35f;

        public override void Update(World w, float dt) {
            if (!_empty && Rng.Chance(1f / (_long ? 300f : 100f), dt) && !w.InView(Position, 120f) && Rng.Next() > w.CountDiatoms(_long) / (_long ? 16f : 40f)) w.Add(new Diatom(World.Home(Position + Rng.Disc() * 30f), Z, _long));
            _timer -= dt;
            if (_timer < 0f) {
                _timer = Rng.Range(3f, 14f);
                _go = _empty || Rng.Next() < 0.3f ? 0f : Rng.Range(5f, 14f) * (Rng.Next() < 0.5f ? 1f : -1f);
                _turn = Rng.Range(-0.1f, 0.1f);
            }
            _speed = Microscope.Approach(_speed, _go, 2.5f, dt);
            Heading += _turn * dt * MathF.Abs(_speed) * 0.1f;
            Position += (Direction * _speed + w.Flow(Position, Z) * 0.12f) * dt;
        }
        public override void Draw(Canvas c) {
            _body.Bend(Position, Heading, _length, 0f);
            for (int i = 0; i < _body.N; i++) _body.Depth[i] = Z + (_body.At[i] - 0.5f) * _tilt;
            // What's left of a dead one is its glass.
            _body.Skin(c, Kind.Diatom, Ink.Golden, 0.22f, _empty ? 0f : 0.75f * (1f - Drained), _rib, _seed);
            if (c.Detail < 1f || _empty || Drained >= 1f) return;
            Vector2 f = Direction;
            for (int side = -1; side <= 1; side += 2) c.Bead(_body.On(c, 0.5f + side * 0.23f, 0f, 0.2f), _width * 0.26f, Ink.Golden, 0.6f * (1f - Drained), 0.5f * (1f - Drained), 0f, 0f, 0, 0.6f);
            c.Blob(_body.On(c, 0.5f, 0f, 0f), _width * 0.6f, _width * 0.7f, f, Ink.Cytoplasm, 0.7f, 0.25f, 0f, 0f, 0, 0f);
        }

        readonly Body _body = new(46);
        readonly bool _long, _empty;
        readonly float _length, _width, _rib, _seed, _tilt;
        float _timer, _go, _speed, _turn;
    }

    /// <summary>One flat cell made of two mirrored halves.</summary>
    public sealed class Desmid : Organism {
        public Desmid(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _size = Rng.Range(66f, 100f);
            Radius = _size * 1.1f;
            _seed = Rng.Next() * 9f;
            _spin = Rng.Range(-0.02f, 0.02f);
        }

        public override string Name => "Micrasterias";
        public override float Weight => 9f;
        public override void Outline(Contacts c) => c.Add(Position, _size * 0.92f, Z, 7f);
        public override float GoodView => _size * 2.9f;

        public override void Update(World w, float dt) {
            Position += w.Flow(Position, Z) * dt * 0.3f;
            Heading += _spin * dt;
        }
        public override void Draw(Canvas c) {
            Vector3 at = c.At(Position, Z);
            Vector2 f = Direction, side = new(-f.Y, f.X);
            c.Plate(Kind.Desmid, at, _size * 1.05f, f, _green, new Vector4(0.42f, 1.15f, 0f, _seed), MathF.Sin(_seed) * 5f, 1.05f);
            c.Bead(at, _size * 0.09f, Ink.Cytoplasm, 1.8f, 0.25f);
            for (int i = 0; i < 34; i++) {
                float a = Rng.Hash(i * 7 + (int)(_seed * 99f)) * 1.25f, r = 0.2f + 0.4f * Rng.Hash(i * 13 + 3);
                float sx = i % 2 == 0 ? 1f : -1f, sy = i % 4 < 2 ? 1f : -1f;
                Vector2 q = f * (MathF.Sin(a) * r * sx) + side * (MathF.Cos(a) * r * sy);
                c.Bead(at + new Vector3(q * _size, 2f), 1.5f + 1.6f * Rng.Hash(i), Ink.Chlorophyll, 1.2f, 0.45f, 0.35f);
            }
        }

        readonly float _size, _seed, _spin;
        static readonly Ink _green = new(0.2f, 0.56f, 0.03f);
    }

    /// <summary>A small green ball doing the breaststroke.</summary>
    public sealed class Chlamydomonas : Organism {
        public Chlamydomonas(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            Radius = 22f;
            _size = _full = Rng.Range(4.2f, 6.4f);
            _phase = Rng.Angle();
            _speed = Rng.Range(14f, 34f);
            _seed = Rng.Int(60);
        }

        public override string Name => "Chlamydomonas";
        public override float Sunny => 2.6f;
        public override float Weight => 0.1f;
        public override void Outline(Contacts c) => c.Add(Position, _size, Z, _size);
        public override void Touched(World w, in Touch t, float dt) {
            Position += t.Push;
            Z += t.Lift;
            if (Vector2.Dot(t.Normal, Direction) > -0.2f) return;
            _turn = Away(t) * 3f;
            _timer = Rng.Range(0.3f, 0.8f);
        }
        public override float GoodView => 90f;
        public override float Meat => 0.07f;
        public override float Bite => _size * 0.75f;
        public override float Girth => _size;
        public override Ink Tint => Ink.Chlorophyll;

        public override void Update(World w, float dt) {
            _phase += dt * 21f;
            _size = MathF.Min(_size + dt * 0.03f, _full);
            if (_size >= _full * 0.98f && Rng.Chance(1f / 60f, dt) && w.Room<Chlamydomonas>(70)) {
                // Two smaller ones side by side, which both grow back.
                _size *= 0.78f;
                var side = new Vector2(-Direction.Y, Direction.X) * _size;
                Position += side;
                w.Add(new Chlamydomonas(World.Home(Position - side * 2f), Z) { _size = _size, Heading = Heading + 0.4f });
            }
            _timer -= dt;
            if (_timer < 0f) {
                _timer = Rng.Range(0.6f, 3f);
                _turn = Rng.Bell() * 1.4f;
            }
            Heading += (_turn + MathF.Sin(_phase * 0.12f) * 0.9f) * dt;
            Position += (Direction * _speed * (1f + 0.7f * MathF.Sin(_phase)) + w.Flow(Position, Z)) * dt;
            Z = Math.Clamp(Z + MathF.Sin(_phase * 0.02f + _seed) * 3f * dt, -World.Depth, World.Depth);
        }
        public override void Draw(Canvas c) {
            Vector3 at = c.At(Position, Z);
            Vector2 f = Direction, side = new(-f.Y, f.X);
            float full = 1f - Drained, size = _size * (0.6f + 0.4f * full);
            c.Blob(at, size * 1.12f, size, f, Ink.Cytoplasm, 1.5f, 0.2f, 0.3f);
            c.Blob(at - new Vector3(f * size * 0.14f, 0f), size * 0.92f, size * 0.86f, f, Ink.Chlorophyll, 0.9f * full, 0.7f * full, 0.25f, 0.55f, _seed);
            if (c.Detail < 1.2f || Limp >= 1f) return;
            c.Bead(at - new Vector3(f * _size * 0.45f, 0f), _size * 0.3f, Ink.Chlorophyll, 0.6f, 0.6f, 0.4f);
            c.Bead(at + new Vector3(f * _size * 0.3f + side * _size * 0.6f, 1f), _size * 0.15f, Ink.Red, 0.3f, 1f);
            const int joints = 22;
            Span<Vector3> p = stackalloc Vector3[joints];
            float beat = MathF.Sin(_phase), back = MathF.Cos(_phase);
            for (int s = -1; s <= 1; s += 2) {
                Vector2 q = f * _size * 1.05f;
                float a = 0.35f + 0.75f * (1f + beat) * 0.5f;
                for (int k = 0; k < joints; k++) {
                    p[k] = at + new Vector3(q, 0f);
                    float bend = a + k * (7f / (joints - 1)) * (0.17f + 0.16f * back);
                    q += (f * MathF.Cos(bend) + side * (s * MathF.Sin(bend))) * (12.25f * (1f - Limp) / (joints - 1));
                }
                c.Thread(p, 0.2f, 0.13f, Ink.Cytoplasm, 1.7f, 1.5f);
            }
        }
        readonly float _speed, _full;
        readonly int _seed;
        float _size, _phase, _timer, _turn;
    }

    /// <summary>A green swimmer that pulls itself along with one whip and squirms when it stops.</summary>
    public sealed class Euglena : Organism {
        public Euglena(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _length = Rng.Range(48f, 72f);
            _body.Rest = _length;
            _body.Girth = _length * 0.115f;
            Radius = _length * 1.3f;
            _seed = Rng.Next() * 20f;
            for (int i = 0; i < _plastids.Length; i++) {
                Vector2 d = Rng.Disc();
                _plastids[i] = new Vector4(Rng.Range(0.16f, 0.88f), d.X * 0.8f, d.Y * 0.8f, Rng.Range(1.6f, 2.7f));
            }
            Shape();
        }

        public override string Name => "Euglena gracilis";
        public override float Homing => 0.25f;
        public override float Sunny => 1.1f;
        public override float Weight => 0.8f;
        public override void Outline(Contacts c) => c.Add(_body);
        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            if (t.Ahead < 0.3f || _squirm) return;
            _turn = Rng.Range(0.6f, 1.4f) * Away(t);
            _timer = Rng.Range(1f, 3f);
            // Some stop and squirm their way past instead.
            if (Rng.Chance(0.5f, dt)) (_squirm, _timer) = (true, Rng.Range(4f, 8f));
        }
        public override float GoodView => 110f;
        public override float Meat => 0.16f;
        public override float Bite => 6.5f;
        public override float Girth => _length * 0.115f * (1f + 0.5f * Soft);
        public override float HalfLength => Long * 0.5f;
        public override Ink Tint => Ink.Chlorophyll;
        /// <summary>It rounds up when something catches it.</summary>
        float Soft => MathF.Max(_soft, Limp);
        float Long => _length * (1f - 0.3f * Soft - 0.2f * Limp);
        public override void Carried() => Shape();

        public override void Update(World w, float dt) {
            _time += dt;
            if (Rng.Chance(1f / 95f, dt) && !w.InView(Position, 120f) && w.Room<Euglena>(34)) w.Add(new Euglena(World.Home(Position + Rng.Disc() * 20f), Z));
            _timer -= dt;
            if (_timer < 0f) {
                _squirm = !_squirm && Rng.Next() < 0.4f;
                _timer = _squirm ? Rng.Range(5f, 12f) : Rng.Range(6f, 16f);
                _turn = Rng.Range(-0.3f, 0.3f);
            }
            _soft = Microscope.Approach(_soft, _squirm ? 1f : 0f, 1.2f, dt);
            Heading += (_turn + MathF.Sin(_time * 3.1f) * 0.3f) * dt;
            _roll += dt * 2.6f * (1f - _soft);
            Vector2 v = Direction * 24f * (1f - _soft * 0.94f);
            Position += (v + w.Flow(Position, Z) * 0.5f) * dt;
            Z = Microscope.Approach(Z, MathF.Sin(_time * 0.1f + _seed) * 24f, 0.2f, dt);
            Shape();
        }

        void Shape() {
            float soft = Soft;
            _body.Bend(Position, Heading, Long, MathF.Sin(_time * 0.9f + _seed) * 0.8f * soft * (1f - Limp), 0.06f, 1f, _time * 3f);
            float bulge = MathHelper.Lerp(0.5f + 0.33f * MathF.Sin(_time * 1.15f), 0.48f, Limp);
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i];
                float slim = MathF.Pow(MathF.Max(MathF.Sin(MathF.PI * MathF.Pow(s, 0.8f)), 0f), 0.75f) * (1f - 0.55f * s * s);
                float fat = 0.35f * slim + 1.25f * Bump(s, bulge, 0.23f) * MathF.Min(MathF.Sin(MathF.PI * s) * 3f, 1f);
                float ball = 1.5f * MathF.Sqrt(MathF.Max(4f * s * (1f - s), 0f));
                _body.Width[i] = MathF.Max(_length * 0.115f * MathHelper.Lerp(MathHelper.Lerp(slim, fat, soft), ball, Limp) * (1f - 0.4f * Drained), 0.05f);
                _body.Depth[i] = Z;
            }
        }

        public override void Draw(Canvas c) {
            float cos = MathF.Cos(_roll), sin = MathF.Sin(_roll), full = 1f - Drained;
            _body.Skin(c, Kind.Ciliate, _skin, 0.26f, 0.4f, 9f, _roll, 0.75f);
            for (int i = 0; i < _plastids.Length; i++) {
                Vector4 g = _plastids[i];
                float t = g.Y * cos - g.Z * sin, up = g.Y * sin + g.Z * cos;
                float r = g.W * 1.1f;
                Vector3 at0 = _body.Within(c, g.X, t, up, ref r);
                c.Blob(at0, r * 1.2f, r * 0.8f, _body.ForwardAt(g.X), Ink.Chlorophyll, 0.6f * full, 0.85f * full, 0f, 0.5f, i, 0.65f);
            }
            c.Blob(_body.On(c, 0.55f, 0f, 0f), 5f, 4f, _body.ForwardAt(0.55f), Ink.Cytoplasm, 1.4f, 0.2f);
            c.Bead(_body.On(c, 0.12f, 0.45f * cos, 0.45f * sin), 1.75f, Ink.Red, 0.5f, 1.5f, 0f, 0.5f, 2);
            if (Limp >= 1f) return;
            Span<Vector3> p = stackalloc Vector3[44];
            Vector2 f = _body.Forward[0], side = _body.Side[0];
            Vector3 at = c.At(_body.Spine[0], Z);
            for (int k = 0; k < p.Length; k++) {
                float s = k / (p.Length - 1f);
                p[k] = at + new Vector3((f * (s * _length * 0.72f) + side * (MathF.Sin(s * 9f - _time * 26f) * 5.5f * s)) * (1f - Limp), 0f);
            }
            c.Thread(p, 0.3f, 0.16f, Ink.Cytoplasm, 1.5f, 1.4f);
        }

        readonly Body _body = new(34);
        readonly Vector4[] _plastids = new Vector4[34];
        readonly float _length, _seed;
        float _time, _timer = 5f, _turn, _roll, _soft;
        bool _squirm;
        static readonly Ink _skin = new(0.6f, 0.72f, 0.4f);
    }
}
