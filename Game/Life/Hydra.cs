using System;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A tube with a mouth, a ring of arms, and a foot that holds on to debris. Whatever touches an arm gets stung and stuck to it.
    /// The arm brings it to the mouth, and the whole animal stretches around its meal.
    /// </summary>
    public sealed class Hydra : Organism {
        public Hydra(Vector2 anchor, float z, float heading, bool green) {
            Position = anchor;
            Z = z * 0.5f;
            Heading = heading;
            _green = green;
            _length = Rng.Range(470f, 570f);
            _width = _length * 0.078f;
            _body.Rest = _core.Rest = _length;
            _body.Girth = _core.Girth = _width;
            Radius = 860f;
            _seed = Rng.Next() * 20f;
            _wait = Rng.Range(20f, 60f);
            _body.Flatness = _core.Flatness = 0.62f;
            _arms = new Arm[6 + Rng.Int(2)];
            float turn = Rng.Angle();
            for (int i = 0; i < _arms.Length; i++) {
                _arms[i] = new Arm {
                    Around = turn + (i + Rng.Range(-0.2f, 0.2f)) * MathHelper.TwoPi / _arms.Length,
                    Length = _length * Rng.Range(0.75f, 1.05f),
                    Seed = Rng.Next() * 20f,
                    Reach = 1f,
                };
            }
            _grains = new Vector4[300];
            for (int i = 0; i < _grains.Length; i++) {
                float a = Rng.Angle(), r = Rng.Range(0.74f, 0.98f);
                // The colored cells line the inside of the tube.
                _grains[i] = new Vector4(Rng.Range(0.05f, 0.97f), MathF.Cos(a) * r, MathF.Sin(a) * r, _green ? Rng.Range(1.8f, 3f) : Rng.Range(0.9f, 2.6f));
            }
            Shape();
        }

        public override string Name => _green ? "Hydra viridissima" : "Hydra vulgaris";
        public override float GoodView => 900f;
        public override float Weight => 300f;
        public override void Outline(Contacts c) => c.Add(_body);
        public override void Touched(World w, in Touch t, float dt) {
            if (t.By.Weight >= 4f && t.Depth > 4f && _prey == null && _shut < 0.05f && Rng.Chance(0.12f, dt)) _wait = 0f;
        }
        public override Vector2 Center => World.Home(_body.Spine[_body.N / 4]);
        public override Vector2 Mouth => World.Home(_body.Spine[0]);
        public override Moment Moment(World w) {
            if (_prey != null) return _prey.Caught < Pull + Down ? new Moment(0.95f, _prey.Caught < Pull ? "catching" : "feeding") : new Moment(0.3f, "digesting");
            return _shut > 0.3f && _held ? new Moment(0.4f, null) : base.Moment(w);
        }

        sealed class Arm {
            public float Around, Length, Seed, Reach;
            public readonly Vector2[] Spine = new Vector2[Links];
            public readonly float[] Depth = new float[Links];
        }
        const int Links = 34;
        /// <summary>How long it takes to bring a catch to the mouth, to swallow it, and to digest it.</summary>
        const float Pull = 11f, Down = 10f, Melt = 34f;

        static bool Prey(Organism o) => o is WaterFlea or Nematode or Cyclops;
        public override bool Eats(Organism o) => Prey(o);

        public override void Update(World w, float dt) {
            _time += dt;
            _gut.Update(dt);
            if (_prey != null && (_prey.Gone || _prey.Captor != this)) _prey = null;
            // The green ones also live on the sugar of the algae in their cells.
            Energy = MathF.Max(Energy - dt / (_green ? 900f : 650f), 0.1f);
            _wait -= dt;
            if (_wait < 0f) {
                _held = !_held && _prey == null;
                _wait = _held ? Rng.Range(2f, 5f) : Rng.Range(45f, 110f);
            }
            _shut = _held ? MathF.Min(_shut + dt * 0.9f, 1f) : MathF.Max(_shut - dt * 0.07f, 0f);

            if (_bud > 0f || Energy > 0.95f) _bud += dt / 140f;
            if (_bud >= 1f) {
                if (w.InView(Position, 500f)) _bud = 1f;
                else {
                    _bud = 0f;
                    Energy *= 0.6f;
                    if (w.Count<Hydra>() < 3) Genesis.Root(w, _green);
                }
            }
            if (_prey == null) _full = MathF.Max(_full - dt / 25f, 0f);
            Shape();
            if (_prey == null && _shut < 0.3f && Energy < 0.85f) Fish(w);
        }

        /// <summary>Looks for something that swam into an arm.</summary>
        void Fish(World w) {
            foreach (Organism o in w.Organisms) {
                if (!Prey(o) || o.Gone || o.Captor != null) continue;
                Vector2 d = World.Delta(Position, o.Position);
                if (d.LengthSquared() > Radius * Radius * 1.4f) continue;
                Vector2 at = Position + d;
                float near = o.Girth * 0.8f + 12f;
                for (int k = 0; k < _arms.Length; k++) {
                    for (int i = 9; i < Links; i += 2) {
                        if (MathF.Abs(_arms[k].Depth[i] - o.Z) > 34f || Vector2.DistanceSquared(_arms[k].Spine[i], at) > near * near) continue;
                        o.Captor = this;
                        _prey = o;
                        _arm = k;
                        _grip = _arms[k].Reach;
                        _link = i;
                        _stuck = at - _arms[k].Spine[i];
                        _tilt = MathHelper.WrapAngle(o.Heading);
                        w.Say(Cue.Twitch, o.Position, o.Z, 1.4f);
                        return;
                    }
                }
            }
        }

        internal override bool Take(World w, Organism prey, float dt) {
            if (prey != _prey) return true;
            float before = prey.Caught;
            prey.Caught += dt;
            float t = prey.Caught;
            Vector2 mouth = _body.Spine[0];
            if (t < Pull) {
                // The end of the arm stays stuck to it, up to the mouth.
                float k = Ease((t - Pull * 0.55f) / (Pull * 0.45f));
                Vector2 at = _arms[_arm].Spine[_link] + _stuck * (1f - 0.6f * MathF.Min(t / 3f, 1f));
                Vector2 door = mouth + _body.Forward[0] * (prey.Girth * 0.8f);
                prey.Position = Vector2.Lerp(at, door, k);
                prey.Z = Microscope.Approach(prey.Z, MathHelper.Lerp(_arms[_arm].Depth[_link], Z, k), 1.5f, dt);
                Vector2 f = _body.Forward[0];
                float axis = MathF.Atan2(f.Y, f.X), turn = MathHelper.WrapAngle(axis - _tilt);
                // It goes in with whichever end is closer.
                if (MathF.Abs(turn) > MathHelper.PiOver2) turn -= MathF.Sign(turn) * MathF.PI;
                prey.Heading = _tilt + turn * k;
                _side = MathF.Abs(MathHelper.WrapAngle(prey.Heading - axis)) > MathHelper.PiOver2 ? MathF.PI : 0f;
            } else {
                if (before < Pull) w.Say(Cue.Gulp, Mouth, Z, 1.3f);
                float k = Ease((t - Pull) / Down);
                float s = Bulge * k;
                Vector3 p = _body.Map(s, 0f, 0f);
                Vector2 door = mouth + _body.Forward[0] * (prey.Girth * 0.8f * (1f - Ease(k * 3f)));
                prey.Position = Vector2.Lerp(door, new Vector2(p.X, p.Y), Ease(k * 3f));
                prey.Z = p.Z;
                Vector2 f = _body.ForwardAt(s);
                prey.Heading = MathF.Atan2(f.Y, f.X) + _side;
                _full = k;
                _girth = prey.Girth;
                _long = prey is Cyclops ? 2.4f : 1.75f;
                prey.Melted = Math.Clamp((t - Pull - Down) / Melt, 0f, 1f);
                if (before < Pull + Down && t >= Pull + Down) {
                    _gut.Add(prey.Tint, prey.Bite * 1.8f, 0.3f, 0.1f);
                    _gut.Add(Ink.Brown, prey.Bite * 1.4f, 0.4f, -0.2f);
                    _gut.Add(prey.Tint, prey.Bite * 1.2f, 0.5f, 0.2f);
                }
            }
            prey.Position = World.Home(prey.Position);
            prey.Carried();
            if (t < Pull + Down + Melt) return false;
            _prey = null;
            return true;
        }
        /// <summary>Where the meal ends up along the body.</summary>
        const float Bulge = 0.4f;
        static float Ease(float t) {
            t = Math.Clamp(t, 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        void Shape() {
            float shut = Ease(_shut), calm = 1f - shut;
            float tall = MathHelper.Lerp(1f + 0.06f * MathF.Sin(_time * 0.11f + _seed), 0.3f, shut);
            float sway = 0.75f * MathF.Sin(_time * 0.071f + _seed) + 0.4f * MathF.Sin(_time * 0.16f + _seed * 2f);
            _body.Bend(Position, Heading + sway * 0.4f * calm, _length * tall, sway * 0.95f * calm, 0.1f * calm, 0.7f, _time * 0.13f);
            _body.Anchor(Position);
            float fat = _width / MathF.Sqrt(tall);
            float meal = _prey == null ? _full * 0.55f : MathF.Min(_full * 2.4f, 1f) * (1f - 0.45f * _prey.Melted), gulp = _prey == null ? Bulge : Bulge * _full;
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i];
                float cone = MathF.Min(s / 0.06f, 1f), foot = Math.Clamp((s - 0.94f) / 0.06f, 0f, 1f);
                float wide = 0.8f * MathF.Sqrt(cone * (2f - cone)) + 0.2f * Ease((s - 0.05f) / 0.25f);
                // The stalk is thinner, and ends in a sticky disc.
                wide -= 0.36f * Ease((s - 0.5f) / 0.32f);
                wide += 0.14f * Bump(s, 0.95f, 0.03f);
                wide *= MathF.Sqrt(MathF.Max(1f - foot * foot * 0.94f, 0f));
                float w = fat * wide * (1f + 0.03f * MathF.Sin(s * 21f - _time * 0.6f));
                if (meal > 0f) {
                    float x = (s - gulp) / (_girth * _long / _body.Length);
                    // The lips close around it.
                    float lip = MathF.Min(s * _body.Length / (_girth * 0.8f + 1f), 1f);
                    w = MathF.Max(w, (_girth + 9f) * meal * MathF.Sqrt(MathF.Max(1f - x * x, 0f) * lip * (2f - lip)) + w * 0.25f * lip * Bump(x, 0f, 1.2f));
                }
                _body.Width[i] = MathF.Max(w, 0.1f);
                _body.Depth[i] = Z;
                _core.Spine[i] = _body.Spine[i];
                _core.Forward[i] = _body.Forward[i];
                _core.Side[i] = _body.Side[i];
                _core.Arc[i] = _body.Arc[i];
                _core.Depth[i] = Z;
                _core.Width[i] = MathF.Max(_body.Width[i] - 0.2f * fat, 0.1f) * (s > 0.93f ? MathF.Max(1f - (s - 0.93f) * 11f, 0.2f) : 1f);
            }
            _core.Length = _body.Length;

            for (int k = 0; k < _arms.Length; k++) Shape(k, calm);
        }

        void Shape(int k, float calm) {
            Arm a = _arms[k];
            bool holds = _prey != null && k == _arm;
            float pull = _prey == null ? 0f : Ease(_prey.Caught / (Pull * 0.9f));
            float letGo = _prey == null ? 0f : Ease((_prey.Caught - Pull) / 5f);
            pull *= 1f - letGo;
            float out0 = MathF.Cos(a.Around), up = MathF.Sin(a.Around);
            float breathe = 0.78f + 0.22f * MathF.Sin(_time * 0.09f + a.Seed) + 0.1f * MathF.Sin(_time * 0.21f + a.Seed * 2f);
            float length = a.Length * breathe * MathHelper.Lerp(0.16f, 1f, calm) * (0.62f + 0.38f * MathF.Abs(out0));
            float curl = 1.1f * MathF.Sin(_time * 0.13f + a.Seed) + 0.5f * MathF.Sin(_time * 0.31f + a.Seed * 3f);
            float angle = 1.3f * out0 + 0.25f * MathF.Sin(_time * 0.1f + a.Seed * 5f);
            float inward = angle >= 0f ? -1f : 1f;
            float roll = 0f, hold = 1f;
            if (holds) {
                // It rolls into a loop, which brings the catch back to where the arm starts.
                float q = _link / (Links - 1f);
                roll = inward * 4.7f * pull;
                hold = q;
                curl *= 1f - 0.7f * pull;
                length = a.Length * MathHelper.Lerp(_grip, MathHelper.Lerp(0.8f, length / a.Length, letGo), Ease(_prey.Caught / (Pull * 0.9f)));
            } else {
                // The others come to help.
                curl += inward * 1.9f * pull;
            }
            a.Reach = length / a.Length;

            Vector3 root = _body.Map(0.065f, out0 * 0.82f, up * 0.6f);
            Vector2 f = _body.ForwardAt(0.065f), p = new(root.X, root.Y);
            float face = MathF.Atan2(f.Y, f.X), step = length / (Links - 1f);
            const float wave = 0.45f;
            for (int i = 0; i < Links; i++) {
                float q = i / (Links - 1f);
                // Tighter toward the catch, and loose again after it.
                float x = MathF.Min(q / hold, 1f);
                float dir = face + angle + roll * (0.35f * x + 0.65f * x * x * (3f - 2f * x)) + curl * q + wave * q * MathF.Sin(q * 5.5f - _time * 0.35f + a.Seed);
                a.Spine[i] = p;
                a.Depth[i] = Math.Clamp(root.Z + up * 34f * q * calm, -World.Depth, World.Depth);
                p += new Vector2(MathF.Cos(dir), MathF.Sin(dir)) * step;
            }
        }

        public override void Draw(Canvas c) {
            foreach (Arm a in _arms) if (MathF.Sin(a.Around) < 0f) Draw(c, a);

            float stretched = _full > 0f ? MathF.Max(1f - _full * 0.5f, 0.5f) : 1f;
            _body.Skin(c, Kind.Ciliate, _clear, 0.035f, 0.24f, 9f, _seed);
            _core.Skin(c, Kind.Ciliate, Main, 0.02f, (_green ? 0.62f : 0.5f) * stretched, 12f, _seed + 3f);
            // Seen from the side, the wall of the tube is a lot deeper than its middle.
            Span<Vector3> wall = stackalloc Vector3[30];
            for (int side = -1; side <= 1; side += 2) {
                for (int i = 0; i < wall.Length; i++) wall[i] = _core.On(c, 0.06f + 0.88f * i / (wall.Length - 1f), 0.84f * side, 0f);
                c.Thread(wall, _width * 0.15f, _width * 0.12f, Main, 0.15f, 0.6f, 0.95f, rest: _length * 0.88f);
            }
            for (int i = 0; i < _grains.Length; i++) {
                Vector4 g = _grains[i];
                if (g.W * c.Detail < 0.9f) continue;
                float r = g.W;
                c.Bead(_core.Within(c, g.X, g.Y, g.Z, ref r), r, _green ? i % 5 == 0 ? Ink.Lime : Ink.Chlorophyll : i % 4 == 0 ? Ink.Rust : Ink.Brown, 0.9f, 0.55f);
            }
            // The outer cells bulge out, each one around the capsules of its stings.
            if (c.Detail > 0.7f) {
                for (int side = -1; side <= 1; side += 2) {
                    for (int i = 0; i < 46; i++) {
                        int n = i * 2 + side + 40;
                        float s = 0.07f + 0.0196f * (i + 0.9f * Rng.Hash(n + 300)), r = 3.4f + 6.5f * Rng.Hash(n) * Rng.Hash(n + 150);
                        c.Bead(_body.On(c, s, side * (0.97f - 0.12f * Rng.Hash(n + 90)), 0.5f * Rng.Hash(n + 60) - 0.25f), r, _clear, 1.1f, 0.26f, 0.2f, 0.5f, n & 15);
                    }
                }
            }
            c.Blob(_core.On(c, 0.045f, 0f, 0f), _width * 0.62f, _width * 0.66f, _body.Forward[0], Main, 2f, 0.62f, 0f, 0.7f, 3, 0.4f);
            c.Blob(_core.On(c, 0.95f, 0f, 0f), _width * 0.3f, _width * 0.42f, _body.ForwardAt(0.95f), Main, 1f, 0.6f, 0f, 0.6f, 4, 0.4f);
            _gut.Draw(c, _core, 0.55f);
            if (_bud > 0.02f) Bud(c);

            foreach (Arm a in _arms) if (MathF.Sin(a.Around) >= 0f) Draw(c, a);
        }

        void Draw(Canvas c, Arm a) {
            Span<Vector3> p = stackalloc Vector3[Links];
            p[0] = c.At(World.Home(a.Spine[0]), a.Depth[0]);
            for (int i = 1; i < Links; i++) p[i] = p[i - 1] + new Vector3(a.Spine[i] - a.Spine[i - 1], a.Depth[i] - a.Depth[i - 1]);
            // A short arm is a thick one.
            float thick = Math.Clamp(9.5f / MathF.Sqrt(MathF.Max(a.Reach, 0.1f)), 9f, 19f), thin = thick * 0.62f;
            c.Thread(p, thick, thin, _clear, 0.13f, 0.5f, 0.7f, 1e6f, true, a.Length);
            c.Thread(p, thick * 0.52f, thin * 0.4f, Main, 0.1f, 0.42f, 0.9f, rest: a.Length);

            // The stings sit in rings of bumps.
            float length = a.Length * a.Reach;
            int rings = Math.Clamp((int)(length / 9f), 8, 52);
            for (int i = 0; i < rings; i++) {
                float q = (i + 0.6f) / rings, at = q * (Links - 1);
                int n = Math.Min((int)at, Links - 2);
                Vector3 mid = Vector3.Lerp(p[n], p[n + 1], at - n);
                var along = new Vector2(p[n + 1].X - p[n].X, p[n + 1].Y - p[n].Y);
                if (along.LengthSquared() < 1e-6f) continue;
                along.Normalize();
                var side = new Vector2(-along.Y, along.X);
                float w = MathHelper.Lerp(thick, thin, q), r = w * (0.34f + 0.2f * Rng.Hash(i + (int)(a.Seed * 50f)));
                float roll = i * 0.9f + a.Seed;
                for (int k = 0; k < 3; k++) {
                    float turn = roll + k * MathHelper.TwoPi / 3f;
                    Vector3 b = mid + new Vector3(side * (MathF.Cos(turn) * w * 0.9f), MathF.Sin(turn) * w * 0.7f);
                    c.Bead(b, r, _clear, 1.5f, 0.34f, 0.25f, 0.4f, i & 15);
                    if (r * c.Detail > 4f) c.Bead(b, r * 0.4f, Ink.Cytoplasm, 1.4f, 0.4f);
                }
            }
        }

        void Bud(Canvas c) {
            float k = MathF.Min(_bud, 1f), size = MathF.Sqrt(k);
            Vector2 f = _body.ForwardAt(0.6f), side = new(-f.Y, f.X);
            float hand = _seed > 10f ? 1f : -1f;
            float lean = 0.5f + 0.2f * MathF.Sin(_time * 0.2f);
            Vector2 d = Vector2.Normalize(side * hand + f * lean);
            Vector3 root = _body.On(c, 0.6f, 0.6f * hand, 0f);
            Span<Vector3> tube = stackalloc Vector3[6], arm = stackalloc Vector3[6];
            for (int i = 0; i < tube.Length; i++) tube[i] = root + new Vector3((d + f * (0.05f * i)) * (i * 27f * k), 0f);
            c.Thread(tube, 25f * size, 21f * size, _clear, 0.05f, 0.35f, 0.5f, 1e6f, true);
            c.Thread(tube, 18f * size, 15f * size, Main, 0.04f, 0.62f, 0.8f, 1e6f, true);
            if (k < 0.35f) return;
            float grown = (k - 0.35f) / 0.65f;
            for (int j = 0; j < 5; j++) {
                float a = (j - 2) * 0.55f + 0.12f * MathF.Sin(_time * 0.5f + j);
                Vector2 across = new(-d.Y, d.X), to = d * MathF.Cos(a) + across * MathF.Sin(a);
                for (int i = 0; i < arm.Length; i++) arm[i] = tube[^1] + new Vector3(across * ((j - 2) * 6f * size) + (to + across * (0.05f * i * (j - 2))) * (i * 19f * grown), (j % 2 * 2 - 1) * i * 2f);
                c.Thread(arm, 6.5f * size, 4.5f * size, _clear, 0.2f, 0.55f, 0.7f, 1e6f, true);
            }
        }

        Ink Main => _green ? Ink.Chlorophyll : _brown;

        readonly Body _body = new(60), _core = new(60);
        readonly Arm[] _arms;
        readonly Vector4[] _grains;
        readonly Gut _gut = new();
        readonly float _length, _width, _seed;
        readonly bool _green;
        Organism _prey;
        Vector2 _stuck;
        int _arm = -1, _link;
        float _time, _wait, _shut, _full, _girth, _long = 1.75f, _bud, _tilt, _side, _grip = 1f;
        bool _held;
        static readonly Ink _clear = new(0.76f, 0.74f, 0.7f), _brown = new(0.66f, 0.44f, 0.16f);
    }
}
