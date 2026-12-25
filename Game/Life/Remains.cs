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
        readonly Ink _skin;
        readonly float _path, _density, _rows, _seed, _time, _wide;
        readonly Body _body;
        readonly float[] _width;
        readonly Grain[] _grains;
        Vector2 _origin, _toOrigin;
        float _age;
        int _left;
    }

    /// <summary>What was swallowed lately. Each meal sits in its own bubble, which shrinks and darkens while it's digested.</summary>
    public sealed class Gut {
        struct Meal {
            public float Age, Size, S, T;
            public Ink Ink;
        }
        const float Digest = 95f;

        public void Add(in Ink ink, float size, float s, float t) {
            int oldest = 0;
            for (int i = 0; i < _meals.Length; i++) if (_meals[i].Age > _meals[oldest].Age) oldest = i;
            _meals[oldest] = new Meal { Ink = ink, Size = size, S = s, T = t };
        }
        public void Update(float dt) {
            for (int i = 0; i < _meals.Length; i++) _meals[i].Age += dt;
        }
        /// <summary>Where a meal is: how far along (moving to `to`), how far across, and its size. Returns false for an empty spot.</summary>
        public bool Get(int i, float to, out float s, out float t, out float r) {
            Meal m = _meals[i];
            float k = m.Age / Digest;
            s = MathHelper.Lerp(m.S, to, MathF.Min(k * 1.4f, 1f) * 0.9f);
            t = m.T * (1f - k * 0.3f) + 0.25f * MathF.Sin(m.Age * 0.15f + i);
            r = m.Size * (1f - 0.55f * k) * MathF.Min((Digest - m.Age) * 0.1f, 1f);
            return m.Size > 0f && m.Age < Digest;
        }
        public int Count => _meals.Length;
        public void Draw(Canvas c, int i, Vector3 at, float r) {
            Meal m = _meals[i];
            float k = m.Age / Digest;
            c.Bead(at, r * 1.18f, Ink.Water, -0.7f, 0f);
            c.Bead(at, r * 1.18f, Ink.Cytoplasm, 0.3f, 0.25f, 1f);
            c.Bead(at, r * 0.9f, m.Ink, 1.2f, 0.75f * (1f - k), 0f, 0.6f, i, 0.8f);
            c.Bead(at, r * 0.8f, Ink.Brown, 0.4f, 0.8f * k, 0f, 0.8f, i + 9, 0.8f);
        }
        public void Draw(Canvas c, Body body, float to) {
            for (int i = 0; i < _meals.Length; i++) {
                if (Get(i, to, out float s, out float t, out float r)) Draw(c, i, body.Within(c, s, t, 0.2f, ref r), r);
            }
        }

        readonly Meal[] _meals = new Meal[9];
    }
}
