using System;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A cell coming apart. The skin opens at the back and what was inside pours out as a trail of grains, until nothing is left
    /// but a cloud that the bacteria and the scavengers clean up.
    /// </summary>
    public sealed class Remains : Organism {
        public Remains(Organism dead, string name, Body body, Ink skin, float path, float density, float rows, Ink a, Ink b, int grains) {
            dead.Heir = this;
            Position = dead.Position;
            Z = dead.Z;
            Heading = dead.Heading;
            _name = name;
            _skin = skin;
            _soup = a;
            _path = path;
            _density = density;
            _rows = rows;
            _body = new Body(body.N, body.Front) { Length = body.Length, Flatness = body.Flatness };
            Array.Copy(body.Spine, _body.Spine, body.N);
            Array.Copy(body.Forward, _body.Forward, body.N);
            Array.Copy(body.Side, _body.Side, body.N);
            Array.Copy(body.Arc, _body.Arc, body.N);
            Array.Copy(body.Depth, _body.Depth, body.N);
            Array.Copy(body.Width, _body.Width, body.N);
            _width = (float[])body.Width.Clone();
            _origin = body.Spine[0];
            Radius = body.Length * 0.6f + 60f;
            _seed = Rng.Next() * 20f;
            _time = 12f + body.Length * 0.13f;
            _wide = 0f;
            foreach (float w in _width) _wide = MathF.Max(_wide, w);
            _grains = new Grain[grains];
            for (int i = 0; i < grains; i++) {
                float s = Rng.Range(0.03f, 0.97f);
                Vector2 d = Rng.Disc() * 0.85f;
                float kind = Rng.Next();
                _grains[i] = new Grain {
                    S = s, T = d.X, Up = d.Y,
                    Size = (0.32f + 0.5f * Rng.Next() + 2.3f * MathF.Pow(Rng.Next(), 6f)) * Math.Clamp(_wide / 14f, 0.5f, 1.4f),
                    Life = Rng.Range(45f, 150f),
                    Ink = kind < 0.45f ? a : kind < 0.75f ? b : kind < 0.93f ? Ink.Cytoplasm : Ink.Dark,
                };
            }
            _left = grains;
        }

        public override string Name => _age < _time ? _name : null;
        public override float GoodView => MathF.Max(_body.Length * 1.5f, 90f);
        public override Ink Tint => _soup;
        public override Vector2 Center => World.Home(Position + Delta(Leak));

        public override Moment Moment(World w) => _age < _time ? new Moment(1f, null) : default;

        /// <summary>Whether part of the cell still holds together.</summary>
        public bool Fresh => _age < _time * 0.8f;

        struct Grain {
            public float S, T, Up, Size, Life, Z;
            public Vector2 At, Speed;
            public Ink Ink;
            public bool Out;
        }

        /// <summary>How far along the body the skin still holds.</summary>
        float Leak => Math.Clamp(1.12f - _age / _time * 1.3f, 0f, 1f);
        Vector2 Delta(float s) {
            Vector3 p = _body.Map(s, 0f, 0f);
            return new Vector2(p.X, p.Y) - _origin - _toOrigin;
        }

        public override void Update(World w, float dt) {
            if (_age == 0f) _toOrigin = World.Delta(_origin, Position);
            _age += dt;
            Vector2 drift = w.Flow(Position, Z) * dt * 0.4f;
            Position += drift;
            for (int i = 0; i < _body.N; i++) _body.Spine[i] += drift;
            _origin += drift;

            float leak = 1.12f - _age / _time * 1.3f;
            for (int i = 0; i < _grains.Length; i++) {
                ref Grain g = ref _grains[i];
                if (g.Life <= 0f) continue;
                if (!g.Out) {
                    // The rest gets squeezed toward the opening.
                    g.S += dt * 0.012f;
                    if (g.S < leak) continue;
                    g.Out = true;
                    if (g.Size > 1f) w.Say(Cue.Burst, World.Home(_origin), Z, MathF.Min(g.Size * 0.4f, 1.2f));
                    Vector3 p = _body.Map(MathF.Min(g.S, 1f), g.T, g.Up);
                    g.At = new Vector2(p.X, p.Y) - _origin;
                    g.Z = p.Z - Z;
                    g.Speed = -_body.ForwardAt(g.S) * Rng.Range(2f, 14f) + _body.Side[_body.N / 2] * (g.T * 7f) + Rng.Disc() * Rng.Range(1f, 13f);
                    if (Rng.Next() < 0.25f) w.Plankton.Bloom(World.Home(_origin + g.At), Z + g.Z);
                    w.Nutrients = MathF.Min(w.Nutrients + 0.0004f, 1f);
                    continue;
                }
                g.Speed *= MathF.Exp(-0.55f * dt);
                g.At += g.Speed * dt + new Vector2(Rng.Bell(), Rng.Bell()) * (1.7f / MathF.Sqrt(g.Size + 0.3f) * MathF.Sqrt(dt));
                g.Z -= dt * 0.03f * g.Size;
                g.Life -= dt;
                if (g.Life <= 0f) _left--;
            }
            for (int i = 0; i < _body.N; i++) {
                float hold = Math.Clamp((leak - _body.At[i]) / 0.12f, 0f, 1f);
                _body.Width[i] = MathF.Max(_width[i] * MathF.Sqrt(hold) * (0.8f + 0.2f * Math.Clamp(leak, 0f, 1f)), 0.02f);
            }
            if (_left <= 0 && _age > _time) Gone = true;
        }

        /// <summary>Takes a grain that came out near a point. Returns false when there's nothing there.</summary>
        public bool Nibble(Vector2 at, float reach) {
            Vector2 d = World.Delta(_origin, at);
            for (int i = 0; i < _grains.Length; i++) {
                ref Grain g = ref _grains[i];
                if (!g.Out || g.Life <= 0f || Vector2.DistanceSquared(g.At, d) > reach * reach) continue;
                g.Life = 0f;
                _left--;
                return true;
            }
            return false;
        }

        /// <summary>A spot on the skin where a scavenger can hold on. Returns false once that part has come apart.</summary>
        public bool Hold(float s, float side, out Vector2 at, out Vector2 inward) {
            Vector3 p = _body.Map(s, side, 0f);
            at = World.Home(new Vector2(p.X, p.Y));
            inward = _body.Side[(int)(s * (_body.N - 1))] * -MathF.Sign(side);
            return s < Leak - 0.12f;
        }
        /// <summary>Takes a grain from right under the skin.</summary>
        public bool Nibble(float s) {
            for (int i = 0; i < _grains.Length; i++) {
                ref Grain g = ref _grains[i];
                if (g.Out || g.Life <= 0f || MathF.Abs(g.S - s) > 0.08f) continue;
                g.Life = 0f;
                _left--;
                return true;
            }
            return false;
        }

        public override void Draw(Canvas c) {
            float fade = 1f - _age / _time;
            if (fade > 0f) {
                _body.Skin(c, Kind.Ciliate, _skin, _path * (0.4f + 0.6f * fade), _density * (0.5f + 0.5f * fade), 15f, _seed, _rows * fade);
                float hair = 1f - _age / 5f;
                if (hair > 0f) _body.Cilia(c, Ink.Cytoplasm, 7f, 1.7f, 34f, 4f, 3f, 0.7f * hair, 0.13f, 0f, 0.98f);
            }
            Vector3 origin = c.At(World.Home(_origin), Z);
            for (int i = 0; i < _grains.Length; i++) {
                ref Grain g = ref _grains[i];
                if (g.Life <= 0f) continue;
                float size = g.Size * MathF.Min(g.Life * 0.1f, 1f);
                if (size * c.Detail < 0.5f) continue;
                if (g.Out) c.Bead(origin + new Vector3(g.At, g.Z), size, g.Ink, 0.4f + size * 0.4f, 0.55f, i % 6 == 0 ? 0.7f : 0f, 0.4f, i & 63, 0.8f);
                else c.Bead(_body.Within(c, g.S, g.T, g.Up, ref size), size, g.Ink, 0.4f + size * 0.4f, 0.5f, 0f, 0.4f, i & 63, 0.7f);
            }
        }

        readonly string _name;
        readonly Ink _skin, _soup;
        readonly float _path, _density, _rows, _seed, _time, _wide;
        readonly Body _body;
        readonly float[] _width;
        readonly Grain[] _grains;
        Vector2 _origin, _toOrigin;
        float _age;
        int _left;
    }

    /// <summary>The empty skin of something that got sucked dry. It drifts off and falls apart.</summary>
    public sealed class Husk : Organism {
        public Husk(Organism dead, Vector2 push) {
            _skin = dead;
            _push = push;
            Position = dead.Position;
            Z = dead.Z;
            Heading = dead.Heading;
            Radius = dead.Radius;
            _spin = Rng.Bell() * 0.12f;
        }

        public override void Update(World w, float dt) {
            _age += dt;
            _push *= MathF.Exp(-0.5f * dt);
            Position += (_push + w.Flow(Position, Z) * 0.5f) * dt;
            Z = MathF.Max(Z - dt * 0.25f, -World.Depth);
            Heading += _spin * dt;
            Melted = Math.Clamp((_age - 14f) / 26f, 0f, 1f);
            Gone = Melted >= 1f;
            _skin.Position = World.Home(Position);
            _skin.Z = Z;
            _skin.Heading = Heading;
            _skin.Carried();
        }
        public override void Draw(Canvas c) => _skin.Draw(c);

        readonly Organism _skin;
        readonly float _spin;
        Vector2 _push;
        float _age;
    }

    /// <summary>
    /// What was swallowed lately. Each meal comes in whole and sits in its own bubble. It dissolves in there, then the bubble
    /// shrinks and darkens.
    /// </summary>
    /// <param name="melt">How many seconds it takes until nothing of its shape is left. Jaws make that a lot faster.</param>
    public sealed class Gut(float melt = 42f) {
        struct Meal {
            /// <summary>Null once it dissolved.</summary>
            public Organism Prey;
            /// <summary>`Enter` is how many seconds it takes from the mouth to its spot, and `From` where that starts along the body, or -1 for outside.</summary>
            public float Age, Size, S, T, Enter, From, Turn, SlipZ;
            /// <summary>How far it was from where it should be when it came in, along the body and across it.</summary>
            public Vector2 Slip;
            public bool Placed;
            public Ink Ink;

            public readonly float Inside => Enter > 0f ? Ease(Age / Enter) : 1f;
            public readonly float Digested => MathF.Max(Age - Enter, 0f) / Digest;
        }
        const float Digest = 95f;

        /// <summary>A bubble that fills up slowly.</summary>
        public void Add(in Ink ink, float size, float s, float t) => Add(new Meal { Ink = ink, Size = size, S = s, T = t, From = -1f });
        /// <summary>Something that comes in whole.</summary>
        public void Add(Organism prey, float size, float s, float t, float enter, float from = -1f) =>
            Add(new Meal { Prey = prey, Ink = prey.Tint, Size = size, S = s, T = t, Enter = enter, From = from });
        void Add(in Meal meal) {
            int oldest = 0;
            for (int i = 0; i < _meals.Length; i++) if (_meals[i].Age > _meals[oldest].Age) oldest = i;
            _meals[oldest] = meal;
        }
        public void Update(float dt) {
            for (int i = 0; i < _meals.Length; i++) {
                ref Meal m = ref _meals[i];
                m.Age += dt;
                if (m.Prey == null) continue;
                float gone = Gone(m);
                m.Prey.Limp = MathF.Min(m.Prey.Limp + dt, 1f);
                m.Prey.Drained = MathF.Min(gone * 1.4f, 1f);
                if (gone >= 1f) m.Prey = null;
            }
        }
        /// <summary>How much of its shape dissolved.</summary>
        float Gone(in Meal m) => m.Prey == null ? 1f : Math.Clamp((m.Age - m.Enter) / melt, 0f, 1f);

        /// <summary>The size of the bubble: as long as the prey at first, then round.</summary>
        void Measure(in Meal m, out float rx, out float ry, out float r) {
            float k = m.Digested;
            r = m.Size * (1f - 0.55f * k) * MathF.Min((1f - k) * Digest * 0.1f, 1f);
            if (m.Prey == null && m.Enter <= 0f) r *= Ease(m.Age / 6f);
            rx = ry = r * 1.18f;
            if (m.Prey == null) return;
            float round = Ease(Gone(m));
            rx = MathHelper.Lerp(m.Prey.HalfLength * 1.1f + 1.5f, rx, round);
            ry = MathHelper.Lerp(m.Prey.Girth * 1.15f + 1.5f, ry, round);
        }
        bool Empty(in Meal m) => m.Size <= 0f || m.Digested >= 1f;

        /// <summary>Where a meal is: how far along (moving to `to`), how far across, and the room it takes up. Returns false for an empty spot.</summary>
        public bool Get(int i, float to, out float s, out float t, out float r) {
            ref Meal m = ref _meals[i];
            float k = m.Digested;
            s = MathHelper.Lerp(m.S, to, MathF.Min(k * 1.4f, 1f) * 0.9f);
            t = m.T * (1f - k * 0.3f) + 0.25f * MathF.Sin(m.Age * 0.15f + i);
            r = 0f;
            if (Empty(m)) return false;
            Measure(m, out r, out _, out _);
            return true;
        }
        public int Count => _meals.Length;
        /// <summary>How much room the biggest meal needs on each side.</summary>
        public float Largest {
            get {
                float most = 0f;
                foreach (ref readonly Meal m in _meals.AsSpan()) {
                    if (Empty(m)) continue;
                    Measure(m, out float r, out _, out _);
                    most = MathF.Max(most, r * m.Inside);
                }
                return most;
            }
        }

        /// <summary>How much of that it needs sideways, for something long and thin.</summary>
        public float Widest {
            get {
                float most = 0f;
                foreach (ref readonly Meal m in _meals.AsSpan()) {
                    if (Empty(m)) continue;
                    Measure(m, out _, out float r, out _);
                    most = MathF.Max(most, m.From >= 0f ? r : r * m.Inside);
                }
                return most;
            }
        }

        /// <param name="along">Which way whoever ate it points at that spot.</param>
        /// <param name="most">The biggest radius that fits.</param>
        public void Draw(Canvas c, int i, Vector3 at, Vector2 along, float most = 1e6f) {
            ref Meal m = ref _meals[i];
            Measure(m, out float rx, out float ry, out float r);
            float k = m.Digested, gone = Gone(m), inside = m.Inside;
            Vector2 axis = along;
            if (m.Prey is { } prey) {
                Vector2 p = c.Where(at, out float z), side = new(-along.Y, along.X);
                float angle = MathF.Atan2(along.Y, along.X);
                if (!m.Placed) {
                    m.Placed = true;
                    Vector2 d = World.Delta(p, prey.Position);
                    m.Slip = new Vector2(Vector2.Dot(d, along), Vector2.Dot(d, side));
                    m.SlipZ = prey.Z - z;
                    m.Turn = prey.Heading - angle;
                    // Nobody was looking when it went in.
                    if (d.LengthSquared() > 160f * 160f) (m.Slip, m.SlipZ) = (Vector2.Zero, 0f);
                }
                Vector2 slip = (along * m.Slip.X + side * m.Slip.Y) * (1f - inside);
                float deep = m.SlipZ * (1f - inside);
                at += new Vector3(slip, deep);
                prey.Position = World.Home(p + slip);
                prey.Z = z + deep;
                prey.Heading = angle + m.Turn;
                prey.Carried();
                axis = prey.Facing;
                float fade = c.Fade;
                c.Fade = fade * (1f - gone * gone);
                prey.Draw(c);
                c.Fade = fade;
            }
            float soup = Ease(gone);
            // Something long lies along the body, so it only has to fit sideways.
            rx = MathHelper.Lerp(rx, MathF.Min(rx, most), soup);
            ry = MathF.Min(ry, most);
            r = MathF.Min(r, most * 0.85f);
            c.Blob(at, rx, ry, axis, Ink.Water, -0.7f * inside, 0f);
            c.Blob(at, rx, ry, axis, Ink.Cytoplasm, 0.3f * inside, 0.25f * inside, 1f);
            // It turns to soup while its shape goes away.
            c.Bead(at, r * 0.9f, m.Ink, 1.2f * soup, 0.75f * (1f - k) * soup, 0f, 0.6f, i, 0.8f);
            c.Bead(at, r * 0.8f, Ink.Brown, 0.4f * soup, 0.8f * k, 0f, 0.8f, i + 9, 0.8f);
        }
        public void Draw(Canvas c, Body body, float to) {
            for (int i = 0; i < _meals.Length; i++) {
                if (!Get(i, to, out float s, out float t, out _)) continue;
                ref Meal m = ref _meals[i];
                Measure(m, out _, out float room, out _);
                float inside = m.Inside, start = m.From >= 0f ? m.From * body.Length : m.Prey == null ? 0f : -m.Prey.HalfLength;
                float x = MathHelper.Lerp(start, s * body.Length, inside);
                if (x < 0f) {
                    Draw(c, i, body.On(c, 0f, 0f, 0f) - new Vector3(body.Forward[0] * x, 0f), body.Forward[0]);
                    continue;
                }
                s = MathF.Min(x / body.Length, 1f);
                Draw(c, i, body.Within(c, s, t * inside, 0.2f * inside, ref room), body.ForwardAt(s), body.WidthAt(s) * 0.85f);
            }
        }
        /// <summary>Same, for a gut that winds around. The path goes from 0 at the mouth to 1, and gives how far along and across the body.</summary>
        public void Draw(Canvas c, Body body, Func<float, Vector2> path, float hand) {
            for (int i = 0; i < _meals.Length; i++) {
                ref Meal m = ref _meals[i];
                if (Empty(m)) continue;
                Vector2 p = path(0.25f * m.Inside + 0.7f * MathF.Min(m.Digested * 1.2f, 1f));
                Draw(c, i, body.On(c, p.X, p.Y * hand, 0f), body.ForwardAt(p.X));
            }
        }
        static float Ease(float t) {
            t = Math.Clamp(t, 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        readonly Meal[] _meals = new Meal[9];
    }
}
