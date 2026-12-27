using System;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>A large flat golden ciliate with a hooked beak, that slides over debris looking for something to swallow.</summary>
    public sealed class Loxodes : Organism {
        public Loxodes(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _full = Rng.Range(210f, 290f);
            Radius = _length * 0.6f + 40f;
            _seed = Rng.Next() * 20f;
            for (int i = 0; i < _spots.Length; i++) {
                Vector2 d = Rng.Disc();
                _spots[i] = new Vector4(0.5f + d.X * 0.4f, d.Y * 0.84f, Rng.Range(-0.8f, 0.8f), 0.5f + 2.2f * MathF.Pow(Rng.Next(), 4f));
            }
        }

        public override string Name => "Loxodes magnus";
        public override float GoodView => 330f;
        public override float Homing => 0.2f;
        public override float Weight => 6f;
        public override void Outline(Contacts c) => c.Add(_body);
        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            _bend = Math.Clamp(_bend + t.Turn * (t.At > 0.5f ? 2f : -2f), -1.2f, 1.2f);
            if (t.Ahead < 0.3f || t.Depth < 3f || _go <= 0f) return;
            _go = -14f;
            _timer = Rng.Range(1f, 2.4f);
            _turn = Rng.Range(0.2f, 0.5f) * Away(t);
        }
        public override Moment Moment(World w) => base.Moment(w) is { Interest: > 0f } m ? m : _fission.Going ? _fission.Moment : _hunting > 0f ? new Moment(0.65f, "hunting") : default;

        public override void Update(World w, float dt) {
            _time += dt;
            _gut.Update(dt);
            Live(w, dt, 270f);
            _look -= dt;
            _hunting -= dt;
            if (_look < 0f) {
                _look = 0.3f;
                _prey = Energy < 1.1f && !_fission.Going ? w.Nearest(Position + Direction * _length * 0.3f, Z, 130f, 20f, Prey) : null;
                if (_prey != null && World.Delta(Mouth, _prey.Position).Length() < 20f) {
                    _prey.Captor = this;
                    _prey = null;
                }
                // It loses sight of things all the time, so the caption waits a little.
                if (_prey != null) _hunting = 2f;
                if (Energy > 1.05f && _fission.Ready && Rng.Next() < 0.02f && w.Room<Loxodes>(9)) _fission.Start();
            }
            if (_fission.Update(dt)) {
                Energy *= 0.5f;
                w.Say(Cue.Divide, Position, Z);
                w.Add(new Loxodes(World.Home(Position - Direction * _length * 0.5f), Z) { Heading = Heading, Energy = Energy, _fission = new(Fission.Born), _full = _full, _seed = _seed, _spots = _spots, _time = _time, _bend = _bend, _speed = _speed });
                Position += Direction * _length * 0.5f;
            }
            // What it swallows sticks out for a while.
            Radius = _length * 0.6f + 40f;
            _timer -= dt;
            if (_timer < 0f) {
                bool back = _go > 0f && Rng.Next() < 0.3f;
                _go = back ? -14f : Rng.Range(16f, 34f);
                _timer = back ? Rng.Range(1f, 2.4f) : Rng.Range(4f, 11f);
                _turn = Rng.Range(-0.32f, 0.32f);
            }
            _speed = Microscope.Approach(_speed, _go * _fission.Pace, 1.6f, dt);
            _bend = Microscope.Approach(_bend, _turn * 2.2f + MathF.Sin(_time * 0.7f) * 0.18f, 0.9f, dt);
            Vector2 away = w.Avoid(Position, Z, 20f);
            if (away != Vector2.Zero) Heading += Math.Clamp(Cross(Direction, away), -1f, 1f) * dt * 0.7f;
            if (_prey != null && !_prey.Gone && _go > 0f) {
                float turn = Toward(World.Delta(Mouth, _prey.Position));
                Heading += Math.Clamp(turn, -0.8f, 0.8f) * dt;
                _go = 34f;
            } else {
                Heading += _turn * dt;
            }
            Vector2 v = Direction * _speed;
            Position += v * dt;
            w.Stir(Position, Z, v, 32f);
            Z = Microscope.Approach(Z, MathF.Sin(_time * 0.06f + _seed) * 16f, 0.2f, dt);
        }
        static bool Prey(Organism o) => o is Chlamydomonas or Euglena or Diatom { Long: false, Empty: false } or SmallCiliate;
        public override bool Eats(Organism o) => Prey(o);
        public override Vector2 Mouth => World.Home(Position + Direction * _length * 0.44f);
        public override void Digest(Organism prey) {
            base.Digest(prey);
            _gut.Add(prey, prey.Bite * 1.5f, 0.3f, Rng.Range(-0.4f, 0.4f), 3f);
        }
        protected override void Die(World w) => w.Add(new Remains(this, "Loxodes magnus, dying", _body, _skin, 0.12f, 1.05f, 0.45f, _skin, Ink.Rust, 800));
        static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

        public override void Draw(Canvas c) {
            _body.Bend(Position, Heading, _length, _bend, 0.05f, 1f, _time * 1.1f);
            float wide = _full * 0.135f * _fission.Wide;
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i];
                _body.Width[i] = MathF.Max(wide * _fission.Waist(s, _leaf), 0.05f);
                _body.Spine[i] += _body.Side[i] * (wide * 0.55f * Bump(s, 0f, 0.13f));
                // The front lifts off the glass and goes out of focus.
                _body.Depth[i] = Z + 13f * MathF.Pow(1f - s, 3f) * (0.5f + 0.5f * MathF.Sin(_time * 0.5f)) + 3f * MathF.Sin(s * 5f + _time);
            }
            _body.Flatness = 0.3f;
            _body.Skin(c, Kind.Ciliate, _skin, 0.12f, 1.05f, 15f, _seed, 0.45f);
            _body.Cilia(c, Ink.Golden, 5.5f, 1.6f, 28f, 8f, 3f, 0.5f, 0.12f);
            for (int half = 0; half < _fission.Halves; half++) {
                float fade = _fission.Enter(c, _body, half);
                Inside(c);
                if (half == 0) _gut.Draw(c, _body, 0.72f);
                Fission.Leave(c, _body, fade);
            }
        }
        static readonly Func<float, float> _leaf = s =>
            MathF.Pow(MathF.Max(MathF.Sin(MathF.PI * MathF.Pow(s, 0.84f)), 0f), 0.5f) * (1f - 0.3f * MathF.Pow(s, 3f)) * (0.72f + 0.28f * MathF.Min(s * 3.5f, 1f)) * (1f - 0.34f * Bump(s, 0.11f, 0.09f));

        void Inside(Canvas c) {
            c.Blob(_body.On(c, 0.12f, 0.45f, 0.2f), 20f, 3f, _body.ForwardAt(0.12f), Ink.Brown, 1.2f, 0.9f, 0.3f, 0.6f, 3);
            for (int i = 0; i < _spots.Length; i++) {
                Vector4 g = _spots[i];
                if (g.W * c.Detail < 1.1f) continue;
                c.Bead(_body.On(c, g.X, g.Y, g.Z), g.W, i % 7 == 0 ? Ink.Rust : i % 4 == 0 ? Ink.Olive : _skin, 0.9f, 0.5f);
            }
            for (int i = 0; i < 6; i++) {
                float s = 0.24f + i * 0.105f;
                Vector3 p = _body.On(c, s, -0.62f + 0.12f * MathF.Sin(i * 2f), 0.4f);
                c.Bead(p, 4.4f, Ink.Water, -1.1f, 0f);
                c.Bead(p, 4.4f, Ink.Golden, 0.2f, 0.25f, 1f);
                c.Bead(p, 1.5f, Ink.Cytoplasm, 1.1f, 0.5f);
            }
            for (int i = 0; i < 4; i++) {
                Vector3 p = _body.On(c, 0.34f + i * 0.13f, 0.3f * MathF.Sin(i * 1.7f + _seed), 0f);
                if (i == 1) c.Bead(p, 9.5f, Ink.Rust, 2.2f, 1.1f, 0.12f, 0.45f, 5);
                else c.Bead(p, 6f + i, Ink.Golden, 1.7f, 0.45f, 0f, 0.6f, i);
            }
        }

        readonly Body _body = new(43);
        Fission _fission = new();
        Vector4[] _spots = new Vector4[210];
        float _full, _seed;
        float _length => _full * _fission.Long;
        float _time, _timer, _go = 20f, _speed, _turn, _bend, _look, _hunting;
        Organism _prey;
        readonly Gut _gut = new();
        static readonly Ink _skin = new(0.74f, 0.62f, 0.28f);
    }

    /// <summary>Small ciliates that dart around: `Coleps` in its barrel of plates, and `Halteria`, which jumps.</summary>
    public sealed class SmallCiliate : Organism {
        public SmallCiliate(Vector2 position, float z, bool jumper) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _jumper = jumper;
            _full = jumper ? Rng.Range(24f, 32f) : Rng.Range(46f, 60f);
            Radius = _length + 11f;
            _seed = Rng.Next() * 20f;
            _timer = Rng.Range(0f, 3f);
        }

        public bool Jumper => _jumper;
        public override string Name => _jumper ? "Halteria" : "Coleps hirtus";
        public override float GoodView => 130f;
        public override float Homing => 0.5f;
        public override float Weight => _jumper ? 0.5f : 1f;
        public override void Outline(Contacts c) {
            float wide = _length * (_jumper ? 0.42f : 0.23f);
            for (int i = -1; i <= 1; i++) c.Add(Position + Direction * (i * (_length * 0.5f - wide)), wide, Z, wide, 0.5f - i * 0.4f);
        }
        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            if (_jumper) {
                // Any touch sets it off.
                if (_speed > 60f) return;
                Heading = MathF.Atan2(t.Normal.Y, t.Normal.X) + Rng.Bell() * 0.7f;
                _speed = Rng.Range(500f, 900f);
                w.Say(Cue.Jump, Position, Z);
                _timer = Rng.Range(0.8f, 5f);
            } else if (!_latched && t.Ahead > 0.3f) {
                Heading += Away(t) * 5f * dt;
            }
        }
        public override Moment Moment(World w) => _fission.Going ? _fission.Moment : _latched ? new Moment(0.3f, "feeding") : base.Moment(w);
        public override float Meat => 0.2f;
        public override float Bite => _length * 0.2f;
        public override float Girth => _full * _fission.Wide * (_jumper ? 0.44f : 0.235f);
        public override float HalfLength => _length * 0.5f;
        public override Ink Tint => Ink.Olive;
        public override void Digest(Organism prey) {
            base.Digest(prey);
            _gut.Add(prey, prey.Bite * 1.2f, 0.4f, Rng.Range(-0.3f, 0.3f), 2f);
        }
        public override Vector2 Mouth => World.Home(Position + Direction * _length * 0.5f);
        static bool Prey(Organism o) => o is Chlamydomonas or Remains;
        public override bool Eats(Organism o) => Prey(o);
        protected override void Die(World w) {
            if (_drawn) w.Add(new Remains(this, _jumper ? "Halteria, dying" : "Coleps hirtus, dying", _body, _jumper ? Ink.Cytoplasm : _armor, 0.2f, 0.55f, 0.6f, Ink.Lime, Ink.Olive, 110));
        }
        /// <summary>A dying cell can be smelled from far away. Anything else has to be close.</summary>
        Organism Smell(World w) => w.Nearest(Position, Z, 850f, 90f, o => o is Remains { Fresh: true }) ?? w.Nearest(Position, Z, 420f, 45f, Prey);
        /// <summary>`Halteria` lives on bacteria. `Coleps` cleans up the dead, in packs when there's a lot to clean.</summary>
        void Feed(World w) {
            if (_jumper) {
                Energy = MathF.Min(Energy + 0.06f * w.Plankton.Eat(World.Home(Position), Z, 19f), 1.3f);
            } else {
                _prey = Energy < 1.2f && !_fission.Going ? Smell(w) : null;
                if (_prey is Chlamydomonas && World.Delta(Position, _prey.Position).Length() > 110f) _prey = null;
                if (_prey is Remains r) {
                    if (_latched ? r.Nibble(_spot) : r.Nibble(Mouth, 16f)) {
                        Energy += 0.05f;
                        // The crumbs pile up into a bubble every now and then.
                        if (_crumbs++ % 30 == 0) _gut.Add(r.Tint, _length * 0.09f, 0.3f, Rng.Range(-0.4f, 0.4f));
                    }
                    _deep = r.Z;
                } else if (_prey != null && World.Delta(Mouth, _prey.Position).Length() < 11f) {
                    _prey.Captor = this;
                    _prey = null;
                }
            }
            if (Energy > 1f && !_latched && _fission.Ready && Rng.Next() < 0.02f && Rng.Next() > w.CountSmall(_jumper) / 14f) _fission.Start();
        }

        public override void Update(World w, float dt) {
            Live(w, dt, _jumper ? 240f : 620f);
            _gut.Update(dt);
            _look -= dt;
            if (_look < 0f) {
                _look = 0.3f;
                Feed(w);
            }
            if (_fission.Update(dt)) {
                Energy *= 0.5f;
                w.Say(Cue.Divide, Position, Z, 0.6f);
                w.Add(new SmallCiliate(World.Home(Position - Direction * _length * 0.5f), Z, _jumper) { Heading = Heading, Energy = Energy, _fission = new(Fission.Born), _full = _full, _seed = _seed, _roll = _roll });
                Position += Direction * _length * 0.5f;
            }
            Radius = _length + 11f;
            _timer -= dt;
            if (_jumper) {
                if (_timer < 0f && !_fission.Going) {
                    _timer = Rng.Range(0.8f, 5f);
                    Heading += Rng.Bell() * 2.5f;
                    _speed = Rng.Range(500f, 900f);
                    w.Say(Cue.Jump, Position, Z);
                }
                _speed = Microscope.Approach(_speed, 5f, 7f, dt);
            } else {
                if (_timer < 0f) {
                    _timer = Rng.Range(1f, 5f);
                    _turn = Rng.Bell() * 1.6f;
                }
                _speed = Microscope.Approach(_speed, _prey is Remains { Fresh: true } ? 120f : 48f * _fission.Pace, 2f, dt);
                _latched = false;
                if (_prey is Remains dying && dying.Hold(_spot, _flank, out Vector2 skin, out Vector2 inward)) {
                    // Mouth first against the skin, next to everyone else.
                    Vector2 d = World.Delta(Position, World.Home(skin - inward * _length * 0.44f));
                    _latched = d.Length() < 26f;
                    if (_latched) {
                        Position += d * (1f - MathF.Exp(-3f * dt));
                        Heading += Toward(inward) * (1f - MathF.Exp(-5f * dt)) + MathF.Sin(w.Time * 12f + _seed) * 0.5f * dt;
                        _speed = 0f;
                    } else {
                        Heading += Math.Clamp(Toward(d) * 3f, -4f, 4f) * dt;
                    }
                } else if (_prey != null && !_prey.Gone) {
                    Vector2 d = World.Delta(Position, _prey is Remains ? _prey.Center : _prey.Position);
                    // Around a carcass they keep circling back instead of parking on it.
                    if (d.Length() > 30f) Heading += Math.Clamp(Toward(d) * 2.5f, -3.5f, 3.5f) * dt;
                    else Heading += _turn * 1.5f * dt;
                } else {
                    Heading += _turn * dt;
                }
            }
            _spin = Microscope.Approach(_spin, 3f * MathF.Min(_speed / 48f, 1f), 5f, dt);
            _roll += _spin * dt;
            Vector2 away = w.Avoid(Position, Z, 8f);
            if (away != Vector2.Zero && !_jumper) Heading += MathF.Sign(Direction.X * away.Y - Direction.Y * away.X + 0.01f) * dt * 2.4f;
            Vector2 v = Direction * _speed;
            Position += (v + w.Flow(Position, Z) * 0.5f) * dt;
            Z = _prey is Remains ? Microscope.Approach(Z, _deep, 1f, dt) : Microscope.Approach(Z, MathF.Sin(w.Time * 0.13f + _seed) * 28f, 0.3f, dt);
            if (_speed > 20f) w.Stir(Position, Z, v * 0.4f, 12f);
        }

        public override void Draw(Canvas c) {
            float wide = Girth, hair = 1f - Limp;
            float shift = MathF.Cos(_roll), lift = MathF.Sin(_roll);
            _body.Bend(Position, Heading, _length, 0f);
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i];
                _body.Width[i] = MathF.Max(wide * _fission.Waist(s, _jumper ? _pear : _barrel), 0.05f);
                _body.Depth[i] = Z;
            }
            _drawn = true;
            _body.Skin(c, Kind.Ciliate, _jumper ? Ink.Cytoplasm : _armor, 0.2f, 0.55f, _jumper ? 5f : 10f, _roll, _jumper ? 0.1f : 1f);
            for (int half = 0; half < _fission.Halves; half++) {
                float fade = _fission.Enter(c, _body, half);
                Inside(c, wide, hair, shift, lift);
                if (!_jumper && half == 0) _gut.Draw(c, _body, 0.7f);
                Fission.Leave(c, _body, fade);
            }
        }
        static readonly Func<float, float> _pear = s => MathF.Pow(MathF.Max(MathF.Sin(MathF.PI * s), 0f), 0.55f), _barrel = s => MathF.Pow(MathF.Max(MathF.Sin(MathF.PI * s), 0f), 0.36f);

        void Inside(Canvas c, float wide, float hair, float shift, float lift) {
            if (_jumper) {
                _body.Cilia(c, Ink.Cytoplasm, 11f, 2.2f, 16f, 22f, 3f, 1.2f * hair, 0.22f, 0f, 0.3f);
                _body.Cilia(c, Ink.Cytoplasm, 15f, 9f, 60f, 0.8f, 0.3f, hair, 0.13f, 0.35f, 0.75f);
            } else {
                _body.Cilia(c, Ink.Cytoplasm, 6.5f, 2.6f, 15f, 16f, 4f, 0.9f * hair, 0.14f);
                for (int i = 1; i < 5; i++) c.Blob(_body.On(c, i * 0.2f, 0f, 0f), _fission.Going ? _body.WidthAt(i * 0.2f) : wide * 0.93f, 0.8f, _body.Side[_body.N / 2], _armor, 0.5f, 0.5f);
            }
            for (int i = 0; i < 9; i++) {
                float h = Rng.Hash(i * 23 + (int)(_seed * 50f)), g = Rng.Hash(i * 41 + 9);
                float t = (g - 0.5f) * 1.2f, u = (h - 0.5f) * 1.2f;
                float r = 1f + 2.6f * g;
                c.Bead(_body.Within(c, 0.2f + 0.6f * h, t * shift - u * lift, t * lift + u * shift, ref r), r, i % 3 == 0 ? Ink.Lime : i % 3 == 1 ? Ink.Olive : Ink.Cytoplasm, 1f, 0.6f, 0f, 0.5f, i);
            }
        }

        readonly Body _body = new(37);
        readonly bool _jumper;
        Fission _fission = new();
        float _full, _seed;
        float _length => _full * _fission.Long;
        float _timer, _turn, _speed, _spin, _roll, _look, _deep;
        bool _drawn, _latched;
        int _crumbs;
        readonly Gut _gut = new(25f);
        readonly float _spot = Rng.Range(0.08f, 0.85f), _flank = Rng.Next() < 0.5f ? -0.92f : 0.92f;
        Organism _prey;
        static readonly Ink _armor = new(0.62f, 0.56f, 0.4f);
    }
}
