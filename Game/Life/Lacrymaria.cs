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
            _full = Rng.Range(76f, 98f);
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
        public override float Girth => _thick * 0.14f;
        public override float Meat => 0.3f;
        public override float Bite => 8f;
        public override float Grip => 3.6f;
        public override void Outline(Contacts c) => c.Add(_trunk);
        public override Vector2 Mouth => World.Home(_neck.Spine[0]);
        public override Moment Moment(World w) => base.Moment(w) is { Interest: > 0f } m ? m : _fission.Going ? _fission.Moment : _hunting > 0f ? new Moment(0.6f, "hunting") : default;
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
            if (_fission.Update(dt)) Part(w);
            _ease = MathF.Max(_ease - dt / 2f, 0f);
            _hunting -= dt;
            _timer -= dt;
            if (_timer < 0f && !_fission.Going) {
                _swims = !_swims && Rng.Next() < 0.6f;
                _timer = _swims ? Rng.Range(3f, 8f) : Rng.Range(14f, 34f);
                _turn = Rng.Bell() * 0.6f;
            }
            bool swims = _swims && _held == null && !_fission.Going;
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
            _young?.Cling(this, dt);

            _look -= dt;
            if (_look < 0f) {
                _look = 0.5f;
                if (Energy > 1.05f && _held == null && _fission.Ready && Rng.Next() < 0.02f && w.Room<Lacrymaria>(7)) Divide();
            }
        }

        /// <summary>The back half is already a cell of its own, and only its neck shows until they come apart.</summary>
        void Divide() {
            _fission.Start();
            _aim = null;
            _strike = 0f;
            _young = new Lacrymaria(Position, Z) { _full = _full, _seed = _seed, _grains = _grains, _fission = new(Fission.Born), _side = Rng.Next() < 0.5f ? 1f : -1f, _long = 0f };
            _young.Cling(this, 0f);
        }
        void Part(World w) {
            Lacrymaria young = _young;
            _young = null;
            Energy *= 0.5f;
            w.Say(Cue.Divide, World.Home(_trunk.Spine[_trunk.N / 2]), Z);
            Vector2 back = Middle(0.75f);
            young._trunk.Origin = _trunk.Origin + _trunk.Length * 0.5f;
            young._trunk.Take(_trunk, 0.5f, 0.5f);
            _trunk.Take(_trunk, 0f, 0.5f);
            Leave(Middle(0.25f), this);
            young.Leave(back, this);
            young.Energy = Energy;
            young._swims = false;
            young._timer = Rng.Range(5f, 12f);
            _swims = true;
            _timer = 5f;
            w.Add(young);
        }
        /// <summary>Starts out with its half of the body right where it was.</summary>
        void Leave(Vector2 middle, Lacrymaria from) {
            _ease = 1f;
            _curl = from._curl * 0.5f;
            _strike = Rng.Range(1f, 2f);
            Position = middle;
            Shape();
            Position = World.Home(Position + middle - Middle(0.5f));
            Shape();
        }
        Vector2 Middle(float s) => _trunk.Place(s, 0f, 0f) is var p ? new Vector2(p.X, p.Y) : default;
        /// <summary>Follows the cell that it's still a part of, while its neck grows out of the side.</summary>
        void Cling(Lacrymaria from, float dt) {
            _time = from._time;
            _roll = from._roll;
            Heading = from.Heading;
            Z = from.Z;
            float apart = 1f - from._fission.Amount, grown = Ease((from._fission.Split - 0.1f) / 0.9f);
            _to = _long = grown * (40f + 16f * MathF.Sin(_time * 0.7f));
            _bend = _bendTo = _side * -0.9f + 0.8f * MathF.Sin(_time * 0.9f + 1f);
            _wave = _waveTo = 0.3f;
            _lean = _side * (0.55f + 0.7f * apart);
            _shown = MathF.Min(grown * 6f, 1f);
            Vector2 way = from._trunk.ForwardAt(0.5f), side = new(-way.Y, way.X);
            ShapeNeck(from.Middle(0.5f) + side * (_side * from._trunk.WidthAt(0.5f) * 0.8f * apart), way, _lean, MathF.Min(grown * 2.5f, 1f));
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
            if (swims || _fission.Going) {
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
            _trunk.Bend(Position, Heading, _length, _curl, 0.03f, 1f, _time);
            _trunk.Girth = _full * 0.155f;
            for (int i = 0; i < _trunk.N; i++) {
                float s = _trunk.At[i], girth = Drop(s, 1f);
                if (_fission.Going) girth = MathHelper.Lerp(girth, s < 0.5f ? Drop(s * 2f, Fission.Narrow) : _young.Drop(s * 2f - 1f, 1f), _fission.Amount);
                girth = MathF.Max(girth, MathF.Max(Lump(_long + s * _length), _gut.Widest * 1.05f * Bump(s / (1f - 0.5f * _fission.Near), 0.42f, 0.2f)));
                _trunk.Width[i] = MathF.Max(girth, 0.15f);
                _trunk.Depth[i] = Z;
            }
            _trunk.Ease(0.5f, Ease(_ease));
            ShapeNeck(_trunk.Spine[0], _trunk.Forward[0], _lean * Ease(_ease), 1f);
        }
        float Thin => 2.1f + 2.2f * MathF.Exp(-_long / 45f);
        /// <summary>Half the width at a point along a whole cell. The more neck there is outside, the thinner everything gets.</summary>
        float Drop(float s, float narrow) {
            float wide = _full * 0.155f * _fission.Wide * narrow * (1f - 0.2f * MathF.Min(_long / Longest, 1f));
            float back = Math.Clamp((s - 0.5f) / 0.5f, 0f, 1f);
            return MathHelper.Lerp(Thin * 1.25f, wide, Ease(s * 2f)) * MathF.Pow(1f - back * back, 0.8f);
        }
        static float Ease(float x) {
            x = Math.Clamp(x, 0f, 1f);
            return x * x * (3f - 2f * x);
        }
        /// <param name="way">Which way the body points where the neck leaves it.</param>
        void ShapeNeck(Vector2 root, Vector2 way, float lean, float grown) {
            float neck = Thin * grown, phase = _time * 5f, twist = _wave * MathF.Min(_long / 120f, 1f);
            // Turned so that it leaves the body without a corner.
            float start = MathF.Atan2(way.Y, way.X) + lean - _bend * 0.5f - twist * MathF.Sin(Waves * MathHelper.TwoPi - phase);
            _neck.Bend(Vector2.Zero, start, _long, _bend, twist, Waves, phase, 1.5f);
            _neck.Anchor(root);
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
            float meal = _swallow < 0.6f ? _swallow / 0.6f * _long : _long + (_swallow - 0.6f) * 0.8f * _length, wide = _held.Girth * 1.1f + 1.5f;
            // The lips close around it.
            float lip = MathF.Min(at / wide, 1f);
            return wide * MathF.Min(_swallow * 14f, 1f) * MathF.Sqrt(lip * (2f - lip)) * Bump(at, meal, _held.HalfLength * 1.2f + 3f);
        }
        const float Waves = 0.8f;

        public override void Draw(Canvas c) {
            _trunk.Skin(c, Kind.Ciliate, _skin, 0.24f, 0.5f, 13f, _roll, 0.65f, 1f, 1.75f);
            for (int half = 0; half < _fission.Halves; half++) {
                float fade = _fission.Enter(c, _trunk, half);
                Fill(c, half);
                Fission.Leave(c, _trunk, fade);
            }
            DrawNeck(c);
            if (_young == null) return;
            float all = c.Fade;
            c.Fade = all * _young._shown;
            _young.DrawNeck(c);
            c.Fade = all;
        }
        void DrawNeck(Canvas c) {
            _neck.Skin(c, Kind.Ciliate, _skin, 0.42f, 0.5f, 6f, _roll, 0.5f);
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
        }
        /// <summary>What's in the body, for each half while it divides.</summary>
        void Fill(Canvas c, int half) {
            _trunk.Cilia(c, Ink.Cytoplasm, 4.5f, 1.5f, 14f, 18f, 2.4f, 0.65f, 0.1f, 0.08f, 1f);
            float drop = MathF.Max(_thick * 0.055f * (1f + MathF.Sin(_time * 0.5f + _seed)), 0.8f);
            Vector3 vacuole = _trunk.Within(c, 0.84f, 0f, 0.2f, ref drop);
            c.Bead(vacuole, drop, Ink.Water, -1.2f, 0f);
            c.Bead(vacuole, drop, Ink.Cytoplasm, 0.3f, 0.3f, 1f);
            for (int k = 0; k < 2; k++) {
                float r = _thick * 0.062f;
                c.Bead(_trunk.Within(c, 0.5f + 0.1f * k, 0.15f * (k * 2 - 1), 0f, ref r), r, Ink.Cytoplasm, 1.4f, 0.4f, 0f, 0.4f, k + 5);
            }
            if (half == 0) _gut.Draw(c, _trunk, 0.75f);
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
        Vector4[] _grains = new Vector4[130];
        Fission _fission = new();
        Lacrymaria _young;
        /// <summary>How much of its last pose is left from before it was a cell of its own, and how far its neck leaned over.</summary>
        float _ease, _lean;
        float _full, _seed, _side, _shown;
        float _length => _full * _fission.Long;
        /// <summary>The size of what's inside goes with how wide it is.</summary>
        float _thick => _full * _fission.Wide * MathHelper.Lerp(1f, Fission.Narrow, _fission.Amount);
        float _time, _timer, _strike, _look, _hunting, _turn, _speed, _curl, _roll, _swallow;
        float _long = 60f, _to = 60f, _bend, _bendTo, _wave, _waveTo = 0.2f;
        bool _swims;
        Organism _aim, _held;
        static readonly Ink _skin = new(0.74f, 0.75f, 0.71f);
    }
}
