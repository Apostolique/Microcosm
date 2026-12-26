using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A soft tube along a bent spine, from the front (0) to the back (1). The nodes are packed closer together near both ends
    /// so that the ends can be round.
    /// </summary>
    public sealed class Body {
        /// <summary>A front above 1 packs even more of the nodes toward the front.</summary>
        public Body(int nodes = 30, float front = 1f) {
            N = nodes;
            Front = front;
            Spine = new Vector2[N];
            Forward = new Vector2[N];
            Side = new Vector2[N];
            Width = new float[N];
            Arc = new float[N];
            At = new float[N];
            Depth = new float[N];
            _cos = new float[N];
            _sin = new float[N];
            _pitch = new float[N];
            _turn = new float[N];
            _most = new float[N];
            _even = new float[N];
            _roll = new float[N];
            for (int i = 0; i < N; i++) At[i] = 0.5f - 0.5f * MathF.Cos(MathF.PI * MathF.Pow(i / (N - 1f), front));
        }

        /// <summary>A copy that keeps its shape and the look of its skin, but doesn't roll anymore.</summary>
        public Body(Body from) : this(from.N, from.Front) {
            Array.Copy(from.Spine, Spine, N);
            Array.Copy(from.Forward, Forward, N);
            Array.Copy(from.Side, Side, N);
            Array.Copy(from.Width, Width, N);
            Array.Copy(from.Arc, Arc, N);
            Array.Copy(from.Depth, Depth, N);
            Array.Copy(from._roll, _roll, N);
            Length = from.Length;
            Rest = from.Rest;
            Girth = from.Girth;
            Flatness = from.Flatness;
            Detail = from.Detail;
            Turn = from.Turn;
            Origin = from.Origin;
        }

        public readonly int N;
        public readonly float Front;
        public readonly float[] At, Width, Arc, Depth;
        public readonly Vector2[] Spine, Forward, Side;
        public float Length;
        /// <summary>The length at which the pattern of the skin isn't stretched. 0 for a body that keeps its length.</summary>
        public float Rest;
        /// <summary>Half the width of the body at its widest, which sets how much pattern goes around it. It has to stay the same for life.</summary>
        public float Girth;
        /// <summary>Where the pattern of the skin starts, for a cell that used to be the back half of another.</summary>
        public float Origin;
        /// <summary>For `Kind.Bare`, how much of the edge is missing on each side, from 0 to 1, where something grows out of the body.</summary>
        public float[] Left, Right;
        /// <summary>What the skin was last drawn with.</summary>
        public float Detail, Turn;
        readonly float[] _cos, _sin, _pitch, _roll, _turn, _most, _even;
        float[] _was, _deep;
        bool _rolled, _fresh;

        /// <summary>Lays the spine down around a center. The bend is the total turn in radians, and the wave travels toward the back.</summary>
        /// <param name="front">How strong the wave is at the front, compared to the back.</param>
        public void Bend(Vector2 center, float heading, float length, float bend, float wave = 0f, float waves = 1f, float phase = 0f, float front = 0.35f) {
            Length = length;
            Vector2 p = Vector2.Zero, sum = Vector2.Zero;
            for (int i = 0; i < N; i++) {
                float s = At[i];
                float angle = heading + bend * (s - 0.5f) + wave * MathF.Sin(s * waves * MathHelper.TwoPi - phase) * (front + (1f - front) * s);
                var f = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                if (i > 0) {
                    float ds = (s - At[i - 1]) * length;
                    p -= (f + Forward[i - 1]) * 0.5f * ds;
                }
                Forward[i] = f;
                Side[i] = new Vector2(-f.Y, f.X);
                Spine[i] = p;
                Arc[i] = s * length;
                if (i > 0) sum += (p + Spine[i - 1]) * 0.5f * (s - At[i - 1]);
            }
            Vector2 shift = center - sum;
            for (int i = 0; i < N; i++) Spine[i] += shift;
        }

        /// <summary>
        /// Same as `Bend`, for a body that rolls around its spine and curls through the depth of the water. What gets placed with
        /// `Map` rolls along. It fills in the depth too.
        /// </summary>
        /// <param name="side">How far it bends to its side, in radians. It's what `Bend` does.</param>
        /// <param name="belly">How far it curls toward its belly.</param>
        /// <param name="rollFront">0 with the back up, a quarter turn when it's on its side. The back end can lag behind.</param>
        public void Twist(Vector2 center, float z, float heading, float length, float side, float belly, float rollFront, float rollBack, float wave = 0f, float waves = 1f, float phase = 0f, float front = 0.35f) {
            Length = length;
            _rolled = true;
            float turn = 0f, pitch = 0f;
            for (int i = 0; i < N; i++) {
                float s = At[i], roll = MathHelper.Lerp(rollFront, rollBack, s * s * (3f - 2f * s));
                _roll[i] = roll;
                _cos[i] = MathF.Cos(roll);
                _sin[i] = MathF.Sin(roll);
                if (i > 0) {
                    float ds = s - At[i - 1];
                    turn += (side * _cos[i] + belly * _sin[i]) * ds;
                    pitch += (belly * _cos[i] - side * _sin[i]) * ds;
                }
                Arc[i] = turn;
                _pitch[i] = pitch;
            }
            float middle = Index(0.5f);
            int m = Math.Clamp((int)middle, 0, N - 2);
            turn = MathHelper.Lerp(Arc[m], Arc[m + 1], middle - m);
            pitch = MathHelper.Lerp(_pitch[m], _pitch[m + 1], middle - m);

            Vector3 p = Vector3.Zero, sum = Vector3.Zero, last = Vector3.Zero, before = Vector3.Zero;
            for (int i = 0; i < N; i++) {
                float s = At[i], angle = heading + Arc[i] - turn + wave * MathF.Sin(s * waves * MathHelper.TwoPi - phase) * (front + (1f - front) * s);
                float dive = Steep * MathF.Tanh((_pitch[i] - pitch) / Steep), flat = MathF.Cos(dive);
                var f = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                // The glass keeps it from going as deep as it would like to.
                var step = new Vector3(f * flat, 0.5f * MathF.Sin(dive));
                if (i > 0) {
                    float ds = s - At[i - 1];
                    p -= (step + last) * (0.5f * ds * length);
                    sum += (p + before) * (0.5f * ds);
                }
                Forward[i] = f;
                Side[i] = new Vector2(-f.Y, f.X);
                Spine[i] = new Vector2(p.X, p.Y);
                Depth[i] = p.Z;
                Arc[i] = s * length;
                last = step;
                before = p;
            }
            Vector2 shift = center - new Vector2(sum.X, sum.Y);
            for (int i = 0; i < N; i++) {
                Spine[i] += shift;
                Depth[i] += z - sum.Z;
            }
            Unfold();
        }
        const float Steep = 1.1f;

        /// <summary>Lays the spine down with the point at `s` in one spot, and every slice turned by its own angle.</summary>
        public void Lay(Vector2 at, float s, float heading, float length, ReadOnlySpan<float> turn) {
            Length = length;
            for (int i = 0; i < N; i++) {
                float angle = heading + turn[i];
                var f = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                Forward[i] = f;
                Side[i] = new Vector2(-f.Y, f.X);
                Spine[i] = i == 0 ? Vector2.Zero : Spine[i - 1] - (f + Forward[i - 1]) * (0.5f * (At[i] - At[i - 1]) * length);
                Arc[i] = At[i] * length;
            }
            float m = Index(s);
            int n = Math.Clamp((int)m, 0, N - 2);
            Vector2 shift = at - Vector2.Lerp(Spine[n], Spine[n + 1], m - n);
            for (int i = 0; i < N; i++) Spine[i] += shift;
        }

        /// <summary>Lays the spine down with its middle in one spot and both halves bent the same way.</summary>
        /// <param name="toward">Where both ends go when `bend` is 1. The front starts out on its left, or on its right when `flip` is set.</param>
        public void Hinge(Vector2 middle, Vector2 toward, float length, float bend, bool flip) {
            Length = length;
            float hand = flip ? -1f : 1f, start = MathF.Atan2(toward.X * hand, -toward.Y * hand);
            for (int i = 0; i < N; i++) {
                float x = Math.Clamp((0.5f - At[i]) / 0.2f, -1f, 1f), angle = start - hand * bend * MathHelper.PiOver2 * x * (1.5f - 0.5f * x * x);
                var f = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                Forward[i] = f;
                Side[i] = new Vector2(-f.Y, f.X);
                Spine[i] = i == 0 ? Vector2.Zero : Spine[i - 1] - (f + Forward[i - 1]) * (0.5f * (At[i] - At[i - 1]) * length);
                Arc[i] = At[i] * length;
            }
            float m = Index(0.5f);
            int n = Math.Clamp((int)m, 0, N - 2);
            Vector2 shift = middle - Vector2.Lerp(Spine[n], Spine[n + 1], m - n);
            for (int i = 0; i < N; i++) Spine[i] += shift;
            Unfold();
        }

        /// <summary>Where the body curls away from the viewer, its slices turn faster than they move, and they would fold over each other.
        /// This spreads that turn along the body.</summary>
        void Unfold() {
            if (Girth <= 0f) return;
            bool folds = false;
            for (int i = 0; i < N - 1; i++) {
                Vector2 a = Side[i], b = Side[i + 1];
                _turn[i] = MathF.Atan2(a.X * b.Y - a.Y * b.X, Vector2.Dot(a, b));
                _most[i] = Vector2.Distance(Spine[i], Spine[i + 1]) * 0.6f / Girth;
                folds |= MathF.Abs(_turn[i]) > _most[i];
            }
            if (!folds) return;
            Array.Clear(_even);
            // Half of what doesn't fit goes toward each end.
            float carry = 0f;
            for (int i = 0; i < N - 1; i++) {
                float want = _turn[i] + carry, fits = Math.Clamp(want, -_most[i], _most[i]);
                carry = want - fits;
                _even[i] += fits * 0.5f;
            }
            carry = 0f;
            for (int i = N - 2; i >= 0; i--) {
                float want = _turn[i] + carry, fits = Math.Clamp(want, -_most[i], _most[i]);
                carry = want - fits;
                _even[i] += fits * 0.5f;
            }
            float off = 0f, mean = 0f;
            for (int i = 0; i < N - 1; i++) {
                off += _even[i] - _turn[i];
                mean += off / N;
            }
            off = -mean;
            for (int i = 0; i < N; i++) {
                (float sin, float cos) = MathF.SinCos(off);
                Vector2 n = Side[i];
                Side[i] = new Vector2(n.X * cos - n.Y * sin, n.X * sin + n.Y * cos);
                if (i < N - 1) off += _even[i] - _turn[i];
            }
        }

        /// <summary>Remembers the pose of a part of a body, which can be this one. `Ease` starts from there.</summary>
        public void Take(Body from, float start, float span) {
            float[] was = new float[N], deep = new float[N];
            for (int i = 0; i < N; i++) {
                float f = from.Index(start + span * At[i]);
                int k = Math.Clamp((int)f, 0, from.N - 2);
                Vector2 way = Vector2.Lerp(from.Forward[k], from.Forward[k + 1], f - k);
                was[i] = MathF.Atan2(way.Y, way.X);
                deep[i] = MathHelper.Lerp(from.Depth[k], from.Depth[k + 1], f - k);
            }
            _was = was;
            _deep = deep;
            _fresh = true;
        }
        /// <summary>Goes from the pose it took to the one it was just given. The point at `s` stays where it is.</summary>
        /// <param name="k">1 for the pose it took, down to 0.</param>
        public void Ease(float s, float k) {
            if (_was == null) return;
            if (_fresh) {
                _fresh = false;
                for (int i = 0; i < N; i++) {
                    float turn = _was[i] - MathF.Atan2(Forward[i].Y, Forward[i].X), last = i > 0 ? _was[i - 1] : 0f;
                    _was[i] = last + MathHelper.WrapAngle(turn - last);
                    _deep[i] -= Depth[i];
                }
            }
            if (k <= 0f) {
                _was = null;
                return;
            }
            float m = Index(s);
            int n = Math.Clamp((int)m, 0, N - 2);
            Vector2 pin = Vector2.Lerp(Spine[n], Spine[n + 1], m - n);
            for (int i = 0; i < N; i++) {
                (float sin, float cos) = MathF.SinCos(_was[i] * k);
                Vector2 f = Forward[i];
                Forward[i] = f = new Vector2(f.X * cos - f.Y * sin, f.X * sin + f.Y * cos);
                Side[i] = new Vector2(-f.Y, f.X);
                Depth[i] += _deep[i] * k;
                Spine[i] = i == 0 ? Vector2.Zero : Spine[i - 1] - (f + Forward[i - 1]) * (0.5f * (At[i] - At[i - 1]) * Length);
            }
            Vector2 shift = pin - Vector2.Lerp(Spine[n], Spine[n + 1], m - n);
            for (int i = 0; i < N; i++) Spine[i] += shift;
        }

        /// <summary>Moves the whole spine so that its back end sits on a point.</summary>
        public void Anchor(Vector2 p) {
            Vector2 d = p - Spine[N - 1];
            for (int i = 0; i < N; i++) Spine[i] += d;
        }
        public Vector3 On(Canvas c, float s, float t, float up) {
            Vector3 p = Map(s, t, up);
            return c.At(new Vector2(p.X, p.Y), p.Z);
        }
        /// <summary>Same as `On`, for what always faces the viewer, no matter how the body is rolled.</summary>
        public Vector3 Facing(Canvas c, float s, float t, float up) {
            Vector3 p = Place(s, t, up);
            return c.At(new Vector2(p.X, p.Y), p.Z);
        }

        /// <summary>The part of the body that counts as all of it. `Fission` narrows it down to one half.</summary>
        public float From, Span = 1f;
        float Index(float s) => MathF.Pow(MathF.Acos(Math.Clamp(1f - 2f * (From + Span * s), -1f, 1f)) / MathF.PI, 1f / Front) * (N - 1);
        /// <summary>Finds the point at `s` along the body and `t` across it, from -1 to 1. `up` goes from the bottom to the top of the body, also -1 to 1.</summary>
        public Vector3 Map(float s, float t, float up) {
            Vector2 p = Roll(s, t, up);
            return Place(s, p.X, p.Y);
        }
        /// <summary>Goes from across and up on the body to across and up in the view.</summary>
        public Vector2 Roll(float s, float t, float up) {
            if (!_rolled) return new Vector2(t, up);
            float f = Index(s);
            int i = Math.Clamp((int)f, 0, N - 2);
            f -= i;
            float cos = MathHelper.Lerp(_cos[i], _cos[i + 1], f), sin = MathHelper.Lerp(_sin[i], _sin[i + 1], f);
            return new Vector2(t * cos + up * sin, up * cos - t * sin);
        }
        public Vector3 Place(float s, float t, float up) {
            float f = Index(s);
            int i = Math.Clamp((int)f, 0, N - 2);
            f -= i;
            float w = MathHelper.Lerp(Width[i], Width[i + 1], f);
            float x = MathHelper.Lerp(Spine[i].X, Spine[i + 1].X, f) + Side[i].X * w * t;
            float y = MathHelper.Lerp(Spine[i].Y, Spine[i + 1].Y, f) + Side[i].Y * w * t;
            return new Vector3(x, y, MathHelper.Lerp(Depth[i], Depth[i + 1], f) + up * w * Flatness);
        }
        /// <summary>How far across the body a point is: 0 on the spine, 1 on the edge, and more outside. It looks around `s`.</summary>
        public float Across(Vector2 p, float s) {
            int at = (int)Index(s), best = at;
            float least = float.MaxValue;
            for (int i = Math.Max(at - N / 4, 0); i < Math.Min(at + N / 4, N); i++) {
                float d = Vector2.DistanceSquared(Spine[i], p);
                if (d < least) (least, best) = (d, i);
            }
            return MathF.Sqrt(least) / MathF.Max(Width[best], 1f);
        }
        public float WidthAt(float s) {
            float f = Index(s);
            int i = Math.Clamp((int)f, 0, N - 2);
            return MathHelper.Lerp(Width[i], Width[i + 1], f - i);
        }
        /// <summary>Same as `On`, for something with a radius that has to stay under the skin. The radius shrinks where the body is too thin for it.</summary>
        public Vector3 Within(Canvas c, float s, float t, float up, ref float r) {
            float w = WidthAt(s);
            r = MathF.Min(r, w * 0.8f);
            float room = MathF.Max(0.96f - r / MathF.Max(w, 0.01f), 0f), l = MathF.Sqrt(t * t + up * up);
            float k = l > room ? room / l : 1f;
            return On(c, s, t * k, up * k);
        }
        public Vector2 ForwardAt(float s) => Forward[Math.Clamp((int)(Index(s)), 0, N - 1)];
        public Vector2 SideAt(float s) => Side[Math.Clamp((int)Index(s), 0, N - 1)];
        /// <summary>Thickness compared to the width.</summary>
        public float Flatness = 0.75f;

        /// <param name="roll">How far the pattern is turned around the body, on top of what `Twist` does.</param>
        /// <param name="to">Where to stop, for a part of the body.</param>
        /// <param name="front">How much more light the front bends, where another body goes on from there.</param>
        public void Skin(Canvas c, Kind kind, in Ink ink, float path, float density, float detail, float roll, float pattern = 0f, float to = 1f, float front = 1f) {
            if (Girth <= 0f) foreach (float w in Width) Girth = MathF.Max(Girth, w);
            Detail = detail;
            Turn = roll;
            bool rolls = kind is Kind.Ciliate or Kind.Bare, opens = kind == Kind.Bare && Left != null;
            float stretch = Rest > 0f ? Rest / Length : 1f;
            Color color = ink.WithAlpha(pattern);
            var p = new Vector4(path, density * ink.Strength, detail, roll);
            // Where the slices fan out, the two triangles of a quad would shade so differently that lines show up.
            float fan = 0f;
            for (int i = N / 10; i < N * 9 / 10; i++) fan = MathF.Max(fan, Vector2.Distance(Side[i], Side[i + 1]) * Width[i] / MathF.Max(Vector2.Distance(Spine[i], Spine[i + 1]), 0.01f));
            int strips = fan > 0.3f ? 8 : 1;
            Vector3 a = c.At(Spine[0], Depth[0]);
            for (int i = 0; i < N - 1 && At[i] < to; i++) {
                // Steps come from the spine rather than the camera, so a body across the seam of the world stays whole.
                Vector3 b = a + new Vector3(Spine[i + 1] - Spine[i], Depth[i + 1] - Depth[i]);
                p.W = roll - (rolls ? _roll[i] : 0f);
                Vector2 change = rolls ? new Vector2(0f, _roll[i] - _roll[i + 1]) : default;
                Color far = color;
                if (opens) {
                    p.Z = Left[i];
                    change.X = Left[i + 1] - Left[i];
                    color = ink.WithAlpha(Right[i]);
                    far = ink.WithAlpha(Right[i + 1]);
                }
                c.Tube(kind, a, b, Side[i], Side[i + 1], Width[i], Width[i + 1], Origin + Arc[i] * stretch, Origin + Arc[i + 1] * stretch, rolls ? Girth : At[i], rolls ? Girth : At[i + 1], color, p with { X = path * Front(At[i]) }, 1f, 1f, change, far, strips, Front(At[i + 1]) / Front(At[i]));
                a = b;
            }
            float Front(float s) => MathHelper.Lerp(front, 1f, MathF.Min(s / 0.3f, 1f));
        }

        /// <summary>Hair all around the outline, between two points along the body.</summary>
        public void Cilia(Canvas c, in Ink ink, float hair, float spacing, float waveLength, float speed, float swing, float opacity, float halfWidth = 0.11f, float from = 0f, float to = 1f, float lift = 0f) {
            from = From + Span * from;
            to = From + Span * to;
            Color color = ink.WithAlpha(1f);
            var o = new Vector3(c.At(Spine[0], 0f).X - Spine[0].X, c.At(Spine[0], 0f).Y - Spine[0].Y, 0f);
            float depth0 = c.At(Spine[0], 0f).Z;
            for (int side = -1; side <= 1; side += 2) {
                float arc = 0f;
                Vector2 lastRoot = default, lastNormal = default;
                bool started = false;
                float lastOpacity = 0f;
                for (int i = 0; i < N; i++) {
                    if (At[i] < from || At[i] > to) continue;
                    Vector2 root = Spine[i] + Side[i] * (Width[i] * 0.97f * side);
                    int prev = Math.Max(i - 1, 0), next = Math.Min(i + 1, N - 1);
                    Vector2 along = Spine[next] + Side[next] * (Width[next] * side) - Spine[prev] - Side[prev] * (Width[prev] * side);
                    Vector2 normal = new Vector2(along.Y, -along.X) * side;
                    if (normal.LengthSquared() > 1e-8f) normal.Normalize();
                    if (Vector2.Dot(normal, Side[i] * side) < -0.2f) normal = -normal;
                    // Hair that leans past the end of the strip would be cut off, so it fades out before that.
                    bool open = (from > 0f && (i == 0 || At[i - 1] < from)) || (to < 1f && (i == N - 1 || At[i + 1] > to));
                    float strength = open ? 0f : opacity * ink.Strength;
                    if (started) {
                        float step = Vector2.Distance(root, lastRoot);
                        float z = Depth[i] + depth0 + lift;
                        float phase0 = arc / waveLength * MathHelper.TwoPi - c.Time * speed, phase1 = (arc + step) / waveLength * MathHelper.TwoPi - c.Time * speed;
                        Hair(c, color, o, lastRoot, root, lastNormal, normal, z, arc, arc + step, phase0, phase1, hair, spacing, swing, lastOpacity, strength, halfWidth);
                        arc += step;
                    }
                    started = true;
                    lastRoot = root;
                    lastNormal = normal;
                    lastOpacity = strength;
                }
            }
        }
        public static void Hair(Canvas c, Color color, Vector3 o, Vector2 a, Vector2 b, Vector2 na, Vector2 nb, float z, float arcA, float arcB, float phaseA, float phaseB, float hair, float spacing, float swing, float opacityA, float opacityB, float halfWidth) {
            Vector2 at = a + na * hair, bt = b + nb * hair;
            opacityA *= c.Fade;
            opacityB *= c.Fade;
            c.G.Quad(Kind.Fringe,
                new SpecimenVertex(new Vector3(o.X + a.X, o.Y + a.Y, z), new Vector4(arcA, 0f, spacing, hair), color, new Vector4(phaseA, opacityA, swing, halfWidth)),
                new SpecimenVertex(new Vector3(o.X + b.X, o.Y + b.Y, z), new Vector4(arcB, 0f, spacing, hair), color, new Vector4(phaseB, opacityB, swing, halfWidth)),
                new SpecimenVertex(new Vector3(o.X + at.X, o.Y + at.Y, z), new Vector4(arcA, 1f, spacing, hair), color, new Vector4(phaseA, opacityA, swing, halfWidth)),
                new SpecimenVertex(new Vector3(o.X + bt.X, o.Y + bt.Y, z), new Vector4(arcB, 1f, spacing, hair), color, new Vector4(phaseB, opacityB, swing, halfWidth)));
        }
    }
}
