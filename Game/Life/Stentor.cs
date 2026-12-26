using System;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A trumpet that holds on to debris, pulls food in with the crown around its mouth, and shrinks into a ball when bothered. When
    /// it divides, the back half stays and the front half swims off to settle somewhere else.
    /// </summary>
    public sealed class Stentor : Organism {
        public Stentor(Vector2 anchor, float z, float heading) {
            Position = anchor;
            Z = z;
            Heading = heading;
            Radius = 520f;
            _full = Rng.Range(330f, 460f);
            _body.Girth = 65f;
            _seed = Rng.Next() * 20f;
            _wait = Rng.Range(8f, 40f);
            _tilt = Rng.Range(-18f, 18f);
            _spots = new Vector4[46];
            for (int i = 0; i < _spots.Length; i++) {
                Vector2 d = Rng.Disc();
                _spots[i] = new Vector4(Rng.Range(0.06f, 0.6f), d.X * 0.82f, d.Y * 0.8f, 2f + 9f * MathF.Pow(Rng.Next(), 3f));
            }
            _dust = new Vector4[190];
            for (int i = 0; i < _dust.Length; i++) {
                Vector2 d = Rng.Disc();
                _dust[i] = new Vector4(Rng.Range(0.02f, 0.93f), d.X * 0.92f, d.Y * 0.92f, 0.5f + 1.3f * Rng.Next() * Rng.Next());
            }
            Shape();
        }

        public override string Name => "Stentor coeruleus";
        public override float GoodView => 520f;
        public override float Weight => _swims ? 9f : 300f;
        public override void Outline(Contacts c) => c.Add(_body);
        public override void Touched(World w, in Touch t, float dt) {
            if (_swims && !_lands) base.Touched(w, t, dt);
            // The half that leaves always brushes against it.
            if (_swims || _fission.Going || _ease > 0f) return;
            // It stays attached. A real bump makes it snap shut, though it gets used to them.
            if (_held || _shut > 0.05f || t.By.Weight < 0.9f || t.Depth < 3f || _wait < 0.1f || !Rng.Chance(0.6f, dt)) return;
            _wait = 0f;
        }
        public override Moment Moment(World w) {
            Moment m = base.Moment(w);
            if (m.Interest >= 0.5f) return m;
            if (_fission.Going) return _fission.Moment;
            if (_swims) return new Moment(0.45f, "looking for a place to settle");
            // Just before it snaps shut, and until it reaches out again.
            return !_held && _wait < 5f ? m with { Interest = 0.6f } : _shut > 0.2f ? new Moment(0.4f, null) : m;
        }
        public override Vector2 Center {
            get {
                // The waist is what's worth watching while it divides.
                Vector2 at = _body.Spine[_body.N / 4];
                if (_fission.Going) at = Vector2.Lerp(at, _body.Spine[_body.N * 5 / 9], _fission.Near);
                return World.Home(at);
            }
        }

        public override void Update(World w, float dt) {
            _time += dt;
            _gut.Update(dt);
            Live(w, dt, 700f);
            if (Energy > 1.1f && _shut <= 0f && !_held && !_swims && _loose <= 0f && _fission.Ready && Rng.Chance(1f / 120f, dt) && w.Room<Stentor>(9)) _fission.Start();
            if (_fission.Update(dt)) Part(w);
            _ease = MathF.Max(_ease - dt / 4f, 0f);
            _loose = Math.Clamp(_loose + (_swims && !_lands ? dt / 4f : -dt / 6f), 0f, 1f);
            if (_swims) Swim(w, dt);
            _wait = _swims || _fission.Going ? MathF.Max(_wait, 8f) : _wait - dt;
            if (_wait < 0f) {
                _held = !_held;
                if (_held) w.Say(Cue.Snap, Center, Z);
                _wait = _held ? Rng.Range(1.5f, 4f) : Rng.Range(18f, 50f);
            }
            // It snaps shut in a fraction of a second and takes several to reach out again.
            _shut = _held ? MathF.Min(_shut + dt * 5f, 1f) : MathF.Max(_shut - dt * 0.14f, 0f);
            Shape();
            if (_shut < 0.4f) {
                Vector2 f = _body.Forward[0];
                w.Stir(World.Home(_body.Spine[0] + f * 46f), Z, -f * 95f, 62f);
                _meal += dt;
                if (_meal > 0.5f) {
                    _meal = 0f;
                    Energy = MathF.Min(Energy + 0.014f * w.Plankton.Eat(Mouth, Z, 30f), 1.3f);
                    if (Energy < 1.2f && w.Nearest(Mouth, Z, 42f, 22f, Prey) is { } prey) prey.Captor = this;
                }
            }
        }

        /// <summary>The back half keeps its hold on the debris, and the front half leaves with the old crown.</summary>
        void Part(World w) {
            Energy *= 0.5f;
            Vector3 waist = _body.Place(0.5f, 0f, 0f);
            var at = World.Home(new Vector2(waist.X, waist.Y));
            w.Say(Cue.Divide, at, Z);
            var front = new Stentor(at, Z, Heading) {
                Energy = Energy, _full = _full, _seed = _seed, _tilt = _tilt, _spots = _spots, _dust = _dust, _gut = _gut, _time = _time,
                _fission = new(Fission.Born), _swims = true, _ease = 1f, _cruise = Rng.Range(9f, 16f),
            };
            front._body.Origin = _body.Origin;
            front._body.Take(_body, 0f, 0.5f);
            _body.Origin += _body.Rest * 0.5f;
            _body.Take(_body, 0.5f, 0.5f);
            _gut = new();
            _ease = 1f;
            front.Shape();
            w.Add(front);
        }
        /// <summary>It swims with its crown first. Then it picks a spot, turns its tail toward it, and backs in.</summary>
        void Swim(World w, float dt) {
            _cruise -= dt;
            if (_cruise < 0f && _seat == null) _seat = Genesis.Seat(w, Position);
            float middle = _body.Length * 0.5f, turn = 0.45f * MathF.Sin(_time * 0.23f + _seed * 3f), go = 62f * _loose;
            Vector2 center = Position + Direction * middle;
            if (_seat is { } seat) {
                var outward = new Vector2(MathF.Cos(seat.Heading), MathF.Sin(seat.Heading));
                Vector2 way = World.Delta(center, seat.At + outward * (middle + 70f));
                Z = Microscope.Approach(Z, seat.Z, 0.25f, dt);
                _lands |= way.Length() < 45f;
                if (_lands) {
                    float off = MathHelper.WrapAngle(seat.Heading - Heading);
                    turn = Math.Clamp(off * 1.4f, -0.8f, 0.8f);
                    go = 0f;
                    Vector2 back = World.Delta(Position, seat.At);
                    float left = back.Length();
                    if (MathF.Abs(off) < 0.5f) center += back * MathF.Min(1f, dt * MathF.Min(40f / MathF.Max(left, 1f), 1.6f));
                    if (left < 0.6f && MathF.Abs(off) < 0.05f) {
                        _swims = _lands = false;
                        _seat = null;
                    }
                } else turn = Math.Clamp(Toward(way) * 1.3f, -0.8f, 0.8f);
            } else {
                Vector2 away = w.Avoid(center, Z, 70f);
                if (away != Vector2.Zero) turn = Math.Clamp(Toward(away), -0.7f, 0.7f);
            }
            _speed = Microscope.Approach(_speed, go, 1.2f, dt);
            _spin = Microscope.Approach(_spin, turn, 2f, dt);
            Heading += _spin * dt;
            // It turns around its middle, though its place is at the end of its tail.
            center += Direction * (_speed * dt) + (_lands ? Vector2.Zero : w.Flow(center, Z) * 0.3f * dt);
            Position = center - Direction * middle;
        }

        static bool Prey(Organism o) => o is Chlamydomonas or Euglena or SmallCiliate;
        public override bool Eats(Organism o) => Prey(o);
        public override Vector2 Mouth => World.Home(_body.Spine[0]);
        protected override void Door(Organism prey, out Vector2 at, out Vector2 way) {
            way = _body.Forward[0];
            at = Mouth + way * prey.HalfLength;
        }
        public override void Digest(Organism prey) {
            base.Digest(prey);
            _gut.Add(prey, prey.Bite * 1.3f, 0.26f, Rng.Range(-0.5f, 0.5f), 3.5f);
        }
        protected override void Die(World w) => w.Add(new Remains(this, "Stentor coeruleus, dying", _body, _skin, 0.13f, 0.62f, 1f, Ink.Teal, Ink.Olive, 800));

        void Shape() {
            float shut = _shut * _shut * (3f - 2f * _shut);
            float loose = _loose * _loose * (3f - 2f * _loose), size = _fission.Wide, two = _fission.Amount;
            float length = MathHelper.Lerp(_full * _fission.Long * (1f - 0.3f * loose), 128f * size, shut), narrow = size * Fission.Narrow;
            _body.Rest = _full * _fission.Long;
            float sway = MathF.Sin(_time * 0.21f + _seed) * 0.55f + MathF.Sin(_time * 0.093f + _seed * 2f) * 0.4f;
            sway *= 1f - 0.75f * loose;
            _body.Bend(Position, Heading + sway * 0.35f * (1f - shut), length, sway * (1f - shut), 0.05f * (1f - shut), 1f, _time * 0.4f);
            _body.Anchor(Position);
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i];
                float q = 1f - s;
                float ball = size * 52f * MathF.Pow(MathF.Max(MathF.Sin(MathF.PI * MathF.Min(q * 0.98f + 0.02f, 1f)), 0f), 0.62f) + 2f;
                float open = Horn(s, length, size, loose);
                if (two > 0f) open = MathHelper.Lerp(open, Horn(s < 0.5f ? s * 2f : s * 2f - 1f, length * 0.5f, narrow, 0f), two);
                _body.Width[i] = MathHelper.Lerp(open, ball, shut);
                _body.Depth[i] = Z + _tilt * (q - 0.6f) * (1f - shut);
            }
            _rim = Mouthpiece(size, loose) * MathHelper.Lerp(1f, Fission.Narrow, two);
            _body.Ease(1f, _ease * _ease * (3f - 2f * _ease));
        }
        /// <summary>Half the width at a point along a whole cell: a trumpet, or a pear when it swims.</summary>
        static float Horn(float s, float length, float size, float loose) {
            float q = 1f - s, open = Flare(q, loose) * size;
            // The front end follows the near half of the rim, so the trumpet has no flat edge.
            float lip = MathF.Min(s * length / (Mouthpiece(size, loose) * Rim), 1f);
            return open * MathF.Sqrt(1f - (1f - lip) * (1f - lip));
        }
        static float Flare(float q, float loose) {
            float horn = 5.5f + 24f * q + 38f * MathF.Pow(q, 4.2f) + 9f * Bump(q, 0.55f, 0.2f);
            return loose <= 0f ? horn : MathHelper.Lerp(horn, 3f + 53f * MathF.Pow(MathF.Max(1f - MathF.Pow(1f - q, 2.6f), 0f), 0.8f), loose);
        }
        static float Mouthpiece(float size, float loose) => Flare(1f, loose) * size * 1.02f;

        public override void Draw(Canvas c) {
            float open = 1f - _shut;
            _body.Skin(c, Kind.Ciliate, _skin, 0.13f, 0.62f, 17f, _seed, 1f);
            for (int half = 0; half < _fission.Halves; half++) {
                float fade = _fission.Enter(c, _body, half);
                Fill(c, half, open);
                Fission.Leave(c, _body, fade);
            }
            if (open > 0.25f) Crown(c, 0f, _rim, open);
            if (_fission.Going) Sprout(c);
        }
        /// <summary>What's in the body, for each half while it divides.</summary>
        void Fill(Canvas c, int half, float open) {
            float size = _fission.Wide * MathHelper.Lerp(1f, Fission.Narrow, _fission.Amount);
            _body.Cilia(c, Ink.Teal, 7f, 1.9f, 40f, 7f, 3f, 0.5f, 0.12f, 0.02f + _rim * Rim / (_body.Length * _body.Span), 0.98f);

            // Nucleus, like beads on a string.
            for (int i = 0; i < 13; i++) {
                float s = 0.12f + i * 0.048f;
                Vector3 p = _body.On(c, s, 0.34f * MathF.Sin(i * 0.5f + _seed), 0.35f);
                c.Blob(p, 7.4f * size, 5.8f * size, _body.ForwardAt(s), _bead, 2.1f, 0.2f, 0f, 0.3f, i, 0.6f);
            }
            for (int i = 0; i < _spots.Length; i++) {
                Vector4 g = _spots[i];
                float r = g.W * (0.8f + 0.2f * open) * size;
                Vector3 p = _body.Within(c, g.X, g.Y, g.Z, ref r);
                switch (i % 5) {
                    case 0: c.Bead(p, r, Ink.Dark, 1.2f, 0.55f, 0f, 0.7f, i); break;
                    case 1: c.Bead(p, r, Ink.Olive, 1.4f, 0.8f, 0f, 0.6f, i); break;
                    case 2: c.Bead(p, r, Ink.Brown, 1.2f, 0.7f, 0f, 0.8f, i); break;
                    default:
                        c.Bead(p, r, Ink.Water, -1.7f, 0f);
                        c.Bead(p, r, Ink.Teal, 0.3f, 0.25f, 1f);
                        break;
                }
            }
            if (c.Detail > 1.1f) {
                for (int i = 0; i < _dust.Length; i++) {
                    Vector4 g = _dust[i];
                    if (g.W * c.Detail > 1f) c.Bead(_body.On(c, g.X, g.Y, g.Z), g.W, i % 3 == 0 ? Ink.Dark : Ink.Teal, 0.8f, 0.4f);
                }
            }

            if (half == 0) _gut.Draw(c, _body, 0.55f);

            // The contractile vacuole sits next to the mouth.
            float fill = _time * 0.09f % 1f;
            Vector3 v = _body.On(c, 0.14f, -0.5f, 0.3f);
            c.Bead(v, 17f * size * MathF.Sqrt(fill), Ink.Water, -4f * fill, 0f);
            c.Bead(v, 17f * size * MathF.Sqrt(fill), Ink.Teal, 0.4f, 0.3f, 1f);
        }

        /// <summary>The back half gets its own crown. It starts out as a band of hair on the side of the body, then curls into a ring at the waist.</summary>
        void Sprout(Canvas c) {
            float k = _fission.Split, grown = MathF.Min(k / 0.25f, 1f), curl = Math.Clamp((k - 0.3f) / 0.6f, 0f, 1f);
            curl = curl * curl * (3f - 2f * curl);
            float whole = Mouthpiece(1f, 0f) * Fission.Narrow;
            Crown(c, 0.5f, MathHelper.Lerp(MathF.Min(_body.WidthAt(0.55f), whole), whole, curl), grown, curl);
        }

        /// <param name="s">Where it is along the body.</param>
        /// <param name="curl">0 for a band along the side, 1 for a ring.</param>
        void Crown(Canvas c, float s, float rx, float open, float curl = 1f) {
            Vector2 f = _body.ForwardAt(s), side = _body.SideAt(s);
            float ry = rx * Rim, size = rx / Mouthpiece(1f, 0f), fade = c.Fade;
            Vector3 at = _body.On(c, s + ry / _body.Length, 0f, 0f);
            c.Fade = fade * curl;
            c.Blob(at, rx, ry, side, _skin, 4.5f, 0.32f, 0.25f, 0.3f, 7);
            // The mouth spirals down on one side.
            for (int i = 0; i < 5; i++) {
                float k = i / 5f;
                c.Blob(at + new Vector3(side * rx * (0.62f - k * 0.1f) - f * (ry * 0.1f + k * 26f * size), 4f), (17f - i * 1.8f) * size, (11f - i) * size, f, _skin, -2.2f, 0.45f, 0f, 0f, 0, 0f);
            }
            c.Fade = fade;
            const int steps = 40;
            Vector2 lastRoot = default, lastNormal = default;
            float arc = 0f, lastOpacity = 0f;
            Color color = Ink.Teal.WithAlpha(1f);
            for (int i = 0; i <= steps; i++) {
                float a = i * MathHelper.TwoPi / steps;
                float cos = MathF.Cos(a), sin = MathF.Sin(a);
                Vector2 root = side * (cos * rx) + f * (sin * ry);
                // Hair on the far rim points away and shows less. Lying flat along the rim it would add up to a dark line.
                Vector2 normal = side * (cos * 0.62f) + f * (sin * 0.35f + 0.72f);
                normal.Normalize();
                float opacity = 1.5f + 0.8f * sin;
                if (curl < 1f) {
                    float x = i / (float)steps;
                    Vector3 p = _body.On(c, s - 0.13f + 0.28f * x, 0.2f + 0.3f * MathF.Sin(x * 2.4f), 0.8f) - at;
                    var band = new Vector2(p.X, p.Y);
                    root = Vector2.Lerp(band, root, curl);
                    normal = Vector2.Normalize(Vector2.Lerp(side * 0.9f + f * 0.2f, normal, curl));
                    opacity = MathHelper.Lerp(3.2f * MathF.Min(MathF.Min(x, 1f - x) * 8f, 1f), opacity, curl);
                }
                if (i > 0) {
                    float step = MathHelper.Lerp(Vector2.Distance(root, lastRoot), MathHelper.TwoPi * rx / steps, curl);
                    float p0 = arc * 0.105f - c.Time * 11f, p1 = (arc + step) * 0.105f - c.Time * 11f;
                    float z = at.Z + sin * 8f;
                    Body.Hair(c, color, at, lastRoot, root, lastNormal, normal, z, arc, arc + step, p0, p1, 19f * size * (0.55f + 0.45f * curl) * open, 3.4f, 9f, lastOpacity, opacity, 0.55f);
                    arc += step;
                }
                lastOpacity = opacity;
                lastRoot = root;
                lastNormal = normal;
            }
        }

        /// <summary>The mouth is a circle seen from the side, so it looks this much flatter.</summary>
        const float Rim = 0.36f;

        readonly Body _body = new(140, 1.3f);
        Vector4[] _spots, _dust;
        Gut _gut = new();
        Fission _fission = new();
        float _full, _seed, _tilt;
        float _time, _wait, _shut, _meal, _rim;
        /// <summary>How much of its last pose is left from before it was a cell of its own.</summary>
        float _ease;
        /// <summary>From 0, a trumpet, to 1, the pear it turns into to swim.</summary>
        float _loose;
        float _cruise, _speed, _spin;
        (Vector2 At, float Z, float Heading)? _seat;
        bool _held, _swims, _lands;
        static readonly Ink _skin = new(0.30f, 0.60f, 0.55f), _bead = new(0.7f, 0.85f, 0.7f);
    }

    /// <summary>Bells on springs. Each stalk coils up in an instant, then slowly straightens.</summary>
    public sealed class Vorticella : Organism {
        public Vorticella(Vector2 anchor, float z, float heading) {
            Position = anchor;
            Z = z;
            Heading = heading;
            Radius = 230f;
            int n = 4 + Rng.Int(4);
            for (int i = 0; i < n; i++) Sprout(heading + (i - (n - 1) * 0.5f) * 0.34f + Rng.Range(-0.1f, 0.1f), 1f);
        }
        void Sprout(float angle, float grown) {
                _bells.Add(new Bell {
                    Angle = angle,
                    Grown = grown,
                    Length = Rng.Range(85f, 165f),
                    Size = Rng.Range(0.85f, 1.15f),
                    Z = Rng.Range(-13f, 13f),
                    Wait = Rng.Range(2f, 14f),
                    Seed = Rng.Next() * 20f,
                });
        }

        public override string Name => "Vorticella";
        public override float GoodView => 300f;
        public override float Weight => 300f;
        public override void Outline(Contacts c) {
            for (int i = 0; i < _bells.Count; i++) {
                Body b = _bells[i].Body;
                c.Add(b.Spine[b.N / 3], b.Width[b.N / 4], Z + _bells[i].Z, b.Width[b.N / 4], (float)i / _bells.Count);
            }
        }
        public override void Touched(World w, in Touch t, float dt) {
            // The bell that got touched is gone before anything else can happen.
            Bell b = _bells[Math.Clamp((int)MathF.Round(t.At * _bells.Count), 0, _bells.Count - 1)];
            if (!b.Held && b.Shut < 0.1f && t.Depth > 1.5f) b.Wait = 0f;
        }
        public override Vector2 Center => World.Home(Position + Direction * 95f);

        const int Links = 72;

        sealed class Bell {
            public float Angle, Length, Size, Z, Wait, Seed, Shut, Grown;
            public bool Held;
            public readonly Body Body = new(38);
            public readonly Vector2[] Stalk = new Vector2[Links];
        }

        public override void Update(World w, float dt) {
            _time += dt;
            Energy = Math.Clamp(Energy - dt * _bells.Count / 1500f, 0f, 1.2f);
            _meal -= dt;
            if (_meal < 0f) {
                _meal = 0.5f;
                foreach (Bell b in _bells) if (b.Shut < 0.3f) Energy += 0.006f * w.Plankton.Eat(World.Home(b.Body.Spine[0]), Z + b.Z, 15f);
                if (Energy > 1f && _bells.Count < 10 && Rng.Next() < 0.02f) {
                    Energy -= 0.35f;
                    Sprout(Heading + Rng.Range(-1.5f, 1.5f), 0.15f);
                } else if (Energy < 0.05f && _bells.Count > 2 && !w.InView(Center, 260f)) {
                    // A hungry one lets go of its stalk and leaves.
                    _bells.RemoveAt(Rng.Int(_bells.Count));
                    Energy += 0.3f;
                }
            }
            foreach (Bell b in _bells) {
                b.Grown = MathF.Min(b.Grown + dt / 70f, 1f);
                b.Wait -= dt;
                if (b.Wait < 0f) {
                    b.Held = !b.Held;
                    if (b.Held) w.Say(Cue.Twitch, World.Home(b.Body.Spine[0]), Z + b.Z);
                    b.Wait = b.Held ? Rng.Range(0.3f, 0.9f) : Rng.Range(6f, 22f);
                    // One twitch often sets its neighbors off.
                    if (b.Held) foreach (Bell o in _bells) if (o != b && !o.Held && Rng.Next() < 0.35f) o.Wait = MathF.Min(o.Wait, Rng.Range(0.05f, 0.3f));
                }
                b.Shut = b.Held ? MathF.Min(b.Shut + dt * 14f, 1f) : MathF.Max(b.Shut - dt * 0.4f, 0f);
                Shape(b);
                if (b.Shut < 0.3f) {
                    Vector2 f = b.Body.Forward[0];
                    w.Stir(World.Home(b.Body.Spine[0] + f * 16f), Z + b.Z, -f * 55f, 24f);
                }
            }
        }

        void Shape(Bell b) {
            float shut = b.Shut * b.Shut * (3f - 2f * b.Shut);
            float sway = MathF.Sin(_time * 0.37f + b.Seed) * 0.16f + MathF.Sin(_time * 0.17f + b.Seed * 3f) * 0.12f;
            float reach = b.Length * (0.25f + 0.75f * b.Grown) * (1f - 0.72f * shut);
            float coil = 0.12f + 6.7f * shut;
            float angle = b.Angle + sway;
            Vector2 p = Position;
            Vector2 dir = default;
            for (int i = 0; i < b.Stalk.Length; i++) {
                float k = i / (b.Stalk.Length - 1f);
                float a = angle + sway * 1.4f * (k - 0.5f);
                dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
                if (i > 0) p += dir * reach / (b.Stalk.Length - 1f);
                b.Stalk[i] = p + new Vector2(-dir.Y, dir.X) * (MathF.Sin(k * 50f) * coil * MathF.Sin(MathF.PI * k));
            }
            Form(b.Body, p, angle + sway * 0.7f, Z + b.Z, b.Size * (0.35f + 0.65f * b.Grown), b.Size, shut, sway * 0.5f);
        }
        /// <summary>Puts a bell on the end of a stalk.</summary>
        /// <param name="full">Its size once it's grown.</param>
        internal static void Form(Body body, Vector2 p, float angle, float z, float size, float full, float shut, float bend) {
            float length = 46f * size * (1f - 0.22f * shut);
            var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            body.Rest = 46f * full;
            body.Girth = 18.6f * full;
            body.Bend(p + dir * length * 0.5f, angle, length, bend);
            body.Anchor(p);
            for (int i = 0; i < body.N; i++) {
                float s = body.At[i];
                float bell = 18.6f - 4.6f * Bump(s, 0.17f, 0.08f);
                bell = MathHelper.Lerp(bell, 1.8f, MathF.Pow(Math.Clamp((s - 0.38f) / 0.62f, 0f, 1f), 1.9f));
                float ball = 18.5f * MathF.Pow(MathF.Max(MathF.Sin(MathF.PI * MathF.Min(s * 0.94f + 0.03f, 1f)), 0f), 0.6f) + 1f;
                body.Width[i] = MathHelper.Lerp(bell, ball, shut) * size;
                body.Depth[i] = z;
            }
        }

        public override void Draw(Canvas c) {
            Span<Vector3> stalk = stackalloc Vector3[Links];
            Span<Vector3> core = stackalloc Vector3[Links];
            foreach (Bell b in _bells) {
                Vector3 origin = c.At(b.Stalk[0], Z + b.Z);
                for (int i = 0; i < stalk.Length; i++) {
                    Vector2 d = b.Stalk[i] - b.Stalk[0];
                    stalk[i] = origin + new Vector3(d, 0f);
                    Vector2 along = b.Stalk[Math.Min(i + 1, Links - 1)] - b.Stalk[Math.Max(i - 1, 0)];
                    along = along.LengthSquared() > 1e-6f ? Vector2.Normalize(along) : Vector2.UnitX;
                    core[i] = stalk[i] + new Vector3(-along.Y, along.X, 0f) * (MathF.Sin(i * 0.55f) * 1.1f);
                }
                c.Thread(stalk, 2.5f, 2.5f, Ink.Cytoplasm, 0.3f, 0.2f);
                c.Thread(core, 0.75f, 0.75f, Ink.Cytoplasm, 1.2f, 0.9f);

                Paint(c, b.Body, b.Size, b.Grown, b.Shut, b.Seed, _time);
            }
        }
        internal static void Paint(Canvas c, Body body, float size, float grown, float shut, float seed, float time) {
            float open = 1f - shut;
            body.Skin(c, Kind.Ciliate, _skin, 0.24f, 0.42f, 6f, seed, 0.12f);
            // Horseshoe nucleus.
            for (int i = 0; i < 9; i++) {
                float a = (i / 8f - 0.5f) * 3.9f;
                c.Bead(body.On(c, 0.42f + 0.15f * MathF.Cos(a), 0.55f * MathF.Sin(a), 0.3f), 3.3f * size, _nucleus, 0.85f, 0.2f, 0f, 0.3f, i);
            }
            for (int i = 0; i < 7; i++) {
                float h = Rng.Hash(i * 31 + (int)(seed * 100f)), g = Rng.Hash(i * 57 + 5);
                float turn = time * 0.12f + h * 6.28f;
                c.Bead(body.On(c, 0.4f + 0.2f * MathF.Cos(turn), 0.5f * MathF.Sin(turn) * (0.4f + g), g - 0.5f), (1.6f + 2.4f * g) * size, i % 3 == 0 ? Ink.Olive : i % 3 == 1 ? Ink.Rust : Ink.Cytoplasm, 1.1f, 0.6f, 0f, 0.6f, i);
            }
            float fill = (time * 0.13f + seed) % 1f;
            c.Bead(body.On(c, 0.24f, 0.32f, 0.4f), 5.2f * size * MathF.Sqrt(fill), Ink.Water, -1.9f * fill, 0f);
            c.Bead(body.On(c, 0.24f, 0.32f, 0.4f), 5.2f * size * MathF.Sqrt(fill), Ink.Cytoplasm, 0.2f, 0.2f, 1f);
            if (open > 0.3f) Crown(c, body, open, size * grown);
        }

        static void Crown(Canvas c, Body body, float open, float size) {
            Vector2 f = body.Forward[0], side = body.Side[0];
            Vector3 at = c.At(body.Spine[0], body.Depth[0]);
            float rx = body.Width[0], ry = rx * 0.3f;
            c.Blob(at, rx, ry, side, _skin, 1.6f, 0.4f, 0.6f);
            c.Blob(at + new Vector3(f * 3.2f * open, 0f), rx * 0.74f, ry * 1.15f, side, _skin, 1.6f, 0.25f, 0.2f);
            const int steps = 26;
            Vector2 lastRoot = default, lastNormal = default;
            float arc = 0f;
            Color color = Ink.Cytoplasm.WithAlpha(1f);
            for (int i = 0; i <= steps; i++) {
                float a = i * MathHelper.TwoPi / steps;
                Vector2 root = side * (MathF.Cos(a) * rx * 0.86f) + f * (MathF.Sin(a) * ry + 2f);
                Vector2 normal = Vector2.Normalize(side * MathF.Cos(a) * 0.9f + f * (MathF.Sin(a) * 0.4f + 0.6f));
                if (i > 0) {
                    float step = MathHelper.TwoPi * rx * 0.86f / steps;
                    float p0 = arc * 0.24f - c.Time * 15f, p1 = (arc + step) * 0.24f - c.Time * 15f;
                    Body.Hair(c, color, at, lastRoot, root, lastNormal, normal, at.Z + MathF.Sin(a) * 4f, arc, arc + step, p0, p1, 13f * open * size, 1.3f, 5f, 1.4f, 1.4f, 0.17f);
                    arc += step;
                }
                lastRoot = root;
                lastNormal = normal;
            }
        }

        readonly System.Collections.Generic.List<Bell> _bells = [];
        float _time, _meal;
        static readonly Ink _skin = new(0.7f, 0.7f, 0.63f), _nucleus = new(0.6f, 0.6f, 0.56f);
    }
}
