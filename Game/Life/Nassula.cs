using System;
using System.Collections.Generic;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A ciliate that swallows blue-green filaments like spaghetti, through a basket made of stiff rods. What it eats goes from
    /// green to gold to purple. `Suctorian` gets under its skin and multiplies there.
    /// </summary>
    public sealed class Nassula : Organism {
        public Nassula(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _size = Rng.Range(125f, 165f);
            _seed = Rng.Next() * 20f;
            _roll = Rng.Angle();
            _timer = Rng.Range(1f, 6f);
            for (int i = 0; i < _drops.Length; i++) {
                _drops[i] = new Drop { Ring = MathF.Sqrt(Rng.Next()), Turn = Rng.Angle(), Up = Rng.Range(-0.8f, 0.8f), Size = 1f + 5f * MathF.Pow(Rng.Next(), 3.2f), Age = Rng.Range(0f, Spent * 1.3f) };
            }
            Shape();
        }
        const float Spent = 150f;
        const int Most = 10, Nodes = 96;

        public bool Infected => _guests.Count > 0;
        public override string Name => "Nassula ornata";
        public override float GoodView => 230f;
        public override float Homing => 0.2f;
        public override float Weight => 4f;
        public override float Grip => 3f;
        public override Vector2 Mouth => World.Home(MouthAt());
        public override void Outline(Contacts c) => c.Add(_body);
        public override bool Eats(Organism o) => o is Oscillatoria;
        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            _bend = Math.Clamp(_bend + t.Turn * (t.At > 0.5f ? 1.2f : -1.2f), -0.7f, 0.7f);
            if (_meal != null || t.Ahead < 0.3f || t.Depth < 2.5f || _back > 0f) return;
            _back = Rng.Range(0.5f, 1.2f);
            _turn = Rng.Range(0.8f, 1.8f) * Away(t);
            _timer = _back + Rng.Range(0.6f, 1.2f);
        }
        public override Moment Moment(World w) {
            foreach (Guest g in _guests) if (g.In < 1f) return new Moment(0.85f, "getting infected");
            if (_guests.Count > 4) return new Moment(0.75f, "full of parasites");
            return base.Moment(w) is { Interest: > 0f } m ? m : _fission.Going ? _fission.Moment : Infected ? new Moment(0.4f, "infected") : default;
        }

        /// <summary>A drop of food. It never leaves, it only gets replaced.</summary>
        struct Drop {
            public float Ring, Turn, Up, Size, Age;
        }
        /// <summary>A parasite. `At` is along the body from the front, then across it, then up, in micrometers.</summary>
        sealed class Guest {
            public Vector3 At;
            public float R = 6.5f, In, Age;
        }

        /// <summary>Lets a parasite hold on to its skin, unless there are enough of them.</summary>
        public bool Infect(Vector2 from) {
            if (_guests.Count >= Most || Gone) return false;
            Vector2 d = World.Delta(Position, from), f = Direction;
            float along = Math.Clamp(0.5f * _length - Vector2.Dot(d, f), 0.1f * _length, 0.92f * _length), side = f.X * d.Y - f.Y * d.X >= 0f ? 1f : -1f;
            _guests.Add(new Guest { At = new Vector3(along, side * MathF.Cos(_roll), -side * MathF.Sin(_roll)) });
            return true;
        }
        /// <summary>How far it is from a point to the skin.</summary>
        public float Reach(Vector2 from) {
            Vector2 d = World.Delta(Position, from), f = Direction;
            float along = Vector2.Dot(d, f), across = MathF.Abs(f.X * d.Y - f.Y * d.X), s = 0.5f - along / _length;
            if (s is <= 0f or >= 1f) return new Vector2(MathF.Abs(along) - _length * 0.5f, across).Length();
            return MathF.Max(across - _body.WidthAt(s), 0f);
        }

        public override void Update(World w, float dt) {
            _time += dt;
            for (int i = 0; i < _drops.Length; i++) _drops[i].Age += dt * Rng.Range(0.5f, 1.5f);
            Live(w, dt, 330f);
            if (Gone) return;
            Host(w, dt);
            if (_meal != null) Feed(w, dt);
            else Swim(w, dt);
            _bend = Microscope.Approach(_bend, Math.Clamp(_spin * 0.4f, -0.4f, 0.4f), 2f, dt);
            Z = Microscope.Approach(Z, _target != null || _meal != null ? _deep : MathF.Sin(_time * 0.08f + _seed) * 20f, _meal != null ? 1.5f : 0.4f, dt);
            if (Energy > 1.05f && !Infected && _meal == null && _fission.Ready && Rng.Chance(0.05f, dt) && w.Room<Nassula>(8)) {
                _fission.Start();
                _target = null;
            }
            if (_fission.Update(dt)) {
                Energy *= 0.5f;
                w.Say(Cue.Divide, Position, Z);
                w.Add(new Nassula(World.Home(Position - Direction * _length * 0.5f), Z) { Heading = Heading, Energy = Energy, _fission = new(Fission.Born), _size = _size, _seed = _seed, _drops = (Drop[])_drops.Clone(), _time = _time, _roll = _roll, _bend = _bend });
                Position += Direction * _length * 0.5f;
            }
            Shape();
        }

        void Swim(World w, float dt) {
            _look -= dt;
            if (_look < 0f) {
                _look = 0.4f;
                // It loses its appetite once it's full of parasites.
                _target = Energy < 1f && !_fission.Going && _guests.Count < 3 && _full <= 0f ? Find(w) : null;
            }
            _full -= dt;
            _timer -= dt;
            _back -= dt;
            if (_timer < 0f) {
                _timer = Rng.Range(2f, 8f);
                _turn = Rng.Bell() * 0.6f;
                _pace = Rng.Next() < 0.25f ? 12f : Rng.Range(35f, 65f);
            }
            float turn = _turn, go = _back > 0f ? -25f : _pace * (Infected ? 0.6f : 1f);
            if (_target != null && _back <= 0f) {
                if (_target.Gone || _target.Held) _target = null;
                else {
                    Vector2 mouth = Mouth, end = _target.End(_front), d = World.Delta(mouth, end);
                    _deep = _target.EndZ(_front);
                    if (d.Length() < 7f && MathF.Abs(Z - _deep) < 12f) {
                        _meal = _target;
                        _target = null;
                        _ate = 0f;
                        _most = Rng.Range(70f, 140f);
                        return;
                    }
                    turn = Math.Clamp(Toward(World.Delta(Position, end)) * 2.5f, -1.8f, 1.8f);
                    go = MathF.Min(go, 12f + World.Delta(Position, end).Length() * 0.5f);
                }
            }
            Vector2 away = w.Avoid(Position, Z, 24f);
            if (away != Vector2.Zero && _target == null) turn = Math.Clamp(Toward(away), -1f, 1f) * 1.2f;
            _go = Microscope.Approach(_go, go, 3f, dt);
            _spin = Microscope.Approach(_spin, turn, 3f, dt);
            Heading += _spin * dt;
            _roll += _go * dt * 0.022f;
            float wobble = 0.1f * MathF.Sin(_roll);
            Vector2 v = new Vector2(MathF.Cos(Heading + wobble), MathF.Sin(Heading + wobble)) * _go;
            Position += (v + w.Flow(Position, Z) * 0.3f) * dt;
            w.Stir(Position, Z, v, 26f);
        }
        Oscillatoria Find(World w) {
            Oscillatoria best = null;
            float least = 380f;
            foreach (Organism o in w.Organisms) {
                if (o is not Oscillatoria { Gone: false, Held: false } a) continue;
                for (int k = 0; k < 2; k++) {
                    float d = World.Delta(Position, a.End(k == 0)).Length();
                    if (d >= least || MathF.Abs(a.EndZ(k == 0) - Z) > 34f) continue;
                    least = d;
                    best = a;
                    _front = k == 0;
                }
            }
            return best;
        }
        void Feed(World w, float dt) {
            float bite = MathF.Min(9f * dt, 3f);
            FedAt = w.Time;
            _go = Microscope.Approach(_go, 0f, 4f, dt);
            // It lines up with what it swallows.
            _spin = Microscope.Approach(_spin, Math.Clamp(Toward(_meal.Along(_front)), -0.7f, 0.7f), 2f, dt);
            Heading += _spin * dt;
            Position += w.Flow(Position, Z) * 0.2f * dt;
            _deep = _meal.EndZ(_front);
            Shape();
            _meal.Pull(_front, Mouth);
            bool more = _meal.Shorten(_front, bite);
            _ate += bite;
            Energy = MathF.Min(Energy + bite * 0.007f, 1.5f);
            _drop += bite;
            while (_drop > 1.6f) {
                _drop -= 1.6f;
                int oldest = 0;
                for (int i = 1; i < _drops.Length; i++) if (_drops[i].Age > _drops[oldest].Age) oldest = i;
                _drops[oldest].Age = 0f;
            }
            if (more && _ate < _most) return;
            _meal = null;
            _full = 25f;
            _back = 0.8f;
            w.Say(Cue.Gulp, Mouth, Z, 0.7f);
        }

        void Host(World w, float dt) {
            int n = _guests.Count;
            for (int i = 0; i < n; i++) {
                Guest g = _guests[i];
                g.Age += dt;
                if (g.In < 1f) {
                    if (g.Age > 8f) g.In = MathF.Min(g.In + dt / 14f, 1f);
                    continue;
                }
                g.R = MathF.Min(g.R + dt * 0.07f, 15f);
                Energy -= dt * 0.0011f;
                if (g.R > 14f && _guests.Count < Most) {
                    // One becomes two.
                    g.R *= 0.79f;
                    var apart = new Vector3(Rng.Bell(), Rng.Bell(), Rng.Bell());
                    _guests.Add(new Guest { At = g.At + apart, R = g.R, In = 1f });
                    g.At -= apart;
                }
            }
            for (int i = 0; i < _guests.Count; i++) {
                Guest a = _guests[i];
                if (a.In < 1f) continue;
                for (int k = i + 1; k < _guests.Count; k++) {
                    Guest b = _guests[k];
                    if (b.In < 1f) continue;
                    Vector3 d = a.At - b.At;
                    float l = MathF.Max(d.Length(), 0.1f), over = (a.R + b.R) * 0.95f - l;
                    if (over <= 0f) continue;
                    d *= over / l * MathF.Min(dt * 1.5f, 0.5f);
                    a.At += d;
                    b.At -= d;
                }
                a.At.X = Math.Clamp(a.At.X, 0.2f * _length, 0.86f * _length);
                a.At.Z = Math.Clamp(a.At.Z, -5f, 5f);
                float room = MathF.Max(_plain[Index(a.At.X)] - a.R * 0.5f, 0f), out2 = a.At.Y * a.At.Y + a.At.Z * a.At.Z;
                if (out2 > room * room) {
                    float k = room / MathF.Sqrt(out2);
                    a.At.Y *= k;
                    a.At.Z *= k;
                }
            }
            if (_guests.Count < 6) return;
            // The first ones leave while the others stay.
            _shed += dt;
            if (_shed < 16f || w.Count<Suctorian>() > 4) return;
            _shed = 0f;
            Release(w, _guests[^1]);
            _guests.RemoveAt(_guests.Count - 1);
        }
        void Release(World w, Guest g) {
            Vector3 p = _body.Map(g.At.X / _length, MathF.Sign(g.At.Y), 0f);
            w.Add(new Suctorian(World.Home(new Vector2(p.X, p.Y)), Z) { Heading = MathF.Atan2(p.Y - Position.Y, p.X - Position.X) });
        }
        protected override void Die(World w) {
            w.Add(new Remains(this, Name + ", dying", _body, _skin, 0.2f, 0.45f, 0.4f, _purple, Ink.Olive, 330));
            int room = Math.Min(9 - w.Count<Suctorian>(), _guests.Count);
            for (int i = 0; i < room; i++) Release(w, _guests[i]);
        }

        int Index(float along) {
            int i = 0;
            while (i < _body.N - 1 && _body.At[i] * _length < along) i++;
            return i;
        }
        void Shape() {
            float slim = _guests.Count > 4 ? 0.92f : 1f, wide = _size * _fission.Wide * 0.25f * slim * (0.9f + 0.1f * MathF.Min(Energy, 1f));
            _body.Bend(Position, Heading, _length, _bend, 0.02f, 1f, _time);
            Radius = _length * 0.6f + 14f;
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i];
                float w = wide * _fission.Waist(s, _pear);
                _plain[i] = MathF.Max(w, 0.05f);
                // It tapers at both ends no matter what's inside.
                float taper = 1f - MathF.Exp(-3f * _plain[i] / wide);
                foreach (Guest g in _guests) {
                    if (g.In < 1f) continue;
                    // They push the skin out where they sit under it.
                    float x = (s * _length - g.At.X) / g.R, need = (MathF.Sqrt(g.At.Y * g.At.Y + g.At.Z * g.At.Z) + g.R * 0.95f) * MathF.Exp(-x * x * 0.35f);
                    w += 2.5f * taper * MathF.Log(1f + MathF.Exp(Math.Clamp((need * taper - w) / 2.5f, -20f, 20f)));
                }
                _body.Width[i] = MathF.Max(w, 0.05f);
                _body.Depth[i] = Z;
            }
        }
        /// <summary>The mouth is on the belly, so it goes around when the body rolls.</summary>
        Vector2 MouthAt() {
            Vector3 p = _body.Map(0.17f, 0.45f * MathF.Cos(_roll), 0f);
            return new Vector2(p.X, p.Y);
        }

        public override void Draw(Canvas c) {
            float cos = MathF.Cos(_roll), sin = MathF.Sin(_roll);
            _body.Skin(c, Kind.Ciliate, _skin, 0.2f, 0.42f, 17f, _roll + _seed, 0.4f);
            _body.Cilia(c, Ink.Cytoplasm, 6f, 1.5f, 22f, 12f, 3.4f, 0.8f, 0.12f);
            for (int half = 0; half < _fission.Halves; half++) {
                float fade = _fission.Enter(c, _body, half);
                Inside(c, cos, sin);
                Fission.Leave(c, _body, fade);
            }

            foreach (Guest g in _guests) {
                float w = _body.WidthAt(g.At.X / _length), y = g.At.Y, z = g.At.Z;
                if (g.In < 1f) {
                    // From sitting on the skin to being under it.
                    float far = MathHelper.Lerp(w + g.R * 0.75f, w - g.R * 0.8f, g.In * g.In * (3f - 2f * g.In)), l = MathF.Max(MathF.Sqrt(y * y + z * z), 0.01f);
                    y *= far / l;
                    z *= far / l;
                }
                Vector3 p = _body.On(c, g.At.X / _length, (y * cos - z * sin) / w, (y * sin * 0.4f + z * cos) / w);
                Suctorian.Ball(c, p, g.R, 1f - g.In, _time + g.At.X);
            }
        }
        static readonly Func<float, float> _pear = s => MathF.Pow(MathF.Max(MathF.Sin(MathF.PI * MathF.Pow(s, 0.94f)), 0f), 0.52f) * (1f - 0.09f * Bump(s, 0.2f, 0.1f));

        void Inside(Canvas c, float cos, float sin) {
            Basket(c, cos, sin);

            // Everything it digests tints what's around it.
            float rich = 1f - 0.07f * _guests.Count;
            for (int i = 0; i < 4; i++) c.Blob(_body.On(c, 0.3f + 0.15f * i, 0.12f * MathF.Sin(i * 2f + _time * 0.1f), -0.2f), _length * 0.17f, _length * (0.17f + 0.02f * (i % 2)), _body.ForwardAt(0.5f), i == 2 ? Ink.Golden : Ink.Olive, 0.5f, 0.42f * rich, 0f, 0.85f, i * 7 + 3, 0f);

            float core = _length * 0.1f;
            c.Bead(_body.Within(c, 0.56f, 0.1f * cos, 0.1f * sin, ref core), core, Ink.Cytoplasm, 2f, 0.3f, 0f, 0.5f, 7);
            float drop = 7f * MathF.Sqrt(_time * 0.12f % 1f);
            if (drop > 0.8f) {
                Vector3 p = _body.Within(c, 0.45f, -0.5f * cos, 0.4f, ref drop);
                c.Bead(p, drop, Ink.Water, -1.8f, 0f);
                c.Bead(p, drop, Ink.Cytoplasm, 0.3f, 0.25f, 1f);
            }

            for (int i = 0; i < _drops.Length; i++) {
                Drop d = _drops[i];
                float a = d.Turn + _time * 0.03f, t = 0.88f * d.Ring * MathF.Sin(a), s = 0.52f + 0.4f * d.Ring * MathF.Cos(a), k = d.Age / Spent;
                float up = d.Up * MathF.Sqrt(MathF.Max(1f - t * t, 0f)), r = d.Size * (1.25f - 0.55f * MathF.Min(k, 1f)) * MathF.Min(0.3f + d.Age * 0.2f, 1f);
                if (r * c.Detail < 0.9f) continue;
                Vector3 p = _body.Within(c, s, t * cos - up * sin, t * sin + up * cos, ref r);
                float gold = Fade(k, 0.22f, 0.4f), purple = Fade(k, 0.62f, 0.85f);
                if (gold < 1f) c.Bead(p, r, i % 3 == 0 ? Ink.Lime : Ink.BlueGreen, 1f, 0.8f * (1f - gold), 0f, 0.4f, i & 31);
                if (gold > 0f && purple < 1f) c.Bead(p, r, i % 3 == 0 ? Ink.Rust : i % 3 == 1 ? Ink.Golden : Ink.Olive, 1f, 0.75f * gold * (1f - purple), 0f, 0.4f, i & 31);
                if (purple > 0f) c.Bead(p, r, _purple, 0.9f, 0.85f * purple, 0f, 0.2f, i & 31);
            }
        }
        static float Fade(float x, float from, float to) => Math.Clamp((x - from) / (to - from), 0f, 1f);

        /// <summary>A ring of rods that narrows toward the inside. The filament goes down the middle.</summary>
        void Basket(Canvas c, float cos, float sin) {
            Vector2 f = _body.ForwardAt(0.2f), n = new(-f.Y, f.X);
            Vector3 mouth = _body.On(c, 0.17f, 0.45f * cos, 0.45f * sin);
            var into = Vector2.Normalize(-f - n * (0.55f * cos));
            Vector2 side = new(-into.Y, into.X);
            float open = _meal != null ? _meal.Wide + 2.2f : 5f, long_ = _length * 0.17f;
            Span<Vector3> rod = stackalloc Vector3[3];
            const int rods = 16;
            for (int i = 0; i < rods; i++) {
                float a = i * MathHelper.TwoPi / rods, x = MathF.Cos(a), z = MathF.Sin(a);
                for (int k = 0; k < rod.Length; k++) {
                    float q = k / 2f, r = open * (1.35f - 0.75f * q);
                    rod[k] = mouth + new Vector3(into * (long_ * (q - 0.08f)) + side * (x * r), z * r * 0.35f);
                }
                c.Thread(rod, 0.4f, 0.3f, Ink.Cytoplasm, 1f, 0.8f);
            }
            if (_meal == null) return;
            // What's already inside winds up behind the basket.
            Span<Vector3> coil = stackalloc Vector3[14];
            for (int k = 0; k < coil.Length; k++) {
                float q = k / (coil.Length - 1f), a = MathF.Max(q - 0.35f, 0f) * 8f, r = _length * 0.1f * MathF.Min(MathF.Max(q - 0.35f, 0f) * 3f, 1f);
                coil[k] = mouth + new Vector3(into * (_length * 0.3f * MathF.Min(q * 2.2f, 1f) + r * MathF.Sin(a)) + side * (r * (1f - MathF.Cos(a))), 0f);
            }
            c.Thread(coil, _meal.Wide * 0.95f, _meal.Wide * 0.5f, Ink.BlueGreen, 0.2f, 0.85f, 0.5f, 2.9f, true);
        }

        readonly Body _body = new(Nodes);
        readonly float[] _plain = new float[Nodes];
        Drop[] _drops = new Drop[300];
        readonly List<Guest> _guests = [];
        Fission _fission = new();
        /// <summary>How long it is once it's grown.</summary>
        float _size, _seed;
        float _length => _size * _fission.Long * _body.Span;
        float _time, _timer, _look, _go = 30f, _pace = 45f, _turn, _spin, _bend, _roll, _deep, _back, _ate, _most, _full, _drop, _shed;
        bool _front;
        Oscillatoria _target, _meal;
        static readonly Ink _skin = new(0.68f, 0.66f, 0.56f);
        static readonly Ink _purple = new(0.34f, 0.13f, 0.52f);
    }

    /// <summary>
    /// A parasite looking for a host. Its young swim with hair like other ciliates, while the grown ones are balls that suck
    /// their meals through tentacles. The balls belong to the `Nassula` they live on.
    /// </summary>
    public sealed class Suctorian : Organism {
        public Suctorian(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _length = Rng.Range(17f, 21f);
            _seed = Rng.Next() * 20f;
            _wait = Rng.Range(2f, 7f);
            _roll = Rng.Angle();
            Radius = _length;
        }
        public override string Name => "Suctorian";
        public override float GoodView => 95f;
        public override Moment Moment(World w) => _host != null ? new Moment(0.65f, "looking for a host") : default;
        protected override void Die(World w) => Gone = true;

        public override void Update(World w, float dt) {
            _time += dt;
            Live(w, dt, 210f);
            _wait -= dt;
            _timer -= dt;
            if (_timer < 0f) {
                _timer = Rng.Range(0.5f, 2.5f);
                _turn = Rng.Bell() * 2f;
                // One at a time, or there would be nobody left to infect.
                _host = _wait < 0f && w.Count<Nassula>(n => n.Infected) < 3 ? (Nassula)w.Nearest(Position, Z, 420f, 30f, o => o is Nassula { Infected: false }) : null;
            }
            float turn = _turn;
            if (_host is { Gone: false }) {
                Vector2 d = World.Delta(Position, _host.Position);
                turn = Math.Clamp(Toward(d) * 4f, -4f, 4f) + _turn * 0.4f;
                Z = Microscope.Approach(Z, _host.Z, 0.8f, dt);
                if (MathF.Abs(Z - _host.Z) < 10f && _host.Reach(Position) < 6f && _host.Infect(Position)) {
                    w.Say(Cue.Gulp, Position, Z, 0.3f);
                    Gone = true;
                    return;
                }
            } else {
                Z = Microscope.Approach(Z, MathF.Sin(_time * 0.1f + _seed) * 18f, 0.3f, dt);
            }
            Heading += turn * dt;
            float speed = _host != null ? 95f : 60f;
            _roll += speed * 0.03f * dt;
            Vector2 v = Direction * speed;
            Position += (v + w.Flow(Position, Z) * 0.5f) * dt;
            w.Stir(Position, Z, v * 0.3f, 8f);
        }
        public override void Draw(Canvas c) {
            _body.Twist(Position, Z, Heading, _length, 1.1f, 0f, _roll, _roll);
            for (int i = 0; i < _body.N; i++) _body.Width[i] = MathF.Max(_length * 0.24f * MathF.Pow(MathF.Max(MathF.Sin(MathF.PI * _body.At[i]), 0f), 0.42f), 0.05f);
            _body.Skin(c, Kind.Ciliate, Ink.Cytoplasm, 0.24f, 0.6f, 4f, _seed, 0.6f);
            _body.Cilia(c, Ink.Cytoplasm, 2.6f, 1f, 9f, 26f, 1.6f, 0.8f, 0.1f);
            c.Bead(_body.On(c, 0.42f, -0.25f, 0f), _length * 0.13f, Ink.Cytoplasm, 1.2f, 0.4f, 0f, 0.4f, 2);
            Vacuole(c, _body.On(c, 0.74f, 0.35f, 0.2f), _length * 0.1f, _time + _seed);
        }

        /// <summary>A grown one, with a bit of tentacle showing when it's outside.</summary>
        public static void Ball(Canvas c, Vector3 at, float r, float outside, float time) {
            if (outside > 0.02f) {
                Span<Vector3> arm = stackalloc Vector3[3];
                for (int i = 0; i < 11; i++) {
                    float a = i * 2.4f, sway = 0.12f * MathF.Sin(time * 1.3f + i), length = (3.5f + 2f * Rng.Hash(i + 5)) * outside * (0.8f + 0.2f * MathF.Sin(time * 0.8f + i * 1.7f));
                    var d = new Vector2(MathF.Cos(a + sway), MathF.Sin(a + sway));
                    for (int k = 0; k < arm.Length; k++) arm[k] = at + new Vector3(d * (r * 0.95f + length * k / 2f), 0f);
                    c.Thread(arm, 0.3f, 0.25f, Ink.Cytoplasm, 0.9f, 1f);
                    c.Bead(arm[2], 0.75f, Ink.Cytoplasm, 1.2f, 0.8f);
                }
            }
            c.Bead(at, r, Ink.Cytoplasm, 3f, 0.85f, 0f, 0.8f, 5 + (int)(r * 3f) % 9);
            c.Bead(at, r, Ink.Cytoplasm, 1.4f, 0.8f, 1f);
            c.Bead(at + new Vector3(r * 0.2f, -r * 0.15f, 0f), r * 0.42f, Ink.Cytoplasm, 0.9f, 0.3f, 0f, 0.3f, 8);
            Vacuole(c, at + new Vector3(-r * 0.4f, r * 0.3f, r * 0.3f), r * 0.24f, time);
        }
        static void Vacuole(Canvas c, Vector3 at, float r, float time) {
            r *= MathF.Sqrt(time * 0.17f % 1f);
            if (r < 0.4f) return;
            c.Bead(at, r, Ink.Water, -1.4f, 0f);
            c.Bead(at, r, Ink.Cytoplasm, 0.3f, 0.3f, 1f);
        }

        readonly Body _body = new(20);
        readonly float _length, _seed;
        float _time, _timer, _turn, _wait, _roll;
        Nassula _host;
    }
}
