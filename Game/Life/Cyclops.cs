using System;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A copepod with one red eye. The females carry their eggs in two sacs. What hatches is a nauplius, a round larva that rows with
    /// three pairs of legs, until it molts into the shape of its parents.
    /// </summary>
    public sealed class Cyclops : Organism {
        /// <param name="grown">1 for an adult, and less than 0.5 for a nauplius.</param>
        public Cyclops(Vector2 position, float z, float grown = 1f, bool? eggs = null) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _size = Rng.Range(400f, 460f);
            _seed = Rng.Next() * 20f;
            _hash = Rng.Int(1000);
            _grown = grown;
            _change = grown < Molts ? 0f : 1f;
            _female = eggs ?? Rng.Next() < 0.6f;
            _brood = grown < 1f ? 0f : Rng.Range(0.3f, 0.8f);
            _deep = Rng.Angle();
            _wait = Rng.Range(0.2f, 2f);
            _body.Flatness = 0.4f;
            Shape();
        }

        const float Molts = 0.5f;
        const int Clutch = 14;

        public bool Larva => _change < 0.5f;
        public override string Name => Larva ? "Nauplius" : "Cyclops";
        float Length => MathHelper.Lerp(MathHelper.Lerp(68f, 118f, MathF.Min(_grown / Molts, 1f)), MathHelper.Lerp(200f, _size, Math.Clamp((_grown - Molts) / (1f - Molts), 0f, 1f)), Ease(_change)) * (1f - 0.24f * Folded);
        /// <summary>From 0 to 1, while a Hydra swallows it. Everything that sticks out folds against the body.</summary>
        float Folded => Ease(Math.Clamp((Caught - 9f) / 5f, 0f, 1f));
        float Wide => Length * MathHelper.Lerp(0.42f, 0.15f, Ease(_change));
        bool Laden => _female && _grown >= 1f && _brood > 0f;
        public override float GoodView => Larva ? 190f : Length * 1.45f;
        public override float Weight => Larva ? 3f : 45f * _grown;
        public override float Girth => Wide;
        public override float Meat => Larva ? 0.35f : 0.75f;
        public override Ink Tint => Ink.Golden;
        public override float Bite => Larva ? 12f : 14f;
        public override void Outline(Contacts c) => c.Add(_body);
        public override Vector2 Mouth => World.Home(To2(_body.Map(0.12f, 0f, 0f)));
        public override Moment Moment(World w) =>
            _hatched > 0 ? new Moment(0.95f, "hatching") : _change is > 0f and < 1f ? new Moment(0.9f, "molting") : default;

        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            if (t.Depth > 2f && t.By.Weight >= 1f && _stroke >= 1f) {
                _wait = MathF.Min(_wait, 0.03f);
                _left = Math.Max(_left, 2);
            }
        }

        static bool Prey(Organism o) => o is Chlamydomonas or SmallCiliate or Cyclops { Larva: true };
        public override bool Eats(Organism o) => !Larva && Prey(o);
        public override float Grip => 0.5f;
        protected override void Door(Organism prey, out Vector2 at, out Vector2 way) {
            way = _body.ForwardAt(0.05f);
            at = Mouth + way * (prey.HalfLength + Wide * 0.4f);
        }
        public override void Digest(Organism prey) {
            base.Digest(prey);
            _gut.Add(prey, MathF.Min(prey.Bite, 13f), 0f, 0f, 2.5f);
        }

        public override void Update(World w, float dt) {
            _time += dt;
            _gut.Update(dt);
            Swim(w, dt);

            _hunger += dt;
            if (_hunger > 0.4f) {
                _hunger = 0f;
                Vector2 mouth = Mouth;
                Energy = MathF.Min(Energy + (Larva ? 0.02f : 0.013f) * w.Plankton.Eat(mouth, Z, Larva ? 24f : 40f), 1.2f);
                if (!Larva && Energy < 0.6f && w.Nearest(mouth, Z, 60f, 26f, o => o != this && Prey(o)) is { } prey) prey.Captor = this;
            }

            // The larva waits for the right size, then everything changes at once.
            _grown = MathF.Min(_grown + dt / 420f, 1f);
            if (_grown >= Molts && _change < 1f) {
                if (_change == 0f) w.Say(Cue.Twitch, Position, Z, 0.8f);
                _change = MathF.Min(_change + dt / 5f, 1f);
            }
            Brood(w, dt);
            // Most of them never make it.
            if (Larva && !w.InView(Position, 200f) && Rng.Chance(0.03f, dt) && w.Count<Cyclops>(o => o.Larva) > 5) Gone = true;
            Live(w, dt, Larva ? 300f : 380f);
            Shape();
        }

        /// <summary>It's always a quick stroke, then a stop. Water is thick at this size.</summary>
        void Swim(World w, float dt) {
            float beat = Larva ? 0.16f : 0.42f;
            _wait -= dt;
            if (_stroke < 1f) _stroke = MathF.Min(_stroke + dt / beat, 1f);
            else if (_wait < 0f) {
                if (_left <= 0) {
                    _left = Larva ? 3 + Rng.Int(9) : 1 + Rng.Int(5);
                    _wait = Larva ? Rng.Range(0.6f, 3.2f) : Rng.Range(1.2f, 5f);
                    _aim = Rng.Bell() * (Larva ? 2.4f : 1.3f);
                } else {
                    _left--;
                    _stroke = 0f;
                    _wait = Larva ? 0f : Rng.Range(0.02f, 0.35f);
                    _force = Rng.Range(0.7f, 1.1f);
                    if (!Larva) w.Say(Cue.Jump, Position, Z, 0.7f);
                }
            }
            Vector2 away = w.Avoid(Position, Z, Length * 0.45f);
            if (away != Vector2.Zero) _aim = Math.Clamp(Toward(away), -1f, 1f) * 1.8f;
            bool push = _stroke is > 0.02f and < 0.42f;
            if (push) _speed += Direction * (_force * (Larva ? 4200f : 6200f) * dt);
            _spin = Microscope.Approach(_spin, push ? _aim * 2.4f : _aim * 0.1f, 7f, dt);
            Heading += _spin * dt;
            _speed *= MathF.Exp((Larva ? -14f : -7f) * dt);
            Position += (_speed + new Vector2(0.1f, 1f) * (Larva ? 2f : 6f) + w.Flow(Position, Z) * 0.3f) * dt;
            _deep += dt * 0.09f;
            Z = Microscope.Approach(Z, MathF.Sin(_deep + _seed) * (Larva ? 14f : 8f), 0.3f, dt);
            if (push) w.Stir(Position, Z, _speed * 0.7f, Wide);
            _tuck = Microscope.Approach(_tuck, _stroke < 0.6f ? 1f : 0f, _stroke < 0.6f ? 26f : 5f, dt);
        }

        void Brood(World w, float dt) {
            if (!_female || _grown < 1f) return;
            if (_hatched > 0) {
                // They come out one after the other, from both sacs.
                _pop -= dt;
                if (_pop > 0f) return;
                _pop = Rng.Range(0.12f, 0.5f);
                bool seen = w.InView(Position, 200f);
                int i = _hatched - 1, side = i % 2 * 2 - 1;
                if ((seen || i % 7 == 0) && w.Count<Cyclops>(o => o.Larva) < 30) {
                    Vector2 at = Egg(i / 2, side, out float z);
                    w.Add(new Cyclops(World.Home(at), Z + z, 0.02f) { Energy = 0.8f, Heading = Rng.Angle() });
                    if (i % 4 == 0) w.Say(Cue.Divide, Position, Z);
                }
                if (++_hatched <= Clutch * 2) return;
                _hatched = 0;
                _brood = -0.5f;
                return;
            }
            if (_brood < 1f && Energy > 0.45f) _brood += dt / 210f;
            if (_brood < 1f) return;
            _hatched = 1;
            Energy = MathF.Max(Energy - 0.1f, 0.2f);
        }

        /// <summary>It fights for a few seconds, until it can't anymore.</summary>
        public override void Carried() {
            _time += 0.016f;
            _stroke = Caught < 6f ? Caught * 2.6f % 1f : 1f;
            _tuck = MathHelper.Lerp(0.5f - 0.5f * MathF.Cos(_stroke * MathHelper.TwoPi), 1f, Math.Clamp((Caught - 9f) / 4f, 0f, 1f));
            Shape();
        }
        protected override void Die(World w) => w.Add(new Remains(this, $"{Name}, dying", _body, _shell, 0.04f, 0.3f, 0.3f, Ink.Golden, Ink.Olive, Larva ? 120 : 480));

        static float Ease(float k) => k * k * (3f - 2f * k);

        void Shape() {
            float length = Length, change = Ease(_change);
            Radius = length * 0.9f;
            _body.Rest = length;
            _body.Girth = Wide;
            _body.Bend(Position, Heading, length, change * (0.1f * MathF.Sin(_time * 0.7f + _seed) + 0.05f * _spin));
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i];
                // The larva is an egg with a blunt end.
                float a = s < 0.4f ? (0.4f - s) / 0.4f : (s - 0.4f) / 0.6f;
                float egg = MathF.Pow(MathF.Max(1f - MathF.Pow(a, s < 0.4f ? 2.1f : 2.3f), 0f), s < 0.4f ? 0.5f : 0.58f);
                _body.Width[i] = MathF.Max(length * MathHelper.Lerp(0.42f * egg, 0.15f * Torso(s), change), 0.1f);
                _body.Depth[i] = Z;
            }
        }
        /// <summary>A wide front with a few overlapping rings, then a thin tail made of rings.</summary>
        static float Torso(float s) {
            float front = MathF.Min(s / 0.24f, 1f);
            float w = MathF.Sqrt(front * (2f - front));
            if (s > 0.24f) w *= 1f - 0.52f * MathF.Pow(Math.Clamp((s - 0.24f) / 0.36f, 0f, 1f), 1.6f);
            float tail = 0.33f - 0.12f * Math.Clamp((s - 0.62f) / 0.36f, 0f, 1f);
            if (s > 0.62f) tail += 0.09f * MathF.Exp(-MathF.Pow((s - 0.665f) / 0.03f, 2f));
            w = MathHelper.Lerp(w, tail, Math.Clamp((s - 0.59f) / 0.03f, 0f, 1f));
            for (int i = 0; i < _rings.Length; i++) {
                float d = (s - _rings[i]) / 0.012f;
                w -= (i < 4 ? 0.07f : 0.035f) * MathF.Exp(-d * d);
            }
            return w * MathF.Sqrt(Math.Clamp((1f - s) / 0.02f, 0f, 1f));
        }
        static readonly float[] _rings = [0.36f, 0.45f, 0.525f, 0.59f, 0.72f, 0.79f, 0.86f, 0.925f];

        public override void Draw(Canvas c) {
            float adult = Ease(Math.Clamp(_change * 2f - 1f, 0f, 1f)), larva = 1f - Ease(Math.Clamp(_change * 2f, 0f, 1f));
            if (adult > 0f) {
                Under(c, adult * (1f - 0.65f * Folded));
                if (Laden) Sacs(c);
            }
            if (larva > 0f) for (int side = -1; side <= 1; side += 2) Oars(c, side, larva);
            _body.Skin(c, Kind.Ciliate, _shell, 0.05f, 0.34f, Larva ? 8f : 18f, _seed, 0.1f);
            if (adult > 0f) Inside(c);
            if (larva > 0f) Larval(c);
            if (adult > 0f) for (int side = -1; side <= 1; side += 2) Antenna(c, side, adult * (1f - 0.6f * Folded));
        }

        /// <summary>What's inside of the larva: clear tissue, a red eye, an orange drop of oil, and a golden gut.</summary>
        void Larval(Canvas c) {
            float u = Length / 80f;
            for (int i = 0; i < 64; i++) {
                float h = Rng.Hash(i * 13 + _hash), g = Rng.Hash(i * 29 + _hash + 5), k = Rng.Hash(i * 7 + _hash + 9);
                float r = (1.3f + 4.4f * k * k) * u;
                c.Bead(_body.Within(c, 0.07f + 0.84f * h, (g * 2f - 1f) * 0.9f, k - 0.5f, ref r), r, i % 9 == 0 ? Ink.Golden : _flesh, 1.9f, 0.13f, i % 2 == 0 ? 0.3f : 0f, 0.6f, i);
            }
            // The muscles that pull on the legs.
            Span<Vector3> line = stackalloc Vector3[5];
            for (int side = -1; side <= 1; side += 2)
                for (int m = 0; m < 3; m++) {
                    for (int i = 0; i < line.Length; i++) {
                        float k = i / (line.Length - 1f);
                        line[i] = _body.On(c, MathHelper.Lerp(0.6f + 0.07f * m, 0.2f + 0.09f * m, k), side * MathHelper.Lerp(0.3f, 0.78f, k * k), 0.25f);
                    }
                    c.Thread(line, 2.2f * u, 1.2f * u, _flesh, 0.5f, 0.12f);
                }
            // Two thorns at the end.
            Span<Vector3> thorn = stackalloc Vector3[3];
            for (int side = -1; side <= 1; side += 2) {
                Vector2 back = -_body.ForwardAt(0.95f), wide = _body.SideAt(0.95f) * side;
                for (int i = 0; i < thorn.Length; i++) thorn[i] = _body.On(c, 0.965f, 0.55f * side, 0f) + new Vector3((back + wide * (0.12f - 0.1f * i)) * (i * 6.5f * u), 0f);
                c.Thread(thorn, 1.3f * u, 0.3f * u, _shell, 0.6f, 0.7f);
            }
            float squeeze = MathF.Sin(_time * 1.9f);
            for (int i = 0; i < 9; i++) {
                float k = i / 8f, h = Rng.Hash(i * 17 + _hash);
                float s = i < 6 ? 0.45f + 0.24f * i / 5f : 0.83f + 0.025f * (i - 6);
                float r = (i < 6 ? 3.2f + 2.4f * h : 3.4f + 1.6f * h) * u * (1f + 0.07f * MathF.Sin(squeeze + i));
                c.Bead(_body.Within(c, s + 0.012f * squeeze * (i < 6 ? 1f : 0f), (h - 0.5f) * 0.18f, 0f, ref r), r, i % 3 == 1 ? Ink.Olive : Ink.Golden, 1.1f, 0.62f, 0f, 0.85f, i + _hash % 7, 0.6f);
            }
            c.Bead(_body.On(c, 0.36f, 0.02f, 0.2f), 2.9f * u, _oil, 1.8f, 1.2f);
            for (int side = -1; side <= 1; side += 2) c.Blob(_body.On(c, 0.135f, side * 0.07f, 0.2f), 3.4f * u, 2.1f * u, _body.ForwardAt(0.13f), Ink.Red, 0.9f, 1.9f, 0f, 0.4f, 3, 0.8f);
        }

        /// <summary>Three legs on each side. They row together, and the hair opens on the way back.</summary>
        void Oars(Canvas c, float side, float shown) {
            float u = Length / 80f * shown;
            Span<Vector3> leg = stackalloc Vector3[5];
            for (int i = 0; i < 3; i++) {
                float s = i == 0 ? 0.15f : i == 1 ? 0.25f : 0.41f;
                float k = Math.Clamp(_stroke * 1.25f - 0.09f * (2 - i), 0f, 1f);
                float down = k < 0.4f ? k / 0.4f : 1f - (k - 0.4f) / 0.6f;
                float rest = (i == 0 ? 0.75f : i == 1 ? 0.28f : -0.35f) + 0.05f * MathF.Sin(_time * (2.3f + i) + side + _seed);
                float swing = rest - (i == 0 ? 0.95f : 1.15f) * Ease(down);
                float reach = (i == 0 ? 27f : i == 1 ? 25f : 17f) * u;
                Vector2 f = _body.ForwardAt(s), across = _body.SideAt(s) * side;
                Vector3 root = _body.On(c, s, 0.86f * side, -0.2f);
                Vector2 tip = Limb(c, leg, root, f, across, swing, 0.3f * down, reach, 6.5f * u, 3.4f * u);
                float open = 0.35f + 0.55f * (k < 0.4f ? 1f : 0.3f);
                Bristles(c, leg[^1], tip, i == 2 ? 3 : 4, open, (i == 2 ? 21f : 34f) * u, u);
                if (i == 0) continue;
                // The two in the back split in two.
                Vector3 fork = leg[2];
                Vector2 twig = Limb(c, leg, fork, f, across, swing - 0.65f, 0.2f * down, reach * 0.6f, 4f * u, 2.4f * u);
                Bristles(c, leg[^1], twig, 3, open, (i == 2 ? 16f : 25f) * u, u);
            }
        }
        /// <summary>One bent limb. Returns which way it ends.</summary>
        static Vector2 Limb(Canvas c, Span<Vector3> p, Vector3 root, Vector2 f, Vector2 across, float angle, float bend, float reach, float wide, float tip) {
            Vector2 way = across;
            p[0] = root;
            for (int i = 1; i < p.Length; i++) {
                float a = angle - bend * i / (p.Length - 1f);
                way = across * MathF.Cos(a) + f * MathF.Sin(a);
                p[i] = p[i - 1] + new Vector3(way * (reach / (p.Length - 1f)), 0f);
            }
            c.Thread(p, wide, tip, _shell, 0.36f, 0.5f, 0.2f, reach * 0.34f, true);
            return way;
        }
        static void Bristles(Canvas c, Vector3 at, Vector2 way, int count, float open, float reach, float u) {
            Span<Vector3> hair = stackalloc Vector3[4];
            var side = new Vector2(-way.Y, way.X);
            for (int i = 0; i < count; i++) {
                float a = count == 1 ? 0f : (i / (count - 1f) * 2f - 1f) * open;
                for (int k = 0; k < hair.Length; k++) {
                    float t = k / (hair.Length - 1f), b = a * (0.7f + 0.5f * t);
                    hair[k] = at + new Vector3(side * ((i - (count - 1) * 0.5f) * 0.75f * u) + (way * MathF.Cos(b) + side * MathF.Sin(b)) * (reach * t * (1f - 0.2f * MathF.Abs(a))), 0f);
                }
                c.Thread(hair, 0.8f * u, 0.2f * u, Ink.Cytoplasm, 0.9f, 0.6f);
            }
        }

        /// <summary>The legs, the tail, and everything else that's below the body.</summary>
        void Under(Canvas c, float shown) {
            float u = Length / 440f;
            Span<Vector3> leg = stackalloc Vector3[5];
            for (int side = -1; side <= 1; side += 2) {
                for (int i = 0; i < 4; i++) {
                    float s = 0.36f + 0.062f * i, k = Math.Clamp(_stroke * 1.35f - 0.09f * (3 - i), 0f, 1f);
                    float down = Ease(k < 0.45f ? k / 0.45f : 1f - (k - 0.45f) / 0.55f);
                    Vector2 f = _body.ForwardAt(s), across = _body.SideAt(s) * side;
                    // They rest against the belly, and open like oars.
                    float angle = MathHelper.Lerp(-1.32f, -0.55f - 0.1f * i, down) + 0.04f * MathF.Sin(_time * 5f + i);
                    Vector2 tip = Limb(c, leg, _body.On(c, s, 0.5f * side, -0.6f), f, across, angle, 0.35f, 62f * u * shown, 10f * u, 5f * u);
                    Bristles(c, leg[^1], tip, 4, 0.2f + 0.3f * down, 34f * u * shown, 1.2f * u);
                }
                // The tail ends in a fork, and each half has four long feathers.
                Vector2 back = -_body.Forward[_body.N - 1], wide = _body.SideAt(0.97f) * side;
                Vector3 at = _body.On(c, 0.975f, 0.5f * side, 0f);
                float fan = 0.1f + 0.06f * MathF.Sin(_time * 1.3f) - 0.06f * _tuck;
                for (int i = 0; i < leg.Length; i++) leg[i] = at + new Vector3((back + wide * fan) * (i * 8.5f * u * shown), 0f);
                c.Thread(leg, 6f * u, 4.5f * u, _shell, 0.36f, 0.7f, 0.2f, 1e6f, true);
                Vector3 end = leg[^1];
                for (int i = 0; i < 4; i++) {
                    float lean = fan + (i - 1f) * (0.17f - 0.09f * _tuck), reach = (i == 1 ? 118f : i == 2 ? 92f : 46f) * u * shown;
                    for (int j = 0; j < leg.Length; j++) {
                        float t = j / (leg.Length - 1f), a = lean * (1f + 0.35f * t);
                        leg[j] = end + new Vector3(wide * ((i - 1.5f) * 1.7f * u) + (back * MathF.Cos(a) + wide * MathF.Sin(a)) * (reach * t), 0f);
                    }
                    c.Thread(leg, 2f * u, 0.4f * u, Ink.Cytoplasm, 1.1f, 0.9f);
                    if (c.Detail < 1.6f || i == 0) continue;
                    // Fine hair on both sides of each feather.
                    Span<Vector3> hair = stackalloc Vector3[2];
                    for (int j = 2; j < 13; j++) {
                        float t = j / 13f, a = lean * (1f + 0.35f * t);
                        Vector2 along = back * MathF.Cos(a) + wide * MathF.Sin(a);
                        hair[0] = end + new Vector3(wide * ((i - 1.5f) * 1.7f * u) + along * (reach * t), 0f);
                        for (int q = -1; q <= 1; q += 2) {
                            hair[1] = hair[0] + new Vector3((along + new Vector2(-along.Y, along.X) * (0.55f * q)) * (12f * u), 0f);
                            c.Thread(hair, 0.5f * u, 0.2f * u, Ink.Cytoplasm, 0.8f, 0.7f);
                        }
                    }
                }
            }
        }

        void Inside(Canvas c) {
            float u = Length / 440f;
            for (int i = 0; i < 9; i++) {
                float k = i / 8f, s = 0.1f + 0.46f * k;
                c.Blob(_body.On(c, s, 0f, -0.2f), 32f * u, _body.WidthAt(s) * 0.72f, _body.ForwardAt(s), i % 3 == 1 ? Ink.Golden : _flesh, 2.6f, 0.7f, 0f, 0.8f, i + _hash % 9, 0.2f);
            }
            // The plates overlap a little.
            Span<Vector3> ring = stackalloc Vector3[7];
            for (int n = 0; n < _rings.Length; n++) {
                for (int i = 0; i < ring.Length; i++) {
                    float t = i / 3f - 1f;
                    ring[i] = _body.On(c, _rings[n] + (n < 4 ? 0.016f : 0.005f) * (1f - t * t), t * 0.97f, 0.4f);
                }
                c.Thread(ring, (n < 4 ? 2.2f : 1.7f) * u, (n < 4 ? 2.2f : 1.7f) * u, _shell, 0.9f, 0.75f);
            }
            if (_female && _grown >= 1f) {
                // The next eggs grow along both sides of the gut.
                for (int i = 0; i < 22; i++) {
                    float side = i % 2 * 2 - 1, k = (i / 2) / 10f, h = Rng.Hash(i + _hash);
                    c.Bead(_body.On(c, 0.17f + 0.37f * k, side * (0.42f + 0.16f * h), 0.1f), (7f + 4f * h) * u, _egg, 1.4f, 0.8f, 0f, 0.6f, i);
                }
            }
            float wave = _time * 1.6f;
            for (int i = 0; i < 19; i++) {
                float k = i / 18f, h = Rng.Hash(i * 3 + _hash);
                float r = (k < 0.6f ? 13f : 6.5f) * (1f + 0.12f * MathF.Sin(i * 0.8f - wave)) * u;
                c.Blob(_body.On(c, Down(k).X, 0.06f * MathF.Sin(i * 0.9f - wave * 0.5f), 0f), r * 1.35f, r, _body.ForwardAt(Down(k).X), h < 0.4f ? Ink.Olive : h < 0.75f ? Ink.Golden : Ink.Brown, 0.9f, 0.6f * (0.5f + 0.5f * MathF.Min(Energy, 1f)), 0f, 0.85f, i, 0.5f);
            }
            _gut.Draw(c, _body, _down, 1f);
            for (int i = 0; i < 24; i++) {
                float h = Rng.Hash(i * 5 + _hash + 3), g = Rng.Hash(i * 11 + _hash), k = Rng.Hash(i * 23 + _hash);
                float r = (1.6f + 5.5f * k * k) * u;
                if (r * c.Detail > 1f) c.Bead(_body.Within(c, 0.1f + 0.46f * h, (g * 2f - 1f) * 0.75f, 0.3f, ref r), r, i % 3 == 0 ? _oil : Ink.Golden, 1.7f, 0.7f);
            }
            for (int side = -1; side <= 1; side += 2) c.Blob(_body.On(c, 0.052f, side * 0.13f, 0.4f), 7.5f * u, 5.4f * u, _body.ForwardAt(0.05f), Ink.Red, 1.2f, 2f, 0f, 0.35f, 5, 0.85f);
            c.Bead(_body.On(c, 0.05f, 0f, 0.4f), 4f * u, Ink.Dark, 0.6f, 1.2f);
        }
        static Vector2 Down(float k) => new(0.09f + 0.85f * k, 0f);
        static readonly Func<float, Vector2> _down = Down;

        /// <summary>The long pair is spread out like the wings of a glider. It's thrown back against the body during a jump.</summary>
        void Antenna(Canvas c, float side, float shown) {
            float u = Length / 440f * shown;
            Vector2 f = _body.ForwardAt(0.05f), across = _body.SideAt(0.05f) * side;
            Span<Vector3> arm = stackalloc Vector3[15], hair = stackalloc Vector3[2];
            arm[0] = _body.On(c, 0.045f, 0.62f * side, 0.1f);
            float sway = 0.05f * MathF.Sin(_time * 0.9f + side + _seed);
            Vector2 way = across;
            for (int i = 1; i < arm.Length; i++) {
                float k = i / (arm.Length - 1f);
                float a = MathHelper.Lerp(0.62f - 1.15f * k + sway, 0.1f - 1.75f * MathF.Min(k * 3f, 1f), _tuck);
                way = across * MathF.Cos(a) + f * MathF.Sin(a);
                arm[i] = arm[i - 1] + new Vector3(way * (13.5f * u), 0f);
                if (c.Detail < 0.7f || i % 2 == 0 && i < 12) continue;
                hair[0] = arm[i];
                hair[1] = arm[i] + new Vector3((way * 0.75f + new Vector2(-way.Y, way.X) * (side * 0.65f)) * ((i == arm.Length - 1 ? 26f : 20f) * u), 0f);
                c.Thread(hair, 0.9f * u, 0.3f * u, Ink.Cytoplasm, 1f, 0.9f);
            }
            for (int i = 1; i < arm.Length - 1; i += 2) {
                // It gets thinner with every joint.
                float wide = 7f - 0.4f * i;
                c.Thread(arm.Slice(i - 1, 3), wide * u, (wide - 0.8f) * u, _shell, 0.42f, 0.85f, 0.25f, 13.5f * u, i == 1);
            }

            // The short pair never holds still.
            Span<Vector3> hand = stackalloc Vector3[5];
            float reach = 0.95f + 0.12f * MathF.Sin(_time * 13f + side) * (1f - _tuck) - 0.5f * _tuck;
            Vector2 tip = Limb(c, hand, _body.On(c, 0.05f, 0.42f * side, -0.3f), f, across, reach, -0.4f, 48f * u, 8f * u, 4f * u);
            Bristles(c, hand[^1], tip, 4, 0.4f, 24f * u, 1.2f * u);
        }

        /// <summary>Where an egg is in its sac.</summary>
        Vector2 Egg(int i, int side, out float z) {
            float u = Length / 440f;
            // Rows of 2, 3, 3, 3, 2, and 1.
            (int Row, int At, int Count) = i switch { < 2 => (0, i, 2), < 5 => (1, i - 2, 3), < 8 => (2, i - 5, 3), < 11 => (3, i - 8, 3), < 13 => (4, i - 11, 2), _ => (5, 0, 1) };
            float across = (At - (Count - 1) * 0.5f) * 23f + (Rng.Hash(i * 7 + _hash) - 0.5f) * 5f, along = 20f + Row * 21f + (Rng.Hash(i * 13 + _hash) - 0.5f) * 5f;
            z = (Rng.Hash(i * 31 + _hash) - 0.5f) * 9f * u;
            Vector3 root = _body.Place(0.68f - 0.2f * Folded, 0.9f * side * (1f - Folded), 0f);
            Vector2 back = -_body.ForwardAt(0.68f), wide = _body.SideAt(0.68f) * side;
            float lean = 0.42f + 0.05f * MathF.Sin(_time * 1.1f + side) - 0.2f * _tuck - 0.1f * Folded;
            Vector2 way = back * MathF.Cos(lean) + wide * MathF.Sin(lean), over = back * -MathF.Sin(lean) + wide * MathF.Cos(lean);
            return To2(root) + (way * along + over * (across * (1f - 0.3f * Folded))) * u;
        }
        void Sacs(Canvas c) {
            float u = Length / 440f, filled = MathF.Min(_brood * 6f, 1f);
            for (int side = -1; side <= 1; side += 2) {
                Vector3 first = c.At(World.Home(Egg(0, side, out _)), Z), last = c.At(World.Home(Egg(13, side, out _)), Z);
                Vector2 axis = To2(last - first);
                if (axis.LengthSquared() > 1f) c.Blob((first + last) * 0.5f, 74f * u * filled, 42f * u * filled, Vector2.Normalize(axis), _shell, 1.6f, 0.16f, 0.8f);
                for (int i = 0; i < Clutch; i++) {
                    if (_hatched > i * 2 + (side + 1) / 2 + 1) continue;
                    Vector2 p = Egg(i, side, out float z);
                    Vector3 at = c.At(World.Home(p), Z + z);
                    float r = (12.5f + Rng.Hash(i + _hash)) * u * filled;
                    c.Bead(at, r, _egg, 2f, 1.25f, 0.1f, 0.75f, i + side + 2, 0.9f);
                    // The eye of the larva shows up before it hatches.
                    if (_brood > 0.7f) c.Bead(at + new Vector3(r * 0.4f, r * 0.2f, 0f), 2.3f * u * MathF.Min((_brood - 0.7f) * 6f, 1f), Ink.Red, 0.6f, 1.7f);
                }
            }
        }

        static Vector2 To2(Vector3 p) => new(p.X, p.Y);

        readonly Body _body = new(56);
        readonly Gut _gut = new(12f);
        readonly float _size, _seed;
        readonly int _hash;
        readonly bool _female;
        Vector2 _speed;
        /// <summary>`_grown` goes from 0 to 1 over its life, and `_change` during the molt that makes a copepod out of the larva.</summary>
        float _time, _grown, _change, _brood, _stroke = 1f, _wait, _force = 1f, _aim, _spin, _deep, _hunger, _tuck, _pop;
        int _left = 2, _hatched;
        static readonly Ink _shell = new(0.78f, 0.76f, 0.6f), _flesh = new(0.7f, 0.68f, 0.42f), _oil = new(0.95f, 0.45f, 0.04f), _egg = new(0.5f, 0.47f, 0.26f);
    }
}
