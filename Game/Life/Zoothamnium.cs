using System;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>A tree of bells. One muscle runs through all of its branches, so when it twitches, the whole colony folds up.</summary>
    public sealed class Zoothamnium : Organism {
        public Zoothamnium(Vector2 anchor, float z, float heading) {
            Position = anchor;
            Z = z;
            Heading = heading;
            Radius = 470f;
            _seed = Rng.Next() * 20f;
            _trunk = Rng.Range(80f, 130f);
            _wait = Rng.Range(4f, 15f);
            _branches = new Branch[6 + Rng.Int(3)];
            for (int i = 0; i < _branches.Length; i++) {
                float side = (i + 0.5f) / _branches.Length * 2f - 1f;
                var b = new Branch {
                    Angle = side * 1.05f + Rng.Bell() * 0.05f,
                    Bow = side * 0.35f + Rng.Bell() * 0.12f,
                    // The ones in the middle are the longest.
                    Length = Rng.Range(190f, 250f) * (1f - 0.3f * side * side),
                    Z = (i % 2 == 0 ? 1f : -1f) * Rng.Range(1f, 13f),
                    Bells = new Bell[5 + Rng.Int(4)],
                };
                for (int k = 0; k < b.Bells.Length; k++) {
                    bool last = k == b.Bells.Length - 1;
                    b.Bells[k] = new Bell {
                        At = last ? 1f : 0.3f + 0.66f * (k + 0.5f * Rng.Next()) / (b.Bells.Length - 1f),
                        Lean = last ? 0f : (k % 2 == 0 ? 1f : -1f) * Rng.Range(0.6f, 1.15f),
                        Stalk = last ? 5f : Rng.Range(11f, 20f),
                        Size = Rng.Range(0.62f, 0.8f),
                        Z = b.Z + Rng.Range(-4f, 4f),
                        Seed = Rng.Next() * 20f,
                        Shut = -Rng.Next(),
                    };
                }
                _branches[i] = b;
            }
            Shape();
        }

        sealed class Bell {
            /// <summary>`Shut` goes below 0 when this one is slow to open again.</summary>
            public float At, Lean, Stalk, Size, Z, Seed, Shut, Closed;
            public Vector2 Root;
            public readonly Body Body = new(26);
        }
        sealed class Branch {
            public float Angle, Bow, Length, Z;
            public Bell[] Bells;
            public readonly Vector2[] Line = new Vector2[Joints];
        }
        const int Joints = 40;

        public override string Name => "Zoothamnium";
        public override float GoodView => 430f;
        public override Vector2 Center => World.Home(Position + Direction * (_trunk + 100f));
        public override float CenterZ => Z;
        public override float Weight => 300f;
        public override void Outline(Contacts c) {
            foreach (Branch b in _branches)
                foreach (Bell o in b.Bells) c.Add(o.Body.Spine[o.Body.N / 3], o.Body.Width[o.Body.N / 4], Z + o.Z, o.Body.Width[o.Body.N / 4]);
        }
        public override void Touched(World w, in Touch t, float dt) {
            // It gets used to whatever rests against it.
            if (t.Depth > 2.5f && t.By is { Weight: > 3f } && _shut < 0.05f && !_held && _used <= 0f) _wait = MathF.Min(_wait, 0.05f);
        }
        public override void Tapped(World w) => _wait = 0f;
        public override Moment Moment(World w) => _held || _shut > 0.6f ? new Moment(0.6f, "pulling back") : default;

        public override void Update(World w, float dt) {
            _time += dt;
            _wait -= dt;
            _used -= dt;
            if (_wait < 0f) {
                _held = !_held;
                _wait = _held ? Rng.Range(0.4f, 1.1f) : Rng.Range(14f, 38f);
                if (_held) {
                    _used = Rng.Range(12f, 25f);
                    w.Say(Cue.Twitch, Center, Z, 1.6f);
                    w.Stir(Center, Z, -Direction * 260f, 90f);
                }
            }
            _shut = _held ? MathF.Min(_shut + dt * 11f, 1f) : MathF.Max(_shut - dt * 0.26f, 0f);
            foreach (Branch b in _branches) {
                foreach (Bell o in b.Bells) {
                    // They fold up together, and open one after the other.
                    o.Closed = _held ? MathF.Min(o.Closed + dt * 12f, 1f) : Microscope.Approach(o.Closed, Math.Clamp(_shut * 1.6f + o.Shut * 0.5f, 0f, 1f), 3f, dt);
                }
                Bell tip = b.Bells[^1];
                if (tip.Closed < 0.3f) {
                    Vector2 f = tip.Body.Forward[0];
                    w.Stir(World.Home(tip.Body.Spine[0] + f * 12f), Z + tip.Z, -f * 40f, 22f);
                    if (Rng.Chance(0.8f, dt)) w.Plankton.Eat(World.Home(tip.Body.Spine[0]), Z + tip.Z, 14f);
                }
            }
            Shape();
        }

        void Shape() {
            float shut = _shut * _shut * (3f - 2f * _shut);
            float sway = 0.05f * MathF.Sin(_time * 0.31f + _seed) + 0.03f * MathF.Sin(_time * 0.83f);
            Vector2 at = Position;
            for (int i = 0; i < Joints; i++) at = Step(_stem, i, at, Heading + sway, _trunk * (1f - 0.5f * shut), shut * 1.8f);
            foreach (Branch b in _branches) {
                Vector2 p = at;
                // The branches close like an umbrella.
                float fan = b.Angle * (1f - 0.45f * shut);
                for (int i = 0; i < Joints; i++) {
                    float k = i / (Joints - 1f);
                    float a = Heading + sway * (1f + k) + fan + b.Bow * k + 0.05f * MathF.Sin(_time * 0.53f + b.Angle * 5f - k * 2f);
                    p = Step(b.Line, i, p, a, b.Length * (1f - 0.64f * shut), shut * 3.2f);
                }
                foreach (Bell o in b.Bells) {
                    float f = o.At * (Joints - 1f);
                    int i = Math.Min((int)f, Joints - 2);
                    o.Root = Vector2.Lerp(b.Line[i], b.Line[i + 1], f - i);
                    float a = Heading + fan + b.Bow * o.At + o.Lean + 0.16f * MathF.Sin(_time * 0.6f + o.Seed) + 0.07f * MathF.Sin(_time * 1.7f + o.Seed * 2f);
                    var way = new Vector2(MathF.Cos(a), MathF.Sin(a));
                    Vorticella.Form(o.Body, o.Root + way * (o.Stalk * (1f - 0.5f * o.Closed)), a, Z + o.Z, o.Size, o.Size, o.Closed, 0f);
                }
            }
        }
        /// <summary>One point of a stalk. It folds into a zigzag when the muscle inside of it pulls.</summary>
        static Vector2 Step(Vector2[] line, int i, Vector2 p, float angle, float length, float fold) {
            var way = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            if (i > 0) p += way * (length / (Joints - 1f));
            float k = i / (Joints - 1f);
            line[i] = p + new Vector2(-way.Y, way.X) * (MathF.Sin(k * 34f) * fold * MathF.Min(MathF.Min(k, 1f - k) * 8f, 1f));
            return p;
        }

        public override void Draw(Canvas c) {
            Vector3 origin = c.At(Position, Z);
            Stalk(c, origin, _stem, 0f, 0f, 4.6f, 4f);
            foreach (Branch b in _branches) {
                Stalk(c, origin, b.Line, 0f, b.Z, 3.6f, 2f);
                Span<Vector3> p = stackalloc Vector3[3];
                foreach (Bell o in b.Bells) {
                    p[0] = origin + new Vector3(o.Root - Position, MathHelper.Lerp(0f, b.Z, o.At));
                    p[2] = origin + new Vector3(o.Body.Spine[^1] - Position, o.Z);
                    p[1] = (p[0] + p[2]) * 0.5f;
                    c.Thread(p, 1.7f, 1.5f, Ink.Cytoplasm, 0.5f, 0.35f);
                    Food(c, o);
                    Vorticella.Paint(c, o.Body, o.Size, 1f, o.Closed, o.Seed, _time);
                }
            }
        }
        /// <summary>A clear tube with a muscle in it.</summary>
        void Stalk(Canvas c, Vector3 origin, Vector2[] line, float from, float to, float wide, float tip) {
            Span<Vector3> p = stackalloc Vector3[Joints];
            for (int i = 0; i < Joints; i++) p[i] = origin + new Vector3(line[i] - Position, MathHelper.Lerp(from, to, i / (Joints - 1f)));
            c.Thread(p, wide, tip, Ink.Cytoplasm, 0.55f, 0.3f);
            c.Thread(p, wide * 0.3f, tip * 0.3f, Ink.Cytoplasm, 1.1f, 0.85f);
        }
        void Food(Canvas c, Bell o) {
            c.Blob(o.Body.On(c, 0.42f, 0f, 0f), 13f * o.Size, 12f * o.Size, o.Body.ForwardAt(0.4f), _food, 0.6f, 0.6f, 0f, 0.85f, (int)(o.Seed * 3f), 0.4f);
        }

        readonly Branch[] _branches;
        readonly Vector2[] _stem = new Vector2[Joints];
        readonly float _seed, _trunk;
        float _time, _wait, _shut, _used;
        bool _held;
        static readonly Ink _food = new(0.66f, 0.58f, 0.3f);
    }
}
