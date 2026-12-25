using System;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A ciliate shaped like a teardrop, with a neck that stretches to several times the length of its body. It stays in one place
    /// and whips its neck around until its head hits something, then pulls it in.
    /// </summary>
    public sealed class Lacrymaria : Organism {
        public Lacrymaria(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _size = Rng.Range(76f, 98f);
            _seed = Rng.Next() * 20f;
            _timer = Rng.Range(2f, 8f);
            Radius = Longest + 60f;
            for (int i = 0; i < _grains.Length; i++) {
                Vector2 d = Rng.Disc();
                _grains[i] = new Vector4(Rng.Range(0.12f, 0.92f), d.X * 0.85f, d.Y * 0.8f, 0.5f + 1.9f * MathF.Pow(Rng.Next(), 2.5f));
            }
            Shape();
        }
        const float Longest = 380f, Shortest = 26f;

        public override string Name => "Lacrymaria olor";
        public override float GoodView => 330f;
        public override float Homing => 0.3f;
        public override float Weight => 1.5f;
        public override float Girth => _size * 0.14f;
        public override float Meat => 0.3f;
        public override float Bite => 8f;
        public override float Grip => 3.6f;
        public override void Outline(Contacts c) => c.Add(_trunk);
        public override Vector2 Mouth => World.Home(_neck.Spine[0]);
        public override Moment Moment(World w) => base.Moment(w) is { Interest: > 0f } m ? m : _hunting > 0f ? new Moment(0.6f, "hunting") : default;
        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            if (t.Depth < 2f || _held != null) return;
            // It snaps back into a drop.
            _to = Shortest;
            _strike = Rng.Range(0.4f, 1f);
            _aim = null;
        }

        static bool Prey(Organism o) => o is SmallCiliate { Jumper: true } or Chlamydomonas or Euglena;
        public override bool Eats(Organism o) => Prey(o);

        public override void Update(World w, float dt) {
            _time += dt;
            _gut.Update(dt);
            Live(w, dt, 330f);
            if (_held != null && (_held.Gone || _held.Captor != this)) _held = null;
            _hunting -= dt;
            _timer -= dt;
            if (_timer < 0f) {
                _swims = !_swims && Rng.Next() < 0.6f;
                _timer = _swims ? Rng.Range(3f, 8f) : Rng.Range(14f, 34f);
                _turn = Rng.Bell() * 0.6f;
            }
            bool swims = _swims && _held == null;
            if (_held == null) Neck(w, dt, swims);
            // The neck shoots out faster than anything else in the pond.
            float rate = _held != null ? 2.6f : _aim != null ? 9f : 5f;
            _long = Microscope.Approach(_long, _to, rate, dt);
            _bend = Microscope.Approach(_bend, _bendTo, rate * 0.8f, dt);
            _wave = Microscope.Approach(_wave, _waveTo, 4f, dt);

            _speed = Microscope.Approach(_speed, swims ? 62f : -2f * MathF.Max(MathF.Sin(_time * 0.6f + _seed), 0f), 2.2f, dt);
            Vector2 away = w.Avoid(Position, Z, 10f);
            if (swims && away != Vector2.Zero) Heading += Math.Clamp(Toward(away), -1f, 1f) * 1.6f * dt;
            else Heading += (swims ? _turn : 0.12f * MathF.Sin(_time * 0.31f + _seed)) * dt;
            _curl = Microscope.Approach(_curl, swims ? _turn * 0.5f : 0.75f * MathF.Sin(_time * 0.43f + _seed), 1.2f, dt);
            Position += (Direction * _speed + w.Flow(Position, Z) * (swims ? 0.5f : 0.15f)) * dt;
            _roll += dt * (swims ? 1.8f : 0.25f);
            Z = Microscope.Approach(Z, MathF.Sin(_time * 0.05f + _seed) * 16f, 0.2f, dt);
            Shape();

            _look -= dt;
            if (_look < 0f) {
                _look = 0.5f;
                if (Energy > 1.05f && !w.InView(Position, 350f) && Rng.Next() < 0.02f && w.Room<Lacrymaria>(7)) {
                    Energy *= 0.5f;
                    w.Add(new Lacrymaria(World.Home(Position - Direction * _size), Z) { Energy = Energy });
                }
            }
        }

        void Neck(World w, float dt, bool swims) {
            _strike -= dt;
            if (_aim != null) {
                if (_aim.Gone || _aim.Captor != null) _aim = null;
                else {
                    Reach(_aim);
                    if (World.Delta(Mouth, _aim.Position).Length() < 7f + _aim.Girth * 0.6f) {
                        _held = _aim;
                        _aim.Captor = this;
                        _aim = null;
                        _to = Shortest * 1.3f;
                        _waveTo = 0.25f;
                        return;
                    }
                }
            }
            if (_strike > 0f) return;
            _aim = null;
            if (swims) {
                _to = Rng.Range(Shortest, 60f);
                _bendTo = Rng.Bell() * 0.5f;
                _waveTo = 0.15f;
                _strike = Rng.Range(0.6f, 1.5f);
                return;
            }
            Organism near = Energy < 1.15f && Rng.Next() < 0.55f ? w.Nearest(Joint, Z, Longest * 0.8f, 26f, Prey) : null;
            if (near != null && Reach(near)) {
                _aim = near;
                _hunting = 2.5f;
                _waveTo = 0.08f;
                _strike = Rng.Range(0.5f, 0.9f);
                return;
            }
            // It feels around at random, and pulls back now and then.
            float r = Rng.Next();
            _to = r < 0.25f ? Rng.Range(Shortest, 60f) : MathHelper.Lerp(80f, Longest, Rng.Next() * Rng.Next());
            _bendTo = Rng.Bell() * 2.3f;
            _waveTo = Rng.Range(0.05f, 0.55f);
            _strike = Rng.Range(0.35f, 1.5f);
        }
        Vector2 Joint => World.Home(_trunk.Spine[0]);
        /// <summary>Finds the arc that leaves along the body and ends on something. Returns false when that would take too much neck.</summary>
        bool Reach(Organism o) {
            Vector2 f = _trunk.Forward[0], d = World.Delta(Joint, o.Position);
            float a = MathF.Atan2(f.X * d.Y - f.Y * d.X, Vector2.Dot(f, d)), far = d.Length();
            if (MathF.Abs(a) > 2.1f) return false;
            float length = far * (MathF.Abs(a) < 0.05f ? 1f : a / MathF.Sin(a));
            if (length > Longest) return false;
            // It aims a little past it, so that it doesn't slow down before it gets there.
            _to = MathF.Max(length * 1.06f, Shortest);
            _bendTo = -2f * a;
            return true;
        }

        const float Pull = 1.7f;
        internal override bool Take(World w, Organism prey, float dt) {
            float before = prey.Caught;
            prey.Caught += dt;
            // It comes along with the head, then goes down the neck.
            float k = Math.Clamp((prey.Caught - Pull) / (Grip - Pull), 0f, 1f);
            k = k * k * (3f - 2f * k);
            _swallow = k;
            Vector3 at = k < 0.6f ? _neck.Map(k / 0.6f, 0f, 0f) : _trunk.Map((k - 0.6f) * 0.8f, 0f, 0f);
            var to = new Vector2(at.X, at.Y);
            if (k == 0f) to += _neck.Forward[0] * prey.Girth * 0.7f;
            Vector2 way = k < 0.6f ? _neck.ForwardAt(k / 0.6f) : _trunk.ForwardAt((k - 0.6f) * 0.8f);
            prey.Position = World.Home(prey.Position + World.Delta(prey.Position, World.Home(to)) * (1f - MathF.Exp(-16f * dt)));
            prey.Z = Microscope.Approach(prey.Z, Z, 5f, dt);
            prey.LineUp(way, 1f - MathF.Exp(-4f * dt));
            prey.Carried();
            if (before < Pull && prey.Caught >= Pull) w.Say(Cue.Gulp, Mouth, Z, 0.8f);
            if (prey.Caught < Grip) return false;
            _held = null;
            _swallow = 0f;
            _strike = Rng.Range(1f, 3f);
            return true;
        }
        public override void Digest(Organism prey) {
            base.Digest(prey);
            _gut.Add(prey, 6.5f, 0.42f, Rng.Range(-0.3f, 0.3f), 1.5f, 0.32f);
        }
        public override void Carried() => Shape();
        protected override void Die(World w) => w.Add(new Remains(this, "Lacrymaria olor, dying", _trunk, _skin, 0.2f, 0.5f, 0.5f, Ink.Cytoplasm, Ink.Olive, 170));

        void Shape() {
            _trunk.Bend(Position, Heading, _size, _curl, 0.03f, 1f, _time);
            // The more neck there is outside, the thinner everything gets.
            float slim = 1f - 0.2f * MathF.Min(_long / Longest, 1f), wide = _size * 0.155f * slim, neck = 2.1f + 2.2f * MathF.Exp(-_long / 45f);
            for (int i = 0; i < _trunk.N; i++) {
                float s = _trunk.At[i], front = MathF.Min(s / 0.5f, 1f), back = Math.Clamp((s - 0.5f) / 0.5f, 0f, 1f);
                front = front * front * (3f - 2f * front);
                float girth = MathHelper.Lerp(neck * 1.25f, wide, front) * MathF.Pow(1f - back * back, 0.8f);
                girth = MathF.Max(girth, MathF.Max(Lump(_long + s * _size), _gut.Widest * 1.05f * Bump(s, 0.42f, 0.2f)));
                _trunk.Width[i] = MathF.Max(girth, 0.15f);
                _trunk.Depth[i] = Z;
            }
            float phase = _time * 5f, twist = _wave * MathF.Min(_long / 120f, 1f);
            // Turned so that it leaves the body without a corner.
            float start = MathF.Atan2(_trunk.Forward[0].Y, _trunk.Forward[0].X) - _bend * 0.5f - twist * MathF.Sin(Waves * MathHelper.TwoPi - phase);
            _neck.Bend(Vector2.Zero, start, _long, _bend, twist, Waves, phase, 1.5f);
            _neck.Anchor(_trunk.Spine[0]);
            for (int i = 0; i < _neck.N; i++) {
                float s = _neck.At[i], arc = s * _long, tip = MathF.Min(arc / 3.2f, 1f);
                float w = neck * (0.8f + 0.45f * s * s * s) * MathF.Sqrt(tip * (2f - tip)) + 0.9f * Bump(arc, 3.5f, 3f);
                // What it swallowed stretches the neck on its way down.
                w = MathF.Max(w, Lump(arc));
                _neck.Width[i] = MathF.Max(w, 0.1f);
                _neck.Depth[i] = Z + (1f - s) * 5f * MathF.Sin(_time * 0.9f + _seed) * MathF.Min(_long / 150f, 1f);
            }
        }
        /// <summary>How wide the skin has to be to get around what it's swallowing, at a distance from the mouth.</summary>
        float Lump(float at) {
            if (_held == null || _swallow <= 0f) return 0f;
            float meal = _swallow < 0.6f ? _swallow / 0.6f * _long : _long + (_swallow - 0.6f) * 0.8f * _size, wide = _held.Girth * 1.1f + 1.5f;
            // The lips close around it.
            float lip = MathF.Min(at / wide, 1f);
            return wide * MathF.Min(_swallow * 14f, 1f) * MathF.Sqrt(lip * (2f - lip)) * Bump(at, meal, _held.HalfLength * 1.2f + 3f);
        }
        const float Waves = 0.8f;

        public override void Draw(Canvas c) {
            _neck.Skin(c, Kind.Ciliate, _skin, 0.42f, 0.5f, 6f, _roll, 0.5f);
            _trunk.Skin(c, Kind.Ciliate, _skin, 0.24f, 0.5f, 13f, _roll, 0.65f);
            _trunk.Cilia(c, Ink.Cytoplasm, 4.5f, 1.5f, 14f, 18f, 2.4f, 0.65f, 0.1f, 0.08f, 1f);
            _neck.Cilia(c, Ink.Cytoplasm, 3.6f, 1.6f, 16f, 20f, 2f, 0.45f, 0.09f, 0.06f, 0.96f);
            // The head, with a crown of longer hair behind the mouth.
            Vector2 f = _neck.Forward[0], n = new(-f.Y, f.X);
            Vector3 head = _neck.On(c, 0f, 0f, 0f) - new Vector3(f * 2.2f, 0f);
            c.Blob(head, 3.4f, 2.5f, f, Ink.Cytoplasm, 1.7f, 0.7f, 0f, 0.3f, 2);
            Color color = Ink.Cytoplasm.WithAlpha(1f);
            for (int side = -1; side <= 1; side += 2) {
                Vector2 a = -f * 3.4f + n * (side * 2.4f), b = f * 0.6f + n * (side * 1.7f);
                Body.Hair(c, color, head, a, b, Vector2.Normalize(n * side - f * 0.7f), Vector2.Normalize(n * side + f * 0.5f), head.Z, 0f, 4f, -_time * 26f, -_time * 26f + 1.6f, 6.5f, 0.9f, 2.6f, 1.6f, 1.6f, 0.14f);
            }

            float drop = MathF.Max(_size * 0.055f * (1f + MathF.Sin(_time * 0.5f + _seed)), 0.8f);
            Vector3 vacuole = _trunk.Within(c, 0.84f, 0f, 0.2f, ref drop);
            c.Bead(vacuole, drop, Ink.Water, -1.2f, 0f);
            c.Bead(vacuole, drop, Ink.Cytoplasm, 0.3f, 0.3f, 1f);
            for (int k = 0; k < 2; k++) {
                float r = _size * 0.062f;
                c.Bead(_trunk.Within(c, 0.5f + 0.1f * k, 0.15f * (k * 2 - 1), 0f, ref r), r, Ink.Cytoplasm, 1.4f, 0.4f, 0f, 0.4f, k + 5);
            }
            _gut.Draw(c, _trunk, 0.75f);
            float cos = MathF.Cos(_roll), sin = MathF.Sin(_roll);
            for (int i = 0; i < _grains.Length; i++) {
                Vector4 g = _grains[i];
                float r = g.W;
                if (r * c.Detail < 1f) continue;
                Vector3 p = _trunk.Within(c, g.X, g.Y * cos - g.Z * sin, g.Y * sin + g.Z * cos, ref r);
                c.Bead(p, r, i % 9 == 0 ? Ink.Lime : i % 5 == 0 ? Ink.Olive : i % 11 == 0 ? Ink.Golden : Ink.Cytoplasm, 1.3f, 0.45f, i % 4 == 0 ? 0.5f : 0f);
            }
        }

        readonly Body _trunk = new(34), _neck = new(60);
        readonly Gut _gut = new();
        readonly Vector4[] _grains = new Vector4[130];
        readonly float _size, _seed;
        float _time, _timer, _strike, _look, _hunting, _turn, _speed, _curl, _roll, _swallow;
        float _long = 60f, _to = 60f, _bend, _bendTo, _wave, _waveTo = 0.2f;
        bool _swims;
        Organism _aim, _held;
        static readonly Ink _skin = new(0.74f, 0.75f, 0.71f);
    }
}
