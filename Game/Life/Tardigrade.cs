using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A water bear. It walks on eight stubby legs, one claw hold at a time, and pierces what it eats with two needles. The round
    /// cells that slosh around inside of it are its reserves. It's clumsy on glass, so it often ends up rolling and curling on its
    /// side with its legs in the water.
    /// </summary>
    public sealed class Tardigrade : Organism {
        /// <param name="moss">The yellow kind, that hunts the rotifers it shares its moss with.</param>
        public Tardigrade(Vector2 position, float z, bool moss = false) {
            _moss = moss;
            _skin = moss ? _yellow : _clear;
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _length = Rng.Range(240f, 320f);
            _width = _length * 0.17f;
            _body.Rest = _length;
            _body.Girth = _width;
            Radius = _length * 0.8f;
            _seed = Rng.Next() * 20f;
            _timer = Rng.Range(3f, 8f);
            _sure = Rng.Range(2f, 25f);
            _eggs = Rng.Next() < 0.4f;
            _body.Flatness = 0.8f;
            for (int i = 0; i < _cells.Length; i++) {
                Vector2 d = Rng.Disc();
                _cells[i] = new Vector4(Rng.Range(0.17f, 0.95f), d.X * 0.92f, d.Y * 0.9f, Rng.Range(2.4f, 6f));
            }
            Shape();
            for (int k = 0; k < Legs; k++) {
                _feet[k].At = World.Home(Rest(k) + Direction * Rng.Range(-Stride, Stride) * 0.8f);
                _feet[k].Step = 1f;
            }
        }

        public override string Name => "Tardigrade";
        public override float GoodView => 340f;
        public override float Weight => 45f;
        public override float Girth => _width;
        public override void Outline(Contacts c) => c.Add(_body);
        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            if (t.Ahead > 0.3f && t.Depth > 2f) _turn = 0.6f * Away(t);
        }
        public override Vector2 Mouth => World.Home(_body.Spine[0]);
        public override float Grip => 2.6f;

        static bool Prey(Organism o) => o is Chlamydomonas or Euglena;
        static bool Game(Organism o) => o is Rotifer { Orange: true };
        public override bool Eats(Organism o) => Prey(o) || _moss && Game(o);
        /// <summary>How many seconds it takes to empty something, after `Pierce` to get through the skin.</summary>
        static float Drink(Organism prey) => prey is Rotifer ? 20f : prey is Euglena ? 8f : 3.5f;
        const float Pierce = 1.4f;
        /// <summary>It holds a rotifer by the foot, and anything small by whichever end is closer. Then it sucks it dry.</summary>
        internal override bool Take(World w, Organism prey, float dt) {
            float before = prey.Drained, drink = Drink(prey);
            prey.Caught += dt;
            float k = 1f - MathF.Exp(-dt * 5f);
            Vector2 f = _body.Forward[0];
            if (prey is Rotifer) prey.Heading += MathHelper.WrapAngle(MathF.Atan2(f.Y, f.X) - prey.Heading) * k;
            else prey.LineUp(f, k);
            Vector2 at = World.Home(_body.Spine[0] + f * (prey is Rotifer ? -2f : prey.HalfLength * 0.9f));
            prey.Position = World.Home(prey.Position + World.Delta(prey.Position, at) * k);
            prey.Z = MathHelper.Lerp(prey.Z, _body.Depth[0], k);
            prey.Drained = Math.Clamp((prey.Caught - Pierce) / drink, 0f, 1f);
            prey.Carried();
            if (before <= 0f && prey.Drained > 0f) w.Say(Audio.Cue.Gulp, Mouth, Z, 0.8f);
            _juice = prey.Tint;
            _sucks = prey.Drained is > 0f and < 1f;
            _full = MathF.Min(_full + (prey.Drained - before) * (prey is Rotifer ? 1f : prey is Euglena ? 0.6f : 0.35f), 1f);
            if (prey.Caught < Pierce + drink + 0.7f) return false;
            // The skin stays behind.
            w.Add(new Husk(prey, f * 9f + Rng.Disc() * 4f));
            return true;
        }

        public override Moment Moment(World w) => base.Moment(w) is { Interest: > 0f } m ? m : _tumble > 0f && MathF.Cos(_roll) < 0.6f ? new Moment(0.45f, "tumbling") : default;

        const int Legs = 8;
        const float Stride = 13f;
        const int Joints = 14;
        struct Foot {
            public Vector2 At, From;
            /// <summary>1 when it stands, less while it swings forward.</summary>
            public float Step;
        }
        static readonly float[] _hips = [0.25f, 0.46f, 0.67f, 0.93f];

        public override void Update(World w, float dt) {
            _time += dt;
            // It can dry out and wait for years, so it doesn't starve.
            Energy = MathF.Max(Energy - dt / 700f, 0.15f);
            _timer -= dt;
            if (_timer < 0f) {
                bool walk = Rng.Next() < 0.8f;
                _pace = walk ? Rng.Range(26f, 46f) : Rng.Range(0f, 5f);
                _timer = walk ? Rng.Range(6f, 16f) : Rng.Range(2f, 6f);
                _turn = Rng.Bell() * 0.42f;
            }
            Vector2 away = w.Avoid(Mouth, Z, 4f);
            bool eats = w.Time - FedAt < 0.3f;
            if (_quarry != null && (_quarry.Gone || _quarry.Captor != null)) _quarry = null;
            if (_quarry != null && !eats) _go = MathF.Max(_go, 24f);
            float turn = _quarry != null ? Math.Clamp(Toward(World.Delta(Mouth, _quarry.Position)), -1f, 1f) : away == Vector2.Zero || _timer % 6f > 3f ? _turn : Math.Clamp(Toward(away), -1f, 1f) * 0.5f;
            if (eats) turn *= 0.25f;
            Tumble(eats || _quarry != null, dt);
            _go = Microscope.Approach(_go, eats ? 0f : _tumble > 0f ? 3f : _pace, 1.5f, dt);
            _spin = Microscope.Approach(_spin, turn, 1.2f, dt);
            Heading += (_spin * (0.3f + _go / 40f) + _rollSpeed * 0.08f) * dt;
            // Every step gives it a small push, so it never glides.
            float gait = 1f + 0.35f * MathF.Sin(_walked / Stride * 1.6f);
            Position += Direction * (_go * gait * dt) + w.Flow(Position, Z) * (0.05f * dt);
            _walked += _go * dt;
            _deep += dt * 0.03f;
            Z = Microscope.Approach(Z, MathF.Sin(_deep + _seed) * 16f, 0.12f, dt);
            Shape();
            Walk(dt);

            _hunger += dt;
            if (_hunger > 0.5f) {
                _hunger = 0f;
                Energy = MathF.Min(Energy + 0.01f * w.Plankton.Eat(Mouth, Z, 18f), 1.3f);
                if (Energy < 1.1f && w.Nearest(Mouth, Z, 34f, 24f, Prey) is { } prey) prey.Captor = this;
                _quarry = _moss && !eats && Energy < 0.8f ? w.Nearest(Mouth, Z, 240f, 40f, Game) : null;
                if (_quarry != null && World.Delta(Mouth, _quarry.Position).Length() < 30f) {
                    _quarry.Captor = this;
                    _quarry = null;
                }
            }
            _bite = Microscope.Approach(_bite, eats ? 1f : 0f, 8f, dt);
            _flow = Microscope.Approach(_flow, eats && _sucks ? 1f : 0f, 3f, dt);
            // What it drank turns brown like the rest.
            if (!eats) _full = MathF.Max(_full - dt / 130f, 0f);
            if (Energy > 1.05f && !w.InView(Position, 400f) && Rng.Chance(0.01f, dt) && w.Room<Tardigrade>(_moss ? 7 : 5)) {
                Energy *= 0.5f;
                w.Add(new Tardigrade(World.Home(Position + Rng.Disc() * 80f), Z, _moss));
            }
        }
        public override void Carried() => Shape();

        /// <summary>It loses its grip every now and then, and rolls and curls around until it's back on its feet.</summary>
        void Tumble(bool busy, float dt) {
            if (_tumble <= 0f) {
                _sure -= dt;
                _curlTo = 0.25f + 0.2f * MathF.Sin(_time * 0.4f + _seed);
                if (_sure < 0f && !busy) {
                    _tumble = Rng.Range(8f, 18f);
                    _next = 0f;
                    _way = Rng.Next() < 0.5f ? 1f : -1f;
                }
            } else {
                _tumble -= dt;
                _next -= dt;
                if (_tumble <= 0f || busy) {
                    _tumble = 0f;
                    _sure = Rng.Range(9f, 30f);
                    _rollTo = MathHelper.TwoPi * MathF.Round(_roll / MathHelper.TwoPi);
                } else if (_next < 0f) {
                    _next = Rng.Range(1.3f, 3.4f);
                    if (Rng.Next() < 0.35f) _way = -_way;
                    _rollTo = _roll + _way * Rng.Range(0.7f, 1.9f);
                    // It pulls itself together most of the time, and stretches in between.
                    _curlTo = Rng.Next() < 0.3f ? Rng.Range(-0.6f, 0.3f) : Rng.Range(1.1f, 3.4f);
                    _lean = Rng.Bell() * 0.9f;
                }
            }
            if (_tumble <= 0f) _lean = 0f;
            _rollSpeed += ((_rollTo - _roll) * 4.5f - _rollSpeed * 3.2f) * dt;
            _roll += _rollSpeed * dt;
            // The back follows the front, so it's twisted in between.
            _backSpeed += ((_roll - _back) * 7f - _backSpeed * 4f) * dt;
            _back += _backSpeed * dt;
            _curlSpeed += ((_curlTo - _curl) * 6f - _curlSpeed * 4f) * dt;
            _curl += _curlSpeed * dt;
            _leaning = Microscope.Approach(_leaning, _lean, 1.5f, dt);
        }
        /// <summary>1 when a leg can't reach the glass.</summary>
        float Loose(int k) {
            float x = Math.Clamp((0.88f - _body.Roll(_hips[k / 2], 0f, 1f).Y) / 0.5f, 0f, 1f);
            return x * x * (3f - 2f * x);
        }
        Vector3 Hip(int k, float loose) {
            float side = k % 2 == 0 ? -1f : 1f;
            bool last = k / 2 == 3;
            return _body.Map(last ? 0.88f : _hips[k / 2], side * (last ? 0.4f : MathHelper.Lerp(0.62f, 0.32f, loose)), MathHelper.Lerp(-0.05f, last ? -0.3f : -0.6f, loose));
        }
        /// <summary>Where a foot goes when it has nothing to hold on to. It keeps paddling.</summary>
        Vector3 Paddle(int k) {
            int pair = k / 2;
            float side = k % 2 == 0 ? -1f : 1f, swing = MathF.Sin(_time * 3.4f - pair * 1.1f + side * 0.9f + _seed), pull = 0.5f + 0.5f * MathF.Sin(_time * 2.3f + k * 1.9f);
            Vector2 f = _body.ForwardAt(_hips[pair]), n = new(-f.Y, f.X);
            Vector2 d = pair == 3 ? _body.Roll(0.88f, side * 0.4f, -0.4f) : _body.Roll(_hips[pair], side * 0.5f, -0.87f);
            float reach = _width * (0.78f + 0.22f * pull);
            return Hip(k, 1f) + new Vector3((n * d.X + f * (pair == 3 ? -0.75f + 0.2f * swing : 0.1f + 0.42f * swing)) * reach, d.Y * reach * 0.35f);
        }

        /// <summary>Where a foot is when it's in the middle of its step.</summary>
        Vector2 Rest(int k) {
            int pair = k / 2;
            float side = k % 2 == 0 ? -1f : 1f;
            Vector3 p = _body.Place(_hips[pair], side, 0f);
            Vector2 f = _body.ForwardAt(_hips[pair]), n = new Vector2(-f.Y, f.X) * side;
            // The last pair holds on behind it.
            return new Vector2(p.X, p.Y) + (pair == 3 ? -f * 15f + n * 5f : n * 15f + f * 3f);
        }
        void Walk(float dt) {
            for (int k = 0; k < Legs; k++) {
                ref Foot foot = ref _feet[k];
                if (Loose(k) > 0.5f) {
                    Vector3 p = Paddle(k);
                    foot.At = World.Home(new Vector2(p.X, p.Y));
                    foot.Step = 1f;
                    continue;
                }
                Vector2 rest = Rest(k), f = _body.ForwardAt(_hips[k / 2]);
                Vector2 lag = World.Delta(World.Home(rest), foot.At);
                if (foot.Step >= 1f) {
                    float behind = -Vector2.Dot(lag, f);
                    bool other = _feet[k ^ 1].Step < 1f || k >= 2 && _feet[k - 2].Step < 0.6f;
                    // The foot holds on until the leg can't stretch any further.
                    if (behind > Stride && !other || lag.LengthSquared() > Stride * Stride * 3.2f) {
                        foot.Step = 0f;
                        foot.From = lag;
                    }
                    continue;
                }
                foot.Step = MathF.Min(foot.Step + dt * 3.2f, 1f);
                float e = foot.Step * foot.Step * (3f - 2f * foot.Step);
                Vector2 to = f * (Stride * (0.85f + 0.2f * Rng.Hash(k + (int)_walked)));
                foot.At = World.Home(rest + Vector2.Lerp(foot.From, to, e));
            }
        }

        void Shape() {
            float squash = 0.025f * MathF.Sin(_walked / Stride * 1.6f);
            float look = 0.3f * MathF.Sin(_time * 0.5f + _seed) * MathF.Sin(_time * 0.23f);
            float sway = 0.13f * MathF.Sin(_walked / Stride * 0.8f);
            _body.Twist(Position, Z, Heading, _length * (1f + squash) * (1f - 0.05f * MathF.Abs(_curl)), _leaning - _spin * 1.5f - look, _curl, _roll + sway, _back - sway, 0.05f, 0.8f, _time * 0.5f);
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i];
                float nose = MathF.Min(s / 0.13f, 1f), back = Math.Clamp((s - 0.72f) / 0.28f, 0f, 1f);
                float wide = 0.56f * MathF.Pow(nose * (2f - nose), 0.55f) + 0.44f * MathF.Pow(Math.Clamp((s - 0.12f) / 0.3f, 0f, 1f), 0.8f);
                // Each pair of legs sits on its own bulge.
                wide += 0.1f * (Bump(s, 0.25f, 0.055f) + Bump(s, 0.46f, 0.055f) + Bump(s, 0.67f, 0.055f)) - 0.07f * Bump(s, 0.165f, 0.035f) - 0.04f * (Bump(s, 0.355f, 0.03f) + Bump(s, 0.565f, 0.03f) + Bump(s, 0.785f, 0.04f));
                wide += 0.09f * _full * Bump(s, 0.5f, 0.2f);
                wide *= MathF.Sqrt(MathF.Max(1f - back * back * back, 0f));
                _body.Width[i] = MathF.Max(_width * wide * (1f - squash), 0.1f);
            }
        }

        public override void Draw(Canvas c) {
            for (int k = 0; k < Legs; k++) Leg(c, k);
            _body.Skin(c, Kind.Ciliate, _skin, 0.05f, 0.4f, 5f, _seed);

            // Folds between the segments. They don't have an edge, or they would look like needles when they're in focus.
            for (int k = 0; k < 7; k++) {
                float s = 0.16f + k * 0.105f;
                for (int i = -2; i <= 2; i++) {
                    float t = i * 0.33f;
                    c.Blob(_body.Facing(c, s + 0.012f * (1f - t * t), t, 0.75f * MathF.Sqrt(1f - t * t)), _body.WidthAt(s) * 0.36f, 4.4f, _body.SideAt(s), Ink.Cytoplasm, 0.55f, 0.1f, 0f, 0f, 0, 0f);
                }
            }

            float full = _eggs ? 0.5f : 0.8f;
            for (int i = 0; i < 11; i++) {
                float k = i / 10f, s = MathHelper.Lerp(0.3f, full, k);
                float r = _width * (0.5f - 0.2f * k * k + 0.05f * MathF.Sin(i * 2.4f + _time * 0.6f)) * (1f + 0.15f * _full);
                // The juice fills it from the front.
                float juice = Math.Clamp(_full * 1.9f - k * 0.95f, 0f, 1f), old = 1f - 0.85f * juice;
                Vector3 p = _body.On(c, s, 0.08f * MathF.Sin(i * 1.4f + _seed), 0f);
                c.Blob(p, r * 1.1f, r, _body.ForwardAt(s), i is < 2 or > 8 ? Ink.Olive : Ink.Brown, 1.2f, (i is < 2 or > 8 ? 0.7f : 0.95f) * old, 0f, 0.8f, i, 0.35f);
                if (juice > 0f) c.Blob(p, r * 1.1f, r, _body.ForwardAt(s), _juice, 0.4f * juice, 0.8f * juice, 0f, 0.6f, i + 40, 0.35f);
                if (i is > 2 and < 8) c.Blob(p, r * 0.8f, r * 0.62f, _body.ForwardAt(s), Ink.Dark, 0.5f * old, 0.24f * old, 0f, 0.9f, i + 20, 0.2f);
            }
            if (_eggs) {
                for (int i = 0; i < 13; i++) {
                    float s = 0.55f + 0.027f * i, r = _width * (0.29f + 0.05f * Rng.Hash(i + 7));
                    Vector3 p = _body.Within(c, s, 0.62f * MathF.Sin(i * 2.4f + _seed), 0.5f * MathF.Cos(i * 2.4f), ref r);
                    c.Blob(p, r * 1.12f, r, _body.ForwardAt(s + 0.1f * MathF.Sin(i)), Ink.Golden, 2.4f, 0.42f, 0.12f, 0.55f, i);
                }
            }
            float slosh = MathF.Sin(_walked / Stride * 1.6f);
            for (int i = 0; i < _cells.Length; i++) {
                Vector4 g = _cells[i];
                float r = g.W;
                if (r * c.Detail < 1.2f) continue;
                float h = i * 1.7f + _time * 0.25f;
                Vector3 p = _body.Within(c, Math.Clamp(g.X + 0.012f * slosh * g.Y + 0.01f * MathF.Sin(h), 0.02f, 0.98f), g.Y + 0.06f * MathF.Cos(h), g.Z, ref r);
                c.Bead(p, r, i % 4 == 0 ? Ink.Olive : _cell, 2.4f, 0.5f, 0.1f, 0.5f, i & 31);
            }
            Head(c);
        }

        void Head(Canvas c) {
            Vector2 f = _body.ForwardAt(0.1f);
            Vector3 throat = _body.On(c, 0.2f, 0f, 0f);
            float r = _width * 0.33f, pump = 1f + 0.05f * _bite * MathF.Sin(_time * 14f);
            c.Blob(throat, r * 1.2f, r * pump, f, _skin, 3f, 0.4f, 0.3f, 0.3f, 2);
            for (int side = -1; side <= 1; side += 2) {
                for (int k = 0; k < 2; k++) c.Blob(_body.On(c, 0.182f + 0.03f * k, 0.08f * side, 0.1f), 3.4f, 1.1f, f, Ink.Dark, 1.2f, 0.7f);
            }
            Swallow(c, throat, r * pump, f);
            Span<Vector3> tube = stackalloc Vector3[5], needle = stackalloc Vector3[12];
            float thrust = _bite * 0.012f * MathF.Max(MathF.Sin(_time * 9f), 0f);
            for (int side = -1; side <= 1; side += 2) {
                for (int i = 0; i < tube.Length; i++) tube[i] = _body.On(c, 0.01f + 0.15f * i / 4f, 0.055f * side, 0f);
                c.Thread(tube, 0.6f, 0.6f, Ink.Cytoplasm, 1.4f, 0.8f);
                // The needles.
                for (int i = 0; i < needle.Length; i++) {
                    float k = i / (needle.Length - 1f);
                    needle[i] = _body.On(c, 0.03f - thrust + 0.115f * k, side * (0.07f + 0.27f * k * k), 0.1f);
                }
                c.Thread(needle, 0.3f, 0.85f, Ink.Cytoplasm, 1.7f, 1f, 0f, 1e6f, true);
                // The muscle that holds each one.
                c.Blob(needle[^1], 3.6f, 2.2f, f, _skin, 1.1f, 0.35f, 0f, 0.3f, 4, 0.2f);
                c.Bead(_body.On(c, 0.098f, 0.6f * side, 0.15f), 2.3f, Ink.Dark, 0.9f, 1.7f);
            }
            c.Blob(_body.On(c, 0.008f, 0f, 0f) + new Vector3(_body.Forward[0] * 1.5f, 0f), 3.2f, 6.4f, _body.Forward[0], _skin, 1.4f, 0.4f, 0.4f);
        }

        /// <summary>What it drinks goes up the tube, through the pump in its throat, and into the stomach.</summary>
        void Swallow(Canvas c, Vector3 throat, float r, Vector2 f) {
            if (_flow < 0.02f) return;
            Span<Vector3> stream = stackalloc Vector3[9];
            for (int i = 0; i < stream.Length; i++) stream[i] = _body.On(c, 0.004f + 0.31f * i / (stream.Length - 1f), 0f, 0f);
            c.Thread(stream, 1.9f, 3.4f, _juice, 0.3f * _flow, 0.75f * _flow, 0.6f);
            c.Blob(throat, r * 0.95f, r * 0.75f, f, _juice, 0.4f * _flow, 0.5f * _flow, 0f, 0.6f, 6, 0.4f);
            for (int i = 0; i < 6; i++) {
                float k = (_time * 0.55f + i / 6f) % 1f;
                c.Blob(_body.On(c, 0.004f + 0.31f * k, 0f, 0f), 4.4f + 2f * k, 2.4f + 2.6f * k, _body.ForwardAt(0.3f * k), _juice, 0.8f * _flow, 0.9f * _flow, 0f, 0.5f, i, 0.6f);
            }
        }

        void Leg(Canvas c, int k) {
            int pair = k / 2;
            float side = k % 2 == 0 ? -1f : 1f, s = _hips[pair];
            Vector2 f = _body.ForwardAt(s);
            float loose = Loose(k);
            Vector3 hip = Hip(k, loose);
            hip = c.At(new Vector2(hip.X, hip.Y), hip.Z);
            Vector2 reach = World.Delta(World.Home(_body.Spine[_body.N / 2]), _feet[k].At) + _body.Spine[_body.N / 2];
            var end = new Vector3(reach, Z - 5f + 4f * MathF.Sin(_feet[k].Step * MathF.PI));
            if (loose > 0f) end = Vector3.Lerp(end, Paddle(k), loose);
            Vector3 foot = c.At(new Vector2(end.X, end.Y), end.Z);
            var d = new Vector2(foot.X - hip.X, foot.Y - hip.Y);
            float l = MathF.Max(d.Length(), 1f);
            d /= l;
            // The knee gives way toward the front.
            Vector3 bow = new(f * (pair == 3 ? 0f : 0.12f * l), 0f);
            float thick = _width * 0.37f, thin = _width * 0.19f;
            foot += new Vector3(d * (thin * 0.5f), 0f);
            Color color = _skin.WithAlpha(0.5f);
            var p0 = new Vector4(0.12f, 0.62f * _skin.Strength, 1e6f, 0.25f);
            Vector3 last = default;
            Vector2 lastSide = default;
            float lastWide = 0f, lastFade = 0f, arc = 0f;
            for (int i = 0; i <= Joints; i++) {
                // Closer together near the foot, which is round.
                float t = MathF.Sin(i * MathHelper.PiOver2 / Joints);
                Vector3 at = Vector3.Lerp(hip, foot, t) + bow * (4f * t * (1f - t));
                Vector3 slope = foot - hip + bow * (4f - 8f * t);
                Vector2 n = Vector2.Normalize(new Vector2(-slope.Y, slope.X));
                float toe = MathF.Min((1f - t) * l / (thin * 0.8f), 1f), root = MathF.Min(t / 0.3f, 1f);
                float wide = MathHelper.Lerp(thick, thin, t) * MathF.Sqrt(toe * (2f - toe)) * (0.75f + 0.25f * root) + 0.05f;
                // It fades into the body, where the skin has no edge.
                float fade = root * root * (3f - 2f * root);
                if (i > 0) {
                    float step = Vector3.Distance(at, last);
                    c.Tube(Kind.Filament, last, at, lastSide, n, lastWide, wide, arc, arc + step, 0f, 1f, color, p0, lastFade, fade);
                    arc += step;
                }
                (last, lastSide, lastWide, lastFade) = (at, n, wide, fade);
            }

            float grab = MathHelper.Lerp(MathF.Min(_feet[k].Step * 1.5f, 1f), 0.5f + 0.5f * MathF.Sin(_time * 4f + k * 2f), loose);
            var across = new Vector2(-d.Y, d.X);
            Span<Vector3> claw = stackalloc Vector3[4];
            for (int i = 0; i < 4; i++) {
                float spread = (i - 1.5f) * (0.34f + 0.22f * grab), out0 = MathF.Cos(spread), side0 = MathF.Sin(spread);
                for (int j = 0; j < claw.Length; j++) {
                    float t = j / 3f;
                    Vector2 p = d * (thin * -0.2f + 8.5f * t * out0) + across * (side0 * (thin * 0.9f + 8.5f * t) - MathF.Sign(spread) * 2.6f * t * t);
                    claw[j] = foot + new Vector3(p, -2f * t);
                }
                c.Thread(claw, 0.95f, 0.25f, Ink.Olive, 2f, 1f);
            }
        }

        readonly Body _body = new(96);
        readonly Vector4[] _cells = new Vector4[84];
        readonly Foot[] _feet = new Foot[Legs];
        readonly float _length, _width, _seed;
        readonly bool _eggs, _moss;
        readonly Ink _skin;
        Organism _quarry;
        /// <summary>What it's drinking, or drank last.</summary>
        Ink _juice = Ink.Chlorophyll;
        bool _sucks;
        float _flow, _full;
        float _time, _timer, _pace = 32f, _go, _turn, _spin, _walked, _deep, _hunger, _bite;
        float _sure, _tumble, _next, _way, _roll, _rollTo, _rollSpeed, _back, _backSpeed, _curl, _curlTo, _curlSpeed, _lean, _leaning;
        static readonly Ink _clear = new(0.76f, 0.73f, 0.64f), _yellow = new(0.78f, 0.68f, 0.26f), _cell = new(0.8f, 0.68f, 0.42f);
    }
}
