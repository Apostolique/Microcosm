using System;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A flat, stiff ciliate that runs around on legs made of hairs that stick together. It scuttles over the glass and along the
    /// edge of the debris, and a collar of beating hair sweeps bacteria into its mouth.
    /// </summary>
    public sealed class Euplotes : Organism {
        /// <param name="round">`Aspidisca`, which is smaller and nearly round.</param>
        public Euplotes(Vector2 position, float z, bool round = false) {
            Position = position;
            Z = z;
            Round = round;
            Heading = Rng.Angle();
            _size = round ? Rng.Range(34f, 42f) : Rng.Range(70f, 94f);
            _oval = Oval;
            _seed = Rng.Next() * 20f;
            _flip = Rng.Next() < 0.5f;
            _roll = _flip ? MathF.PI : 0f;
            _stay = Rng.Range(4f, 20f);
            for (int i = 0; i < _grains.Length; i++) {
                Vector2 d = Rng.Disc();
                _grains[i] = new Vector4(0.52f + d.X * 0.42f, d.Y * 0.86f, Rng.Range(-0.6f, 0.6f), (0.55f + 1.5f * MathF.Pow(Rng.Next(), 3f)) * (round ? 0.7f : 1f));
            }
            Shape();
        }

        public readonly bool Round;
        public override string Name => Round ? "Aspidisca" : "Euplotes";
        public override float GoodView => _length * 2.3f;
        public override float Homing => 0.6f;
        public override float Weight => 1.2f;
        public override float Girth => _wide;
        public override float HalfLength => _length * 0.5f;
        public override void Outline(Contacts c) => c.Add(_body);
        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            if (t.Ahead < 0.3f || t.Depth < 2f || _go <= 0f) return;
            _go = -Rng.Range(90f, 190f);
            _timer = Rng.Range(0.1f, 0.25f);
            _pivot = Away(t) * Rng.Range(1f, 4f);
        }
        public override Moment Moment(World w) => base.Moment(w) is { Interest: > 0f } m ? m : _fission.Going ? _fission.Moment : _rim != null && _near > 0.7f ? new Moment(0.45f, "walking on debris") : default;
        protected override void Die(World w) => w.Add(new Remains(this, $"{Name}, dying", _body, _skin, 0.16f, 0.5f, 0.6f, Ink.Cytoplasm, _crystal, Round ? 60 : 150));
        public override void Carried() => Shape();

        /// <summary>A leg. It's made of hairs that beat as one.</summary>
        /// <param name="S">Where it's attached: along the body, and across the belly.</param>
        /// <param name="Back">How far behind that it touches the ground, compared to the length of the body.</param>
        readonly record struct Leg(float S, float T, float Back, float Width, float Phase);
        static readonly Leg[] _legs = [
            new(0.1f, -0.1f, 0.02f, 0.8f, 0f), new(0.12f, -0.5f, 0.02f, 0.8f, 0.55f), new(0.17f, -0.82f, 0.03f, 0.8f, 0.2f),
            new(0.23f, -0.2f, 0.04f, 0.8f, 0.75f), new(0.26f, -0.58f, 0.04f, 0.8f, 0.4f), new(0.33f, -0.86f, 0.05f, 0.8f, 0.9f),
            new(0.38f, -0.34f, 0.06f, 0.8f, 0.12f), new(0.43f, -0.72f, 0.07f, 0.8f, 0.62f),
            // These reach past the back.
            new(0.66f, -0.62f, 0.4f, 1.1f, 0.3f), new(0.69f, -0.38f, 0.44f, 1.15f, 0.8f), new(0.71f, -0.14f, 0.45f, 1.15f, 0.05f),
            new(0.7f, 0.1f, 0.43f, 1.15f, 0.5f), new(0.67f, 0.34f, 0.4f, 1.1f, 0.95f),
        ];
        const float Stance = 0.62f;
        float Reach => _high + _length * 0.085f;

        public override void Update(World w, float dt) {
            _time += dt;
            Live(w, dt, 330f);
            _look -= dt;
            if (_look < 0f) {
                _look = 0.3f;
                Energy = MathF.Min(Energy + 0.03f * w.Plankton.Eat(World.Home(Position), Z, _length * 0.42f), 1.3f);
                if (Energy > 1f && _fission.Ready && Rng.Next() < 0.02f && Rng.Next() > w.Count<Euplotes>(e => e.Round == Round) / (Round ? 7f : 14f)) _fission.Start();
            }
            if (_fission.Update(dt)) {
                Energy *= 0.5f;
                w.Say(Cue.Divide, Position, Z, 0.8f);
                w.Add(new Euplotes(World.Home(Position - Direction * _length * 0.5f), Z, Round) { Heading = Heading, Energy = Energy, _fission = new(Fission.Born), _size = _size, _seed = _seed, _grains = _grains, _time = _time, _roll = _roll, _flip = _flip });
                Position += Direction * _length * 0.5f;
            }
            _stay -= dt;
            if (_stay < 0f) Leave(w);
            Rhythm(dt);
            _speed = Microscope.Approach(_speed, _go * _fission.Pace * _fission.Pace, 20f, dt);

            float spin = _turn * MathF.Min(MathF.Abs(_speed) / 120f, 1f), roll = _flip ? MathF.PI : 0f;
            _near = Microscope.Approach(_near, 0f, _rim == null ? 5f : 0f, dt);
            if (_swims) {
                spin = _turn * 0.5f + 0.9f * MathF.Cos(_roll);
                if (_rim != null) {
                    Vector2 d = World.Delta(Position, _rim.Position);
                    spin += Math.Clamp(Toward(d) * 2f, -2.5f, 2.5f);
                    if (d.Length() < Edge + 30f) Land();
                }
            } else if (_rim != null) {
                // It keeps the same distance from the middle of the debris, so it walks around it.
                Vector2 d = World.Delta(_rim.Position, Position), up = d.LengthSquared() > 1f ? Vector2.Normalize(d) : Direction;
                float off = d.Length() - Edge;
                Vector2 along = new Vector2(-up.Y, up.X) * _way;
                Vector2 to = along - up * Math.Clamp(off / 26f, -1.4f, 1.4f);
                _near = Microscope.Approach(_near, MathF.Abs(off) < 22f ? 1f : 0f, 7f, dt);
                spin = Math.Clamp(Toward(to) * 7f, -7f, 7f) * MathF.Min(MathF.Abs(_speed) / 60f + 0.1f, 1f);
                if (_speed < 0f) spin = 0f;
                _pivot = 0f;
                // The back faces away from the debris.
                if (_near > 0.05f) roll = _way < 0f ? MathHelper.PiOver2 : -MathHelper.PiOver2;
                if (_near > 0.5f) Position -= up * (off * (1f - MathF.Exp(-3f * dt)));
            }
            float pivot = _pivot * (1f - MathF.Exp(-9f * dt));
            _pivot -= pivot;
            Heading += pivot + spin * dt;
            if (_swims) _roll += dt * 5.5f;
            else _roll += MathHelper.WrapAngle(roll - _roll) * (1f - MathF.Exp(-6f * dt));
            _afloat = Microscope.Approach(_afloat, _swims ? 1f : 0f, 5f, dt);

            Vector2 v = Direction * _speed;
            Position += (v + w.Flow(Position, Z) * (_swims ? 0.4f : 0.04f)) * dt;
            float deep = _rim?.Z ?? MathF.Sin(_time * 0.05f + _seed) * 14f;
            Z = Microscope.Approach(Z, deep, _rim != null ? 1.2f : 0.25f, dt);
            // A foot that stands stays in one place while the body moves on.
            _stride = Microscope.Approach(_stride, _length * (0.13f + 0.0006f * MathF.Abs(_speed)), 8f, dt);
            _step += _speed * dt * Stance / _stride;
            w.Stir(Position, Z, _swims ? v * 0.4f : -Direction * 9f, 14f);
            Shape();
        }

        /// <summary>How far from the middle of the debris it walks.</summary>
        float Edge => _rim.Radius * (0.65f + 0.025f * MathF.Sin(MathF.Atan2(Position.Y - _rim.Position.Y, Position.X - _rim.Position.X) * 5f)) + Reach * 0.8f;
        /// <summary>It's off to somewhere else, on foot or through the water.</summary>
        void Leave(World w) {
            _stay = Rng.Range(9f, 28f);
            if (_rim != null) {
                Vector2 d = World.Delta(_rim.Position, Position);
                _pivot = Toward(d) * 0.8f;
                _rim = null;
                _swims = Rng.Next() < 0.4f;
                _flip = Rng.Next() < 0.5f;
                if (_swims) _stay = Rng.Range(2f, 5f);
                return;
            }
            if (_swims) {
                Land();
                return;
            }
            float least = 420f;
            foreach (Organism o in w.Organisms) {
                if (o is not Clump { Radius: > 42f } c || MathF.Abs(c.Z) > 20f) continue;
                float l = World.Delta(Position, c.Position).Length() - c.Radius * 0.6f;
                if (l >= least) continue;
                least = l;
                _rim = c;
            }
            _way = Rng.Next() < 0.5f ? 1f : -1f;
            _swims = _rim != null && least > 130f;
            if (_rim != null) _stay = Rng.Range(18f, 50f);
        }
        void Land() {
            _swims = false;
            _timer = 0f;
        }
        /// <summary>Short runs with even shorter stops, a step back every now and then, and sometimes a longer rest.</summary>
        void Rhythm(float dt) {
            _timer -= dt;
            if (_swims) {
                _go = 190f;
                if (_timer < 0f) (_timer, _turn) = (Rng.Range(0.6f, 1.6f), Rng.Bell() * 1.4f);
                return;
            }
            if (_timer > 0f) return;
            if (_go != 0f) {
                bool back = _go < 0f;
                _go = 0f;
                _timer = !back && Rng.Next() < 0.13f ? Rng.Range(1.2f, 4.5f) : Rng.Range(0.08f, 0.45f);
                return;
            }
            if (Rng.Next() < 0.16f) {
                _go = -Rng.Range(80f, 170f);
                _timer = Rng.Range(0.08f, 0.2f);
                _pivot = Rng.Bell() * 1.6f;
                return;
            }
            _go = Rng.Range(110f, 290f) * (Round ? 0.75f : 1f);
            _timer = Rng.Range(0.12f, 0.75f);
            _turn = Rng.Bell() * (Round ? 5f : 2.2f);
            if (Rng.Next() < 0.3f) _pivot = Rng.Bell() * 1.1f;
        }

        float Oval(float s) => Round ? MathF.Pow(MathF.Max(MathF.Sin(MathF.PI * MathF.Pow(s, 0.92f)), 0f), 0.52f)
            : MathF.Pow(MathF.Max(MathF.Sin(MathF.PI * MathF.Pow(s, 0.9f)), 0f), 0.5f) * (0.9f + 0.1f * MathF.Sin(MathF.PI * s));
        void Shape() {
            Radius = _size * _fission.Long * 1.1f;
            (float sin, float cos) = MathF.SinCos(_roll);
            // The back is round and the belly is flat, which shows from the side.
            _body.Bend(Position, Heading, _length, sin * 0.75f);
            _body.Girth = _wide;
            _body.Flatness = MathF.Sqrt(_high * _high * cos * cos + _wide * _wide * sin * sin) / _wide;
            float across = MathF.Sqrt(_wide * _wide * cos * cos + _high * _high * sin * sin);
            _across = across;
            for (int i = 0; i < _body.N; i++) {
                _body.Width[i] = MathF.Max(across * _fission.Waist(_body.At[i], _oval), 0.05f);
                _body.Depth[i] = Z;
            }
        }

        /// <summary>Goes from along, across, and up on the body to the view. The depth is flattened, since the light can't show much of it.</summary>
        Vector3 Turn(float s, float along, float across, float up) => new(_body.ForwardAt(s) * along + _body.SideAt(s) * (across * _cos + up * _sin), (up * _cos - across * _sin) * 0.45f);
        /// <summary>A point on the body: `t` and `up` go from -1 to 1.</summary>
        Vector3 Spot(Canvas c, float s, float t, float up) {
            float oval = _fission.Going ? _body.WidthAt(s) / _across : Oval(s);
            return _body.On(c, s, 0f, 0f) + Turn(s, 0f, t * _wide * oval, up * _high * oval);
        }

        /// <summary>Where the collar runs: around the front, down one side, and into the mouth.</summary>
        static Vector2 Collar(float q) {
            if (q < 0.24f) {
                float k = q / 0.24f;
                return new Vector2(0.035f + 0.045f * k * k, MathHelper.Lerp(-0.6f, 0.93f, k));
            }
            float d = (q - 0.24f) / 0.76f, into = Math.Clamp((d - 0.5f) / 0.5f, 0f, 1f);
            return new Vector2(0.08f + 0.6f * d, 0.93f - 0.72f * into * into);
        }

        public override void Draw(Canvas c) {
            (_sin, _cos) = MathF.SinCos(_roll);
            _body.Skin(c, Kind.Ciliate, _skin, 0.2f, 0.42f, 9f, _roll + _seed, 0.12f);
            float hair = 1f - Limp;
            for (int half = 0; half < _fission.Halves; half++) {
                float fade = _fission.Enter(c, _body, half);
                if (hair > 0.02f) {
                    Sweep(c, hair);
                    Legs(c, hair);
                }
                Ribs(c);
                Inside(c);
                Fission.Leave(c, _body, fade);
            }
        }

        void Sweep(Canvas c, float hair) {
            int hairs = Round ? 20 : 46;
            Span<Vector3> p = stackalloc Vector3[4], bar = stackalloc Vector3[2];
            for (int i = 0; i < hairs; i++) {
                float q = (i + 0.5f) / hairs, into = Math.Clamp((q - 0.66f) / 0.34f, 0f, 1f);
                Vector2 at = Collar(q);
                float beat = MathF.Sin(_time * 34f - i * 0.62f);
                float a = MathHelper.Lerp(-0.35f, 1.3f, MathF.Min(q / 0.32f, 1f)) + 0.13f * beat, l = _length * (Round ? 0.1f : 0.17f) * (1f - 0.7f * into);
                Vector3 root = Spot(c, at.X, at.Y, -0.55f);
                for (int k = 0; k < p.Length; k++) {
                    float t = k / 3f, b = a + 0.95f * t;
                    p[k] = root + Turn(at.X, MathF.Cos(b) * l * t, MathF.Sin(b) * l * t, -0.35f * l * t);
                }
                c.Thread(p, _length * 0.0095f, _length * 0.003f, Ink.Cytoplasm, 1.7f, 1.15f * hair);
                // The hairs of the collar stand in rows, which look like the rungs of a ladder.
                bar[0] = root;
                bar[1] = Spot(c, at.X + 0.035f * (1f - into), at.Y - 0.3f * MathF.Min(q * 4f, 1f) * (1f - 0.5f * into), -0.75f);
                c.Thread(bar, 0.5f, 0.35f, Ink.Cytoplasm, 1f, 0.75f);
            }
            // The mouth is a deep fold along the inside of it.
            for (int i = 0; i < 6; i++) {
                float k = i / 5f, s = 0.22f + 0.46f * k;
                c.Blob(Spot(c, s, 0.52f - 0.34f * k * k, -0.6f), _length * 0.07f, _wide * 0.15f * (0.6f + 0.6f * MathF.Sin(MathF.PI * k)), _body.ForwardAt(s), Ink.Water, -1f, 0f, 0f, 0f, 0, 0.2f);
            }
        }

        void Legs(Canvas c, float hair) {
            Span<Vector3> p = stackalloc Vector3[6];
            for (int i = 0; i < _legs.Length; i++) {
                Leg leg = _legs[i];
                bool rear = leg.Back > 0.2f;
                float phase = _step + leg.Phase;
                phase -= MathF.Floor(phase);
                float swing = Math.Clamp((phase - Stance) / (1f - Stance), 0f, 1f), ease = swing * swing * (3f - 2f * swing);
                float along = _stride * (phase < Stance ? 0.5f - phase / Stance : ease - 0.5f), lift = MathF.Sin(MathF.PI * swing) * _length * 0.05f;
                // Even while it stands still, some of them keep feeling around.
                float feel = MathF.Max(MathF.Sin(_time * (1.1f + 0.3f * leg.Phase) + i * 2.3f + _seed) - 0.8f, 0f) * 5f;
                lift += feel * _length * 0.02f;
                along += feel * MathF.Sin(_time * 13f + i) * _length * 0.025f;

                Vector3 root = Spot(c, leg.S, leg.T, -0.85f);
                float down = Reach - _high * 0.85f * Oval(leg.S);
                var stand = new Vector3(along - leg.Back * _length * (Round ? 1.3f : 1f), leg.T * _length * (rear ? 0.05f : Round ? 0.2f : 0.13f), lift - down);
                // In open water they trail behind.
                float wave = MathF.Sin(_time * 9f - i * 0.8f);
                var trail = new Vector3(-_length * (rear ? 0.42f : 0.14f), (leg.T + 0.2f * wave) * _length * 0.1f, -_length * (0.05f + 0.03f * wave));
                Vector3 foot = Vector3.Lerp(stand, trail, _afloat);
                Vector3 knee = foot * 0.45f + new Vector3(rear ? 0f : 0.03f * _length, 0f, -down * 0.35f);
                for (int k = 0; k < p.Length; k++) {
                    float t = k / (p.Length - 1f), u = 1f - t;
                    Vector3 o = knee * (2f * t * u) + foot * (t * t);
                    p[k] = root + Turn(leg.S, o.X, o.Y, o.Z);
                }
                float wide = leg.Width * _length * (Round ? 0.016f : 0.0125f);
                c.Thread(p, wide, wide * 0.22f, Ink.Cytoplasm, 1.9f, 1.1f * hair, 0f, 1e6f, true);
            }
            // Four thin ones at the very back, which only steer.
            for (int i = 0; i < 4 && !Round; i++) {
                float t = (i - 1.5f) * 0.5f, s = 0.95f - 0.03f * MathF.Abs(t), l = _length * 0.24f, sway = 0.14f * MathF.Sin(_time * 1.7f + i * 1.9f + _seed);
                Vector3 root = Spot(c, s, t, 0f);
                for (int k = 0; k < p.Length; k++) {
                    float u = k / (p.Length - 1f), a = t * 1.1f + (sway + t * 0.35f) * u;
                    p[k] = root + Turn(s, -MathF.Cos(a) * l * u, MathF.Sin(a) * l * u, 0.1f * l * u * u);
                }
                c.Thread(p, _length * 0.008f, _length * 0.0025f, Ink.Cytoplasm, 1.5f, 0.9f * hair);
            }
        }

        /// <summary>The grooves along its back.</summary>
        void Ribs(Canvas c) {
            Span<Vector3> p = stackalloc Vector3[9];
            for (int i = 0; i < 6; i++) {
                float t = (i - 2.5f) * 0.31f, up = 0.92f * MathF.Sqrt(1f - t * t);
                for (int k = 0; k < p.Length; k++) p[k] = Spot(c, 0.08f + 0.105f * k, t, up);
                c.Thread(p, _length * 0.008f, _length * 0.008f, Ink.Cytoplasm, Round ? 1f : 0.7f, 0.35f);
            }
        }

        void Inside(Canvas c) {
            // The nucleus is bent like a C.
            Span<Vector3> n = stackalloc Vector3[12];
            for (int i = 0; i < n.Length; i++) {
                float a = (i / 11f - 0.5f) * 3.9f;
                n[i] = Spot(c, 0.53f - 0.25f * MathF.Sin(a), -0.02f - 0.5f * MathF.Cos(a), 0.15f);
            }
            c.Thread(n, _length * 0.032f, _length * 0.032f, _nucleus, 0.9f, 0.42f, 0.75f, 1e6f, true);

            float beat = (_time * 0.07f + _seed) % 1f, pump = _length * 0.055f * (beat < 0.95f ? MathF.Sqrt(beat / 0.95f) : (1f - beat) / 0.05f);
            if (pump > 0.5f) {
                Vector3 p = Spot(c, 0.79f, -0.5f, 0.1f);
                c.Bead(p, pump, Ink.Water, -1.5f, 0f);
                c.Bead(p, pump, Ink.Cytoplasm, 0.4f, 0.3f, 1f);
            }
            for (int i = 0; i < 9; i++) {
                float h = Rng.Hash(i * 11 + (int)(_seed * 20f)), s = 0.2f + 0.075f * i;
                c.Blob(Spot(c, s, 0.7f * (h - 0.65f), 0f), _length * 0.13f, _wide * (0.4f + 0.2f * h), _body.ForwardAt(s), i % 3 == 0 ? Ink.Golden : _skin, 0.8f, 0.24f, 0f, 0.9f, i * 3 + 1, 0.35f);
            }
            for (int i = 0; i < (Round ? 3 : 6); i++) {
                float h = Rng.Hash(i * 17 + (int)(_seed * 30f)), g = Rng.Hash(i * 31 + 5);
                c.Bead(Spot(c, 0.34f + 0.46f * h, (g - 0.62f) * 1.1f, 0f), _length * (0.026f + 0.024f * g), i % 3 == 0 ? Ink.Olive : Ink.Golden, 1.2f, 0.42f, 0.1f, 0.7f, i * 5 + 1);
            }
            for (int i = 0; i < _grains.Length; i++) {
                Vector4 g = _grains[i];
                if (g.W * c.Detail < 0.9f) continue;
                Vector3 p = Spot(c, g.X, g.Y, g.Z);
                bool crystal = i % 11 == 0;
                if (!crystal) {
                    c.Bead(p, g.W, Ink.Cytoplasm, 1.3f, 0.45f, i % 3 == 0 ? 0.4f : 0f);
                    continue;
                }
                // Little slabs that catch the light.
                float a = i * 2.4f + Heading, r = _length * (0.011f + 0.012f * Rng.Hash(i));
                c.Blob(p, r * 1.35f, r * 0.85f, new Vector2(MathF.Cos(a), MathF.Sin(a)), _crystal, 3f, 1.25f, 0f, 0f, i & 31);
            }
        }

        readonly Body _body = new(45);
        readonly Func<float, float> _oval;
        Vector4[] _grains = new Vector4[230];
        Fission _fission = new();
        /// <summary>How long it is once it's grown.</summary>
        float _size, _seed, _across;
        float _length => _size * _fission.Long * _body.Span;
        float _wide => _size * _fission.Wide * (Round ? 0.4f : 0.29f);
        float _high => _wide * 0.5f;
        float _time, _look, _timer, _go, _speed, _turn, _pivot, _stay, _roll, _sin, _cos = 1f;
        float _step, _stride = 12f, _afloat;
        /// <summary>The debris it walks around, which way, and whether it got there yet.</summary>
        Clump _rim;
        float _way = 1f, _near;
        /// <summary>Whether its belly faces the viewer when it walks on the glass.</summary>
        bool _flip, _swims;
        static readonly Ink _skin = new(0.76f, 0.75f, 0.66f), _nucleus = new(0.66f, 0.65f, 0.58f), _crystal = new(0.9f, 0.56f, 0.16f);
    }
}
