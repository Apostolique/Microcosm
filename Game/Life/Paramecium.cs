using System;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// The slipper everyone knows, and a smaller one that's green with the algae that live in it. Some of the first kind have
    /// bacteria in their nucleus, which swells up until it fills a good part of the cell.
    /// </summary>
    public sealed class Paramecium : Organism {
        public Paramecium(Vector2 position, float z, float grown = 1f, bool green = false, bool sick = false) {
            Green = green;
            Sick = sick;
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _length = green ? Rng.Range(100f, 130f) : Rng.Range(165f, 225f);
            _scale = green ? 0.62f : 1f;
            _grown = grown;
            _seed = Rng.Next() * 20f;
            _roll = Rng.Angle();
            _speed = Rng.Range(38f, 72f);
            _pulse = Rng.Range(0f, 9f);
            _food = new Food[11];
            for (int i = 0; i < _food.Length; i++) _food[i] = new Food { Phase = Rng.Next(), Ring = Rng.Range(0.3f, 0.85f), Size = Rng.Range(0.55f, 1.05f), Tint = Rng.Next(), Side = Rng.Range(-0.7f, 0.7f) };
            _grains = new Vector4[150];
            for (int i = 0; i < _grains.Length; i++) {
                Vector2 d = Rng.Disc();
                // Crystals pile up at both ends.
                float s = Rng.Next() < 0.35f ? (Rng.Next() < 0.6f ? Rng.Range(0.05f, 0.2f) : Rng.Range(0.8f, 0.95f)) : Rng.Range(0.08f, 0.92f);
                _grains[i] = new Vector4(s, d.X * 0.88f, d.Y * 0.88f, 0.45f + 1.1f * MathF.Pow(Rng.Next(), 3f));
            }
            if (green) {
                _algae = new Vector4[260];
                for (int i = 0; i < _algae.Length; i++) _algae[i] = new Vector4(MathF.Sqrt(Rng.Next()), Rng.Angle(), Rng.Range(-0.85f, 0.85f), Rng.Range(1.9f, 2.9f));
            }
            if (sick) {
                _rods = new Vector3[30];
                for (int i = 0; i < _rods.Length; i++) _rods[i] = new Vector3(Rng.Disc() * 0.8f, 0.5f * Rng.Bell());
            }
            Shape();
        }

        public readonly bool Green, Sick;
        public override string Name => Green ? "Paramecium bursaria" : "Paramecium caudatum";
        public override float GoodView => Green ? 170f : 260f;
        /// <summary>The algae in the green ones need it.</summary>
        public override float Sunny => Green ? 0.7f : 0f;
        public override float Homing => 0.3f;
        public override float Weight => 4f;
        public override void Outline(Contacts c) => c.Add(_body);
        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            // It's soft enough to fold around things.
            _bend = Math.Clamp(_bend + t.Turn * (t.At > 0.5f ? 1.6f : -1.6f), -0.9f, 0.9f);
            if (t.Ahead < 0.3f || t.Depth < 2.5f || _state is Mode.Back or Mode.Turn || _split > 0f) return;
            // The avoiding reaction: back up, swing around, try again.
            _state = Mode.Back;
            _timer = Rng.Range(0.5f, 1.1f);
            _turn = Rng.Range(1f, 2.4f) * Away(t);
        }
        public override Moment Moment(World w) => _split > 0f ? new Moment(_split < 0.6f ? 0.9f : 0.45f, "dividing") : base.Moment(w) is { Interest: > 0f } m ? m : Sick ? new Moment(0.05f, "infected") : default;

        public bool Dividing => _split > 0f;
        public override float HalfLength => _body.Length * 0.5f;
        public override float Girth => _body.Girth;
        public override float Meat => Green ? 0.55f : 0.8f;
        public override Ink Tint => Green ? Ink.Chlorophyll : Ink.Olive;

        /// <summary>How a hunter holds it by the middle.</summary>
        internal struct Hold {
            /// <summary>`Out` points out of the mouth.</summary>
            public Vector2 Mouth, Out;
            /// <summary>`Depth` is how far down the middle is, `Bend` goes from 0 for straight to 1 for folded in half, and `Room` is the half width of the hunter.</summary>
            public float Depth, Bend, Room, Shrink;
        }
        internal void Fold(in Hold hold) {
            if (!_folded) _flip = Direction.X * -hold.Out.Y + Direction.Y * hold.Out.X < 0f;
            _folded = true;
            _hold = hold;
            Shape();
        }
        /// <summary>What's inside of the hunter gets pressed together.</summary>
        void Press() {
            Vector2 side = new(-_hold.Out.Y, _hold.Out.X);
            float half = _hold.Room * 0.48f;
            for (int i = 0; i < _body.N; i++) {
                Vector2 d = _body.Spine[i] - _hold.Mouth;
                float x = Math.Clamp((8f - Vector2.Dot(d, _hold.Out)) / 24f, 0f, 1f) * MathF.Min(_hold.Depth / 20f, 1f);
                x = x * x * (3f - 2f * x);
                float across = Vector2.Dot(d, side);
                _body.Spine[i] += side * ((half * MathF.Tanh(1.5f * across / half) - across) * x);
                _body.Width[i] = MathHelper.Lerp(_body.Width[i], MathF.Min(_body.Width[i], half), x);
            }
        }

        struct Food {
            public float Phase, Ring, Size, Tint, Side;
        }

        public override void Update(World w, float dt) {
            _folded = false;
            _timer -= dt;
            Vector2 away = w.Avoid(Position, Z, 34f);
            bool blocked = away != Vector2.Zero;

            if (_state != Mode.Back && blocked && Vector2.Dot(away, Direction) < -0.2f && _timer < 1.2f) {
                _state = Mode.Back;
                _timer = Rng.Range(0.5f, 0.9f);
                _turn = Rng.Range(1.2f, 2.6f) * (Rng.Next() < 0.5f ? -1f : 1f);
            } else if (_timer < 0f) {
                switch (_state) {
                    case Mode.Back:
                        _state = Mode.Turn;
                        _timer = Rng.Range(0.5f, 1f);
                        break;
                    case Mode.Turn:
                        _state = Mode.Swim;
                        _timer = Rng.Range(4f, 11f);
                        _turn = Rng.Range(-0.12f, 0.12f);
                        break;
                    case Mode.Swim:
                        _state = Rng.Next() < 0.55f ? Mode.Graze : Mode.Turn;
                        _timer = _state == Mode.Graze ? Rng.Range(4f, 10f) : 0.7f;
                        _turn = _state == Mode.Graze ? Rng.Range(-0.25f, 0.25f) : Rng.Range(-1.6f, 1.6f);
                        break;
                    default:
                        _state = Mode.Swim;
                        _timer = Rng.Range(5f, 12f);
                        _turn = Rng.Range(-0.1f, 0.1f);
                        break;
                }
            }
            float target = _state switch { Mode.Back => -0.55f, Mode.Turn => 0.12f, Mode.Swim => 1f, _ => 0.16f };
            if (_split > 0f) target *= 0.35f;
            _go = Microscope.Approach(_go, target, 4f, dt);
            _spin = Microscope.Approach(_spin, _turn, 3f, dt);
            Heading += _spin * dt;
            _roll += _go * dt * 1.7f;
            _bend = Microscope.Approach(_bend, Math.Clamp(_spin * 0.35f, -0.5f, 0.5f), 2f, dt);
            float wobble = MathF.Sin(_roll) * 0.13f * _go;
            Vector2 dir = new(MathF.Cos(Heading + wobble), MathF.Sin(Heading + wobble));
            Vector2 v = dir * _speed * _go;
            Position += (v + w.Flow(Position, Z) * 0.3f) * dt;
            _tilt = MathF.Cos(_roll) * 6f * _go;
            _deep += dt * 0.11f;
            Z = Microscope.Approach(Z, MathF.Sin(_deep + _seed) * 24f, 0.25f, dt);
            w.Stir(Position, Z, v, 26f);

            Vector2 mouth = Position + dir * _length * 0.08f;
            _hunger += dt;
            if (_hunger > 0.25f) {
                _hunger = 0f;
                Energy = MathF.Min(Energy + 0.036f * w.Plankton.Eat(World.Home(mouth), Z, 20f), 1.3f);
            }
            // The algae feed it when there's nothing to eat.
            if (Green && Energy < 0.7f) Energy += dt * 0.0045f;
            Live(w, dt, 260f);
            if (Energy > 0.55f && _grown < 1.3f) {
                _grown += dt * 0.0045f;
                Energy -= dt * 0.0015f;
            }
            _pulse += dt;
            for (int i = 0; i < _food.Length; i++) _food[i].Phase = (_food[i].Phase + dt * 0.02f) % 1f;

            if (_split == 0f && _grown > 1.25f && w.Count<Paramecium>(p => p.Green == Green) < (Green ? 7 : 17)) _split = 0.001f;
            if (_split > 0f) {
                _split += dt / 38f;
                if (_split >= 1f) {
                    w.Say(Cue.Divide, Position, Z);
                    _split = 0f;
                    _grown = 0.62f;
                    Position += dir * _length * 0.31f;
                    w.Add(new Paramecium(World.Home(Position - dir * _length * 0.62f), Z, 0.62f, Green, Sick && Rng.Next() < 0.75f) { Heading = Heading + Rng.Range(-0.3f, 0.3f), _speed = _speed, _length = _length, Energy = Energy * 0.6f });
                    Energy *= 0.6f;
                }
            }
            Shape();
        }

        protected override void Die(World w) => w.Add(new Remains(this, Name + ", dying", _body, _skin, 0.17f, 0.34f, 0.5f, Green ? Ink.Chlorophyll : Ink.Olive, Green ? Ink.Lime : Ink.Brown, Green ? 300 : 480));

        void Shape() {
            float length = _length * MathF.Min(_grown, 1.25f) * (1f + 0.12f * _split);
            Radius = length * 0.55f + 20f;
            _body.Girth = (Green ? 0.205f : 0.142f) * _length;
            float wide = _body.Girth * MathF.Pow(MathF.Min(_grown, 1.2f), 0.6f);
            if (_folded) _body.Hinge(Position, _hold.Out, length * _hold.Shrink, _hold.Bend, _flip);
            else _body.Bend(Position, Heading, length, _bend, 0.035f, 1f, _pulse * 1.4f);
            float groove = _folded ? 0f : MathF.Cos(_roll);
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i];
                float round = MathF.Pow(MathF.Max(MathF.Sin(MathF.PI * MathF.Pow(s, 0.86f)), 0f), 0.55f);
                float taper = 0.8f + 0.36f * s - (Green ? 0.2f : 0.55f) * MathF.Pow(MathF.Max(s - 0.62f, 0f) / 0.38f, 2f);
                float pinch = 1f - _split * 0.93f * Bump(s, 0.5f, 0.05f + 0.1f * (1f - _split * 0.5f));
                float twin = 1f + _split * 0.12f * (Bump(s, 0.27f, 0.12f) + Bump(s, 0.73f, 0.12f));
                float oral = Bump(s, 0.34f, 0.17f);
                _body.Width[i] = MathF.Max(wide * round * taper * pinch * twin * (1f - 0.13f * oral), 0.05f);
                // The groove spirals to the other side as the cell rolls.
                _body.Spine[i] += _body.Side[i] * (wide * 0.2f * groove * (oral - 0.6f * Bump(s, 0.08f, 0.1f)));
                _body.Depth[i] = Z + (0.5f - s) * 2f * _tilt;
            }
            if (_folded) Press();
        }

        public override void Draw(Canvas c) {
            float shift = MathF.Cos(_roll), lift = MathF.Sin(_roll);
            _body.Skin(c, Kind.Ciliate, _skin, 0.17f, 0.34f, 21f, _roll + _seed, 0.5f);
            float hair = 1f - Limp;
            if (hair > 0.02f) _body.Cilia(c, Ink.Cytoplasm, 9.5f, 1.55f, 34f, 9f, 5f, 0.8f * hair, 0.13f);
            // The longer tuft at the back.
            if (hair > 0.02f) _body.Cilia(c, Ink.Cytoplasm, 15f, 1.8f, 60f, 4f, 4f, 0.7f * hair, 0.13f, 0.955f, 1f);

            // Nuclei.
            float apart = _split * 0.22f;
            for (int k = 0; k < (_split > 0f ? 2 : 1); k++) {
                float s = 0.5f + (k == 0 ? -apart : apart);
                Vector2 f = _body.ForwardAt(s);
                Vector3 n = P(c, s, 0.18f * shift, 0.18f * lift);
                float swell = Sick ? 1.45f : _scale;
                c.Blob(n, (20f - 5f * _split) * swell, 11.5f * swell, f, _nucleus, 1.9f, Sick ? 0.5f : 0.32f, 0f, 0.45f, 3);
                if (Sick) c.Blob(n, (20f - 5f * _split) * swell, 11.5f * swell, f, _nucleus, 1f, 0.35f, 1f);
                if (Sick) Bacteria(c, n, f, (20f - 5f * _split) * swell, 11.5f * swell);
                c.Blob(P(c, s + 0.02f, 0.18f * shift + 0.36f, 0.3f * lift), 4f * _scale, 3f * _scale, f, _nucleus, 1.1f, 0.4f);
            }

            // Gullet.
            Vector3 throat = P(c, 0.4f, 0.42f * shift, 0.42f * lift);
            c.Blob(throat, 17f * _scale, 4.2f * _scale, Turn(_body.ForwardAt(0.4f), 0.5f * shift), Ink.Cytoplasm, -1.9f, 0.4f, 0.35f);

            if (Green) Algae(c, shift, lift);

            // Food moves around with the stream of the cytoplasm.
            foreach (ref readonly Food f in _food.AsSpan()) {
                float a = f.Phase * MathHelper.TwoPi;
                float s = 0.53f + 0.31f * MathF.Cos(a) * f.Ring;
                if (_split > 0.3f) s += 0.1f * _split * MathF.Sign(s - 0.5f);
                float t = MathF.Sin(a) * 0.62f;
                float r = 6.6f * f.Size * _scale;
                Vector3 p = _body.Within(c, s, t * shift - f.Side * 0.5f * lift, t * lift + f.Side * 0.5f * shift, ref r);
                Ink ink = f.Tint < 0.4f ? Ink.Olive : f.Tint < 0.7f ? Ink.Brown : Ink.Cytoplasm;
                c.Bead(p, r, ink, 1.1f, 0.3f, 0.5f);
                c.Bead(p, r * 0.74f, ink, 1.1f, 0.65f, 0f, 0.85f, (int)(f.Size * 40f));
            }

            Vacuole(c, 0.2f, 0f, shift, lift);
            Vacuole(c, 0.79f, 4.4f, shift, lift);

            if (c.Detail > 1.4f) {
                for (int i = 0; i < _grains.Length; i++) {
                    Vector4 g = _grains[i];
                    if (g.W * c.Detail < 1.1f) continue;
                    c.Bead(P(c, g.X, g.Y * shift - g.Z * lift, g.Y * lift + g.Z * shift), Sick && i % 3 == 0 ? g.W * 1.4f : g.W, Sick && i % 3 == 0 ? Ink.Rust : i % 5 == 0 ? Ink.Olive : Ink.Cytoplasm, 0.75f, 0.35f);
                }
            }
        }

        /// <summary>The algae ride along with the stream.</summary>
        void Algae(Canvas c, float shift, float lift) {
            for (int i = 0; i < _algae.Length; i++) {
                Vector4 g = _algae[i];
                float a = g.Y + _pulse * 0.09f, t = 0.95f * g.X * MathF.Sin(a), s = 0.5f + 0.45f * g.X * MathF.Cos(a), r = g.W;
                if (_split > 0.3f) s += 0.06f * _split * MathF.Sign(s - 0.5f);
                float up = g.Z * MathF.Sqrt(MathF.Max(1f - t * t, 0f));
                c.Bead(_body.Within(c, s, t * shift - up * lift, t * lift + up * shift, ref r), r, Ink.Chlorophyll, 1f, 0.75f, 0.2f, 0.4f, i & 31);
            }
        }
        /// <summary>`Holospora`: curved rods, packed side by side.</summary>
        void Bacteria(Canvas c, Vector3 at, Vector2 f, float rx, float ry) {
            if (c.Detail < 1.6f) return;
            Span<Vector3> rod = stackalloc Vector3[4];
            var n = new Vector2(-f.Y, f.X);
            for (int i = 0; i < _rods.Length; i++) {
                Vector3 r = _rods[i];
                float a = r.Z + r.Y * 0.9f, half = 5f + 2.5f * Rng.Hash(i);
                Vector2 d = f * MathF.Cos(a) + n * MathF.Sin(a), side = new(-d.Y, d.X);
                Vector3 middle = at + new Vector3(f * (r.X * rx * 0.85f) + n * (r.Y * ry), 2f * MathF.Sin(i));
                for (int k = 0; k < rod.Length; k++) {
                    float q = k / 1.5f - 1f;
                    rod[k] = middle + new Vector3(d * (q * half) + side * (1.6f * q * q), 0f);
                }
                c.Thread(rod, 0.7f, 0.5f, Ink.Cytoplasm, 2f, 1.3f);
            }
        }

        /// <summary>Fills up over ~8 seconds, then empties in a blink and shows the canals that feed it.</summary>
        void Vacuole(Canvas c, float s, float offset, float shift, float lift) {
            float t = (_pulse + offset) % 8.8f / 8.8f;
            float size = t < 0.94f ? MathF.Sqrt(t / 0.94f) : 1f - (t - 0.94f) / 0.06f;
            Vector3 p = P(c, s, -0.4f * shift, 0.5f * MathF.Abs(lift) + 0.2f);
            float r = 8.6f * size * _scale;
            if (r > 0.6f) {
                c.Bead(p, r, Ink.Water, -2.3f * size, 0f);
                c.Bead(p, r, Ink.Cytoplasm, 0.35f, 0.22f, 1f);
            }
            float canals = MathF.Max(1f - t * 1.7f, 0f) + (t > 0.94f ? 1f : 0f);
            if (canals < 0.05f) return;
            for (int i = 0; i < 7; i++) {
                float a = i * MathHelper.TwoPi / 7f + offset;
                var d = new Vector2(MathF.Cos(a), MathF.Sin(a));
                c.Blob(p + new Vector3(d * (r + 7f * _scale), 0f), 6f * _scale, 1.5f * canals, d, Ink.Water, -0.8f * canals, 0f);
            }
        }

        Vector3 P(Canvas c, float s, float t, float up) {
            Vector3 p = _body.Map(s, t, up);
            return c.At(new Vector2(p.X, p.Y), p.Z);
        }
        static Vector2 Turn(Vector2 v, float a) {
            float cos = MathF.Cos(a), sin = MathF.Sin(a);
            return new Vector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
        }

        enum Mode { Swim, Back, Turn, Graze }
        Mode _state = Mode.Swim;
        readonly Body _body = new(32);
        readonly Food[] _food;
        readonly Vector4[] _grains;
        readonly Vector4[] _algae;
        readonly Vector3[] _rods;
        readonly float _seed, _scale;
        float _length, _speed;
        Hold _hold;
        bool _folded, _flip;
        float _grown, _roll, _go = 0.5f, _spin, _turn, _bend, _timer = 3f, _tilt, _pulse, _split, _hunger, _deep;
        static readonly Ink _skin = new(0.62f, 0.62f, 0.52f), _nucleus = new(0.6f, 0.58f, 0.54f);
    }
}
