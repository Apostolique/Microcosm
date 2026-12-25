using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>What touching the others did to an organism during a step.</summary>
    public struct Touch {
        /// <summary>How far to move and turn to get out of the way. `Lift` is the same through the depth of the water.</summary>
        public Vector2 Push;
        public float Turn, Lift;
        /// <summary>Points away from what it touched.</summary>
        public Vector2 Normal;
        /// <summary>How deep into each other they got, in micrometers.</summary>
        public float Depth;
        /// <summary>1 when it ran into something with its front, down to 0 when it was touched anywhere else.</summary>
        public float Ahead;
        /// <summary>Where it was touched. It's the `s` that `Contacts.Add` got.</summary>
        public float At;
        public Organism By;
    }

    /// <summary>
    /// Keeps bodies from going through each other. Each one is a chain of soft discs, and the ones that overlap push each other
    /// away. It only happens around the view, since nobody sees the rest.
    /// </summary>
    public sealed class Contacts {
        /// <summary>What weighs this much doesn't move, so two of them can stay the way they are.</summary>
        public const float Fixed = 100f;

        struct Disc {
            public Vector2 At;
            public float Radius, Z, Thick, S;
            public int Owner;
        }
        struct Sum {
            public Organism Body, By;
            public Vector2 Center, Push;
            public float Weight, Total, Turn, Lift, Ahead, At, Depth, Reach;
        }

        public void Step(World w, float dt, Vector2 camera, Vector2 halfView) {
            _camera = camera;
            _half = halfView + new Vector2(120f);
            _discs = _bodies = 0;
            foreach (Organism o in w.Organisms) {
                float weight = o.Weight;
                if (weight <= 0f || o.Gone || o.Captor != null) continue;
                Vector2 d = World.Delta(camera, o.Center);
                if (MathF.Abs(d.X) > _half.X + o.Radius || MathF.Abs(d.Y) > _half.Y + o.Radius) continue;
                if (_bodies == _sums.Length) Array.Resize(ref _sums, _bodies * 2);
                int first = _discs;
                _sums[_bodies] = new Sum { Body = o, Weight = weight, Center = World.Delta(camera, o.Position), Reach = 5f };
                o.Outline(this);
                if (_discs > first) _bodies++;
            }

            for (int i = 0; i < _discs; i++) {
                _keys[i] = _list[i].At.X - _list[i].Radius;
                _order[i] = i;
            }
            Array.Sort(_keys, _order, 0, _discs);
            for (int i = 0; i < _discs; i++) {
                ref Disc a = ref _list[_order[i]];
                float end = a.At.X + a.Radius;
                for (int k = i + 1; k < _discs && _keys[k] < end; k++) Meet(ref a, ref _list[_order[k]]);
            }

            float soft = 1f - MathF.Exp(-14f * dt);
            for (int i = 0; i < _bodies; i++) {
                ref Sum s = ref _sums[i];
                if (s.Total <= 0f) continue;
                // Something heavy that starts out inside of something else shouldn't jump out of it.
                float most = 90f * dt / (1f + s.Weight * 0.05f), length = s.Push.Length();
                Vector2 push = s.Push / s.Total * soft;
                float far = push.Length(), scale = far > most ? most / far : 1f;
                s.Body.Touched(w, new Touch {
                    Push = push * scale,
                    Turn = Math.Clamp(s.Turn / s.Total * soft * scale * 2f / (s.Reach * s.Reach), -2f * dt, 2f * dt),
                    Lift = Math.Clamp(s.Lift / s.Total * soft, -20f * dt, 20f * dt),
                    Normal = length > 1e-5f ? s.Push / length : Vector2.UnitX,
                    Depth = s.Depth,
                    Ahead = s.Ahead / s.Total,
                    At = s.At,
                    By = s.By,
                }, dt);
            }
        }

        /// <param name="thick">Half of its thickness.</param>
        /// <param name="s">0 at the front, 1 at the back.</param>
        public void Add(Vector2 at, float radius, float z, float thick, float s = 0.5f) {
            Vector2 d = World.Delta(_camera, at);
            if (MathF.Abs(d.X) > _half.X + radius || MathF.Abs(d.Y) > _half.Y + radius) return;
            if (_discs == _list.Length) {
                Array.Resize(ref _list, _discs * 2);
                Array.Resize(ref _keys, _discs * 2);
                Array.Resize(ref _order, _discs * 2);
            }
            _list[_discs++] = new Disc { At = d, Radius = radius, Z = z, Thick = thick, S = s, Owner = _bodies };
            ref Sum sum = ref _sums[_bodies];
            sum.Reach = MathF.Max(sum.Reach, Vector2.Distance(d, sum.Center));
        }
        public void Add(Body b) {
            float next = b.Width[1] * 0.5f;
            for (int i = 0; i < b.N - 1; i++) {
                float step = b.Arc[i + 1] - b.Arc[i];
                while (next < b.Arc[i + 1] && step > 0f) {
                    float k = Math.Clamp((next - b.Arc[i]) / step, 0f, 1f);
                    float r = MathHelper.Lerp(b.Width[i], b.Width[i + 1], k);
                    Add(Vector2.Lerp(b.Spine[i], b.Spine[i + 1], k), r, MathHelper.Lerp(b.Depth[i], b.Depth[i + 1], k), r * b.Flatness, next / b.Length);
                    next += MathF.Max(r, 4f);
                }
            }
        }

        void Meet(ref Disc a, ref Disc b) {
            if (a.Owner == b.Owner) return;
            float thick = a.Thick + b.Thick, over = a.Z - b.Z;
            if (MathF.Abs(over) >= thick) return;
            Vector2 d = a.At - b.At;
            float l2 = d.LengthSquared(), reach = a.Radius + b.Radius;
            if (l2 >= reach * reach) return;
            // Bodies are round, so they touch later when one is above the other.
            reach *= MathF.Sqrt(1f - over * over / (thick * thick));
            if (l2 >= reach * reach) return;
            ref Sum x = ref _sums[a.Owner];
            ref Sum y = ref _sums[b.Owner];
            if (x.Weight >= Fixed && y.Weight >= Fixed || x.Body.Eats(y.Body) || y.Body.Eats(x.Body)) return;
            float l = MathF.Sqrt(l2), depth = reach - l;
            Vector2 n = l > 0.01f ? d / l : Vector2.UnitX;
            float share = y.Weight / (x.Weight + y.Weight), up = over >= 0f ? 1f : -1f;
            Press(ref x, a, y.Body, n, depth, share, up);
            Press(ref y, b, x.Body, -n, depth, 1f - share, -up);
        }
        static void Press(ref Sum s, in Disc at, Organism by, Vector2 n, float depth, float share, float up) {
            Vector2 lever = at.At - s.Center;
            // Deeper overlaps count for more. Dividing by the total keeps a long side from pushing once per disc.
            float strength = depth * depth * share;
            s.Total += depth;
            s.Push += n * strength;
            s.Turn += (lever.X * n.Y - lever.Y * n.X) * strength;
            s.Lift += up * strength * 0.4f;
            if (at.S < 0.35f) s.Ahead += MathF.Max(-Vector2.Dot(n, s.Body.Facing), 0f) * depth;
            if (depth <= s.Depth) return;
            s.Depth = depth;
            s.At = at.S;
            s.By = by;
        }

        Vector2 _camera, _half;
        Disc[] _list = new Disc[512];
        float[] _keys = new float[512];
        int[] _order = new int[512];
        Sum[] _sums = new Sum[128];
        int _discs, _bodies;
    }
}
