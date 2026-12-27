using System;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A barrel with a snout that lives on `Paramecium`. It harpoons one that's bigger than itself, folds it in half, and swallows it whole.
    /// </summary>
    public sealed class Didinium : Organism {
        public Didinium(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _size = Rng.Range(108f, 132f);
            _shape = Outline;
            _seed = Rng.Next() * 20f;
            _roll = Rng.Angle();
            _timer = Rng.Range(1f, 4f);
            for (int i = 0; i < _grains.Length; i++) {
                Vector2 d = Rng.Disc();
                _grains[i] = new Vector4(Rng.Range(0.24f, 0.95f), d.X * 0.94f, d.Y * 0.94f, 1f + 1.6f * MathF.Pow(Rng.Next(), 2f));
            }
            Shape();
        }

        public override string Name => "Didinium nasutum";
        public override float GoodView => _held != null ? 330f : 210f;
        public override float Homing => 0.5f;
        public override float Weight => 4f;
        public override float Girth => _size * _fission.Wide * 0.27f;
        public override float HalfLength => _length * 0.5f;
        public override float Grip => 9f;
        public override Vector2 Mouth => World.Home(_body.Spine[0]);
        public override void Outline(Contacts c) => c.Add(_body);
        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            if (t.Ahead < 0.3f || t.Depth < 2.5f || _held != null || _back > 0f) return;
            // It bounces off whatever it can't eat.
            _back = Rng.Range(0.25f, 0.6f);
            _turn = Rng.Range(1.5f, 3.2f) * Away(t);
        }

        static bool Prey(Organism o) => o is Paramecium { Dividing: false };
        public override bool Eats(Organism o) => Prey(o);
        public override Moment Moment(World w) => _held != null ? new Moment(0.95f, _held.Caught < Wrestle ? "catching" : "swallowing") : _fission.Going ? _fission.Moment : _hunting > 0f ? new Moment(0.6f, "hunting") : _full > 0.5f ? new Moment(0.4f, "digesting") : base.Moment(w);

        const float Wrestle = 8f, Gulp = 20f;

        internal override bool Take(World w, Organism prey, float dt) {
            if (_held == null) {
                _held = prey;
                _spin = Rng.Next() < 0.5f ? -1f : 1f;
                w.Say(Cue.Jump, Mouth, Z);
                w.Add(new Needles(Mouth, Z, Direction));
            }
            prey.Caught += dt;
            float k = 1f - MathF.Exp(-dt * 7f);
            Vector2 apex = Apex;
            // It gets pulled to the snout by its side.
            prey.Position = World.Home(prey.Position + World.Delta(prey.Position, apex) * (prey.Caught < 0.8f ? k : 1f));
            prey.Z = MathHelper.Lerp(prey.Z, Z, k);
            Squeeze(prey);
            if (prey.Caught < Wrestle + Gulp) return false;
            w.Say(Cue.Gulp, Mouth, Z, 1.4f);
            _meal = (Paramecium)prey;
            _melt = 0f;
            _held = null;
            return true;
        }
        /// <summary>How far down it swallowed what it holds, from 0 to 1.</summary>
        float Down => _held == null ? 0f : Ease((_held.Caught - Wrestle) / Gulp);
        /// <summary>How deep the fold of the prey is inside of it.</summary>
        float Depth => (_meal != null ? 1f : Down) * _body.Length * 0.84f;
        Vector2 Apex => World.Home(_body.Spine[0] - _body.Forward[0] * Depth);
        static float Ease(float x) {
            x = Math.Clamp(x, 0f, 1f);
            return x * x * (3f - 2f * x);
        }
        void Squeeze(Organism prey) {
            float down = _meal != null ? 1f : Down, struggle = 1f - Ease((prey.Caught - Wrestle * 0.4f) / Wrestle);
            if (_meal != null) prey.Position = Apex;
            ((Paramecium)prey).Fold(new Paramecium.Hold {
                // The seam of the world can be between the two.
                Mouth = prey.Position + World.Delta(prey.Position, _body.Spine[0]), Out = _body.Forward[0], Depth = Depth,
                // It fights back at first, then it gives way in the middle.
                Bend = 0.16f + 0.1f * struggle * MathF.Sin(prey.Caught * 5f) + 0.8f * Ease((prey.Caught - Wrestle * 0.55f) / (Wrestle * 0.45f + Gulp * 0.45f)),
                Room = _body.Girth * (1f + 0.5f * down) * 0.95f,
                Shrink = 1f - 0.17f * down,
            });
        }

        public override void Update(World w, float dt) {
            _time += dt;
            if (_held != null && (_held.Gone || _held.Captor != this)) _held = null;
            if (_held == null) Live(w, dt, 330f);
            _look -= dt;
            _hunting -= dt;
            if (_look < 0f) {
                _look = 0.2f;
                bool hungry = _held == null && !_fission.Going && _full < 0.3f && Energy < 1.15f;
                _quarry = hungry ? w.Nearest(Mouth, Z, 230f, 40f, Prey) : null;
                if (_quarry != null) {
                    float d = World.Delta(Mouth, _quarry.Position).Length();
                    if (d < 120f) _hunting = 1.5f;
                    if (d < 40f) {
                        _quarry.Captor = this;
                        _quarry = null;
                    }
                }
                if (Energy > 0.75f && _full is > 0f and < 0.2f && _held == null && _fission.Ready && Rng.Next() < 0.03f && w.Room<Didinium>(6)) _fission.Start();
            }
            if (_fission.Update(dt)) {
                Energy *= 0.5f;
                w.Say(Cue.Divide, Position, Z);
                w.Add(new Didinium(World.Home(Position - Direction * _length * 0.5f), Z) { Heading = Heading, Energy = Energy, _fission = new(Fission.Born), _size = _size, _seed = _seed, _grains = _grains, _time = _time, _roll = _roll, _full = _full });
                Position += Direction * _length * 0.5f;
            }
            _timer -= dt;
            _back -= dt;
            if (_timer < 0f) {
                _timer = Rng.Range(0.8f, 4f);
                _turn = Rng.Bell() * 0.9f;
                _pace = Rng.Range(80f, 170f);
                if (_held != null) _spin = Rng.Next() < 0.3f ? -_spin : _spin;
            }
            float go = _pace * (1f - 0.55f * _full) * _fission.Pace;
            if (_held != null) {
                // They whirl around each other until the prey gives up.
                float fight = 1f - 0.75f * Down;
                Heading += _spin * 0.75f * fight * dt;
                go = -16f * fight;
            } else if (_quarry is { Gone: false }) {
                Heading += Math.Clamp(Toward(World.Delta(Position, _quarry.Position)) * 5f, -3.6f, 3.6f) * dt;
                go = 175f;
            } else {
                Vector2 away = w.Avoid(Position, Z, 30f);
                Heading += (away != Vector2.Zero ? Math.Clamp(Toward(away), -1f, 1f) * 2.2f : _turn) * dt;
            }
            if (_back > 0f && _held == null) go = -90f;
            _go = Microscope.Approach(_go, go, 5f, dt);
            _roll += (0.4f + MathF.Abs(_go) * 0.035f) * dt;
            // It swims along a corkscrew.
            float wobble = 0.22f * MathF.Sin(_roll) * MathF.Min(MathF.Abs(_go) / 90f, 1f);
            Vector2 v = new Vector2(MathF.Cos(Heading + wobble), MathF.Sin(Heading + wobble)) * _go;
            Position += (v + w.Flow(Position, Z) * 0.3f) * dt;
            _deep += dt * 0.14f;
            Z = Microscope.Approach(Z, _quarry?.Z ?? MathF.Sin(_deep + _seed) * 22f, _quarry != null ? 2f : 0.3f, dt);
            w.Stir(Position, Z, v * 0.7f, 24f);

            _gape = Microscope.Approach(_gape, _held is { } h && h.Caught > Wrestle * 0.8f && Depth < h.HalfLength * 0.9f ? 1f : 0f, _held != null ? 0.5f : 1.2f, dt);
            if (_held != null) _full = MathF.Max(_full, Down);
            else _full = MathF.Max(_full - dt / 150f, 0f);
            if (_meal != null) {
                _melt += dt / 45f;
                if (_melt >= 1f) _meal = null;
            }
            Shape();
        }
        public override void Carried() => Shape();
        public override void Digest(Organism prey) => Energy = MathF.Min(Energy + prey.Meat, 1.4f);
        protected override void Die(World w) => w.Add(new Remains(this, Name + ", dying", _body, _skin, 0.16f, 0.5f, 0.12f, Ink.Golden, Ink.Olive, 340));

        void Shape() {
            float swell = Ease(_full), length = _length * (1f + 0.1f * swell);
            Radius = length * 0.6f + 20f;
            _body.Girth = Girth;
            float wide = _body.Girth * (1f + 0.5f * swell);
            _body.Bend(Position, Heading, length, 0.12f * MathF.Sin(_time * 0.9f + _seed));
            for (int i = 0; i < _body.N; i++) {
                _body.Width[i] = MathF.Max(wide * _fission.Waist(_body.At[i], _shape), 0.05f);
                _body.Depth[i] = Z;
            }
        }
        /// <summary>How wide it is along its body, next to its widest point.</summary>
        float Outline(float s) {
            float swell = Ease(_full), open = Ease(_gape);
            float snout = 0.05f + 0.19f * MathF.Pow(MathF.Min(s / 0.17f, 1f), 1.25f);
            float shoulder = Math.Clamp((s - 0.15f) / 0.13f, 0f, 1f);
            shoulder = MathF.Sqrt(shoulder * (2f - shoulder));
            float shut = MathHelper.Lerp(snout, 0.94f, shoulder), lips = 0.66f + 0.28f * MathF.Sqrt(MathF.Min(s / 0.22f, 1f));
            float barrel = 1f - (0.14f - 0.2f * swell) * MathF.Pow((s - 0.6f) / 0.4f, 2f), end = Math.Clamp((s - 0.76f) / 0.24f, 0f, 1f);
            shut *= barrel * MathF.Sqrt(1f - end * end);
            lips *= barrel * MathF.Sqrt(1f - end * end);
            // A full one is round.
            float u = 2f * Math.Clamp((s - 0.09f) / 0.91f, 0f, 1f) - 1f;
            shut = MathHelper.Lerp(shut, MathF.Max(MathF.Sqrt(1f - u * u), snout * (1f - s)), 0.85f * swell);
            return MathHelper.Lerp(shut, lips, open);
        }

        public override void Draw(Canvas c) {
            float shift = MathF.Cos(_roll), lift = MathF.Sin(_roll), open = Ease(_gape), hair = 1f - Limp;
            if (_meal != null) {
                Squeeze(_meal);
                float fade = c.Fade;
                c.Fade = fade * (1f - _melt * _melt);
                _meal.Draw(c);
                c.Fade = fade;
            }
            _body.Skin(c, Kind.Ciliate, _skin, 0.2f, 0.85f, 16f, _roll + _seed, 0.12f);
            for (int half = 0; half < _fission.Halves; half++) {
                float fade = _fission.Enter(c, _body, half);
                Inside(c, shift, lift, open, hair);
                Fission.Leave(c, _body, fade);
            }
        }
        void Inside(Canvas c, float shift, float lift, float open, float hair) {
            for (int i = 0; i < 4; i++) {
                float s = 0.36f + 0.145f * i, r = _body.WidthAt(s) * 0.86f;
                c.Blob(_body.On(c, s, 0f, 0f), _body.Length * _body.Span * 0.15f, r, _body.ForwardAt(s), i == 1 || i == 2 ? Ink.Golden : _grain, 0.5f, 0.34f, 0f, 0.9f, i * 9 + 4, 0.5f);
            }
            // Two belts of hair move it, and nothing else does.
            Belt(c, 0.245f, 9.5f, hair, shift, lift);
            Belt(c, 0.6f, 9.5f, hair, shift, lift);

            // The rods in its snout, which it shoots into its prey.
            if (open < 0.9f) {
                Span<Vector3> rod = stackalloc Vector3[3];
                for (int i = 0; i < 7; i++) {
                    float a = i * MathHelper.TwoPi / 7f + _roll, t = 0.6f * MathF.Cos(a);
                    for (int k = 0; k < rod.Length; k++) rod[k] = _body.On(c, 0.01f + 0.105f * k, t * (k == 2 ? 0.4f : 1f), 0.6f * MathF.Sin(a));
                    c.Thread(rod, 0.4f, 0.55f, Ink.Cytoplasm, 1.3f * (1f - open), 0.8f * (1f - open));
                }
            } else {
                c.Blob(_body.On(c, 0.01f, 0f, 0f), _body.WidthAt(0.01f), 2f, _body.SideAt(0f), _skin, 0.8f, 0.3f);
            }
            // The nucleus is bent like a horseshoe.
            Span<Vector3> shoe = stackalloc Vector3[25];
            for (int i = 0; i < shoe.Length; i++) {
                float a = -2.2f + 4.4f * i / (shoe.Length - 1f), t = 0.62f * MathF.Sin(a);
                shoe[i] = _body.On(c, 0.56f - 0.13f * MathF.Cos(a), t * (0.9f + 0.1f * shift), t * 0.12f * lift);
            }
            c.Thread(shoe, 4.4f, 4.4f, _nucleus, 0.35f, 0.4f, 0.5f, 1e6f, true);

            for (int i = 0; i < _grains.Length; i++) {
                Vector4 g = _grains[i];
                if (g.W * c.Detail < 1.1f) continue;
                float r = g.W;
                // They stream around slowly.
                float s = 0.6f + (g.X - 0.6f) * MathF.Cos(_time * 0.05f + g.Y * 2f) * 0.35f + (g.X - 0.6f) * 0.65f;
                c.Bead(_body.Within(c, s, g.Y * shift - g.Z * lift, g.Y * lift + g.Z * shift, ref r), r, i % 11 == 0 ? Ink.Lime : i % 3 == 0 ? Ink.Golden : _grain, 0.9f, 0.6f);
            }
            for (int i = 0; i < 4; i++) {
                float h = Rng.Hash(i * 13 + (int)(_seed * 40f)), a = h * 6.28f, r = 4f + 5f * h;
                Vector3 p = _body.Within(c, 0.42f + 0.13f * i, 0.55f * MathF.Cos(a + _roll), 0.55f * MathF.Sin(a + _roll), ref r);
                c.Bead(p, r, i == 0 ? Ink.Lime : Ink.Golden, 1.3f, 0.65f, 0f, 0.8f, i * 7 + 3);
            }
            // What's left of its last meal, once its shape is gone.
            float soup = _full * (_meal != null ? _melt : _held != null ? 0f : 1f);
            if (soup > 0.02f) {
                for (int i = 0; i < 3; i++) {
                    float r = _body.Girth * (0.62f - 0.08f * i);
                    c.Blob(_body.Within(c, 0.42f + 0.16f * i, 0.2f * MathF.Sin(i * 2f + _seed) * shift, 0f, ref r), r * 1.1f, r, _body.ForwardAt(0.5f), i == 1 ? Ink.Golden : Ink.Olive, 1.2f * soup, 0.42f * soup, 0f, 0.8f, i * 5 + 2, 0.4f);
                }
            }
            // It empties about every ten seconds.
            float beat = (_time + _seed) % 10f / 10f, size = 8.5f * (beat < 0.95f ? MathF.Sqrt(beat / 0.95f) : (1f - beat) / 0.05f);
            Vector3 v = _body.On(c, 0.9f, 0f, 0f);
            c.Bead(v, size, Ink.Water, -2.2f, 0f);
            c.Bead(v, size, Ink.Cytoplasm, 0.35f, 0.25f, 1f);
        }
        void Belt(Canvas c, float s, float hair, float strength, float shift, float lift) {
            if (strength <= 0.02f) return;
            _body.Cilia(c, Ink.Cytoplasm, hair, 1.5f, 18f, 20f, 5f, 1.2f * strength, 0.17f, s - 0.05f, s + 0.05f);
            c.Blob(_body.On(c, s, 0f, 0.8f), _body.WidthAt(s) * 0.96f, 1.1f, _body.SideAt(s), _skin, 0.6f, 0.35f);
            if (c.Detail < 1.5f) return;
            Span<Vector3> p = stackalloc Vector3[3];
            for (int i = 0; i < 15; i++) {
                float t = -0.93f + 1.86f * i / 14f, up = MathF.Sqrt(1f - t * t), sweep = 0.5f + 0.5f * MathF.Sin(c.Time * 20f - i * 0.9f);
                p[0] = _body.On(c, s, t, up);
                Vector2 d = _body.SideAt(s) * (t * 0.8f) - _body.ForwardAt(s) * (0.2f + 0.7f * sweep);
                p[1] = p[0] + new Vector3(d * (hair * 0.5f), 1f);
                p[2] = p[1] + new Vector3((d - _body.ForwardAt(s) * 0.4f) * (hair * 0.45f), 1f);
                c.Thread(p, 0.34f, 0.18f, Ink.Cytoplasm, 1.4f * strength, 1.1f * strength);
            }
        }

        readonly Body _body = new(45);
        readonly Func<float, float> _shape;
        Vector4[] _grains = new Vector4[330];
        Fission _fission = new();
        /// <summary>How long it is once it's grown.</summary>
        float _size, _seed;
        float _length => _size * _fission.Long;
        Organism _quarry, _held;
        /// <summary>What it swallowed, while its shape can still be seen.</summary>
        Paramecium _meal;
        float _melt, _full, _gape, _time, _timer, _turn, _pace = 120f, _go, _roll, _back, _look, _hunting, _deep, _spin = 1f;
        static readonly Ink _skin = new(0.72f, 0.68f, 0.5f), _grain = new(0.76f, 0.7f, 0.42f), _nucleus = new(0.62f, 0.6f, 0.52f);
    }

    /// <summary>The needles that a `Paramecium` shoots at whoever grabs it. They tangle up and drift away.</summary>
    public sealed class Needles : Organism {
        public Needles(Vector2 at, float z, Vector2 way) {
            Position = at;
            Z = z;
            Radius = 90f;
            for (int i = 0; i < _all.Length; i++) {
                float a = MathF.Atan2(way.Y, way.X) + (Rng.Next() < 0.5f ? 1.5f : -1.5f) + Rng.Bell() * 1.1f;
                var d = new Vector2(MathF.Cos(a), MathF.Sin(a));
                _all[i] = new Needle { At = new Vector3(d * Rng.Range(4f, 16f), Rng.Bell() * 6f), Speed = d * Rng.Range(10f, 95f), Angle = a + Rng.Bell() * 0.6f, Spin = Rng.Bell() * 0.5f, Length = Rng.Range(9f, 19f) };
            }
        }
        struct Needle {
            public Vector3 At;
            public Vector2 Speed;
            public float Angle, Spin, Length;
        }
        public override void Update(World w, float dt) {
            _age += dt;
            Position += w.Flow(Position, Z) * (0.5f * dt);
            foreach (ref Needle n in _all.AsSpan()) {
                n.At += new Vector3(n.Speed * dt, 0f);
                n.Speed *= MathF.Exp(-2.6f * dt);
                n.Angle += n.Spin * dt * MathF.Exp(-_age * 0.15f);
            }
            Gone = _age > 34f;
        }
        public override string Label => "Trichocysts of a Paramecium";
        internal override bool Backdrop => true;
        public override void Draw(Canvas c) {
            Vector3 at = c.At(Position, Z);
            float fade = Math.Clamp((34f - _age) / 16f, 0f, 1f);
            Span<Vector3> p = stackalloc Vector3[2];
            foreach (ref Needle n in _all.AsSpan()) {
                var d = new Vector3(MathF.Cos(n.Angle), MathF.Sin(n.Angle), 0f) * (n.Length * 0.5f * MathF.Min(_age * 9f, 1f));
                p[0] = at + n.At + d;
                p[1] = at + n.At - d;
                c.Thread(p, 0.24f, 0.12f, Ink.Cytoplasm, 1.3f * fade, 0.9f * fade);
            }
        }
        readonly Needle[] _all = new Needle[70];
        float _age;
    }
}
