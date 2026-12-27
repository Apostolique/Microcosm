using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>Finds what's under a finger. While a canvas has one, it measures shapes instead of drawing them, so whatever can be seen can be tapped.</summary>
    public sealed class Probe {
        /// <param name="slack">How far off a tap can be, in micrometers.</param>
        /// <param name="view">How many micrometers fit across the short side of the screen.</param>
        /// <param name="cone">Blur diameter in micrometers for each micrometer out of focus.</param>
        public Probe(float slack, float view, float cone) {
            _slack = slack;
            _view = view;
            _cone = cone;
        }

        /// <summary>0 when the tap is right on it and it's sharp, and more the farther or the blurrier it is.</summary>
        public float Cost { get; private set; }
        /// <summary>How far that part is from the focal plane.</summary>
        public float Z { get; private set; }
        public bool Hit => Cost < float.MaxValue;

        /// <param name="small">For something there's a lot of. The tap has to be right on it, and it can't be too blurry to see.</param>
        public void Start(bool small = false) {
            Cost = float.MaxValue;
            _reach = _slack * (small ? 0.3f : 1f);
            _least = small ? 0.07f : 0.05f;
        }

        /// <param name="gap">How far its edge is from the tap. It's negative inside.</param>
        /// <param name="thick">Half of how wide it is, which decides how fast it fades when it's out of focus.</param>
        void Touch(float gap, float z, float thick) {
            float blur = MathF.Abs(z) * _cone;
            if (thick < blur * _least) return;
            gap = MathF.Max(gap - MathF.Min(blur * 0.4f, _view * 0.02f), 0f);
            // This way around, a shape without a size (NaN) counts as a miss.
            if (!(gap <= _reach)) return;
            float cost = gap / _reach + blur / _view * 14f;
            if (cost >= Cost) return;
            Cost = cost;
            Z = z;
        }

        /// <summary>Same corners as `Geometry.Quad`. The tap is at 0, 0.</summary>
        public void Quad(Kind kind, in SpecimenVertex a, in SpecimenVertex b, in SpecimenVertex c, in SpecimenVertex d) {
            // Hair and light stay close to what they belong to.
            if (kind is Kind.Fringe or Kind.Glow or Kind.Amoeba) return;
            bool flat = kind is Kind.Blob or Kind.Clump or Kind.Desmid or Kind.Bladder or Kind.Star;
            // What faded away can't be tapped. A tube bends more light the wider it is, so even a faint one shows.
            if (MathF.Max(MathF.Abs(a.P.X) + a.P.Y, MathF.Abs(b.P.X) + b.P.Y) < (flat ? 0.05f : 0.01f)) return;
            Vector2 pa = Flat(a), pb = Flat(b), pc = Flat(c), pd = Flat(d);
            if (flat) {
                // How far out the edge is, where 1 touches the sides of the quad.
                float edge = kind switch { Kind.Blob => 1f, Kind.Clump => 0.8f, _ => 0.93f };
                Vector2 middle = (pa + pd) * 0.5f, u = (pb - pa) * 0.5f, v = (pc - pa) * 0.5f;
                float uu = u.LengthSquared(), vv = v.LengthSquared();
                if (uu < 1e-9f || vv < 1e-9f) return;
                float x = -Vector2.Dot(middle, u) / uu, y = -Vector2.Dot(middle, v) / vv, r = MathF.Sqrt(x * x + y * y);
                float slope = r > 1e-4f ? MathF.Sqrt(x * x / uu + y * y / vv) / r : 1f / MathF.Sqrt(MathF.Min(uu, vv));
                Touch((r - edge) / slope, (a.Position.Z + d.Position.Z) * 0.5f, MathF.Sqrt(MathF.Min(uu, vv)));
                return;
            }
            // A piece of a tube, or a strip of one. The spine is where the second coordinate is 0.
            Vector2 from = Spine(a, c), to = Spine(b, d), way = to - from;
            float length = way.LengthSquared(), t = length > 1e-9f ? Math.Clamp(-Vector2.Dot(from, way) / length, 0f, 1f) : 0f;
            float wide = MathHelper.Lerp(a.UV.W, b.UV.W, t);
            Touch((from + way * t).Length() - wide, MathHelper.Lerp(a.Position.Z, b.Position.Z, t), wide);
        }
        static Vector2 Flat(in SpecimenVertex v) => new(v.Position.X, v.Position.Y);
        static Vector2 Spine(in SpecimenVertex a, in SpecimenVertex c) {
            float across = c.UV.Y - a.UV.Y;
            return MathF.Abs(across) > 1e-6f ? Flat(a) - (Flat(c) - Flat(a)) * (a.UV.Y / across) : Flat(a);
        }

        /// <summary>The same sum of soft circles as `AmoebaPS`.</summary>
        public void Amoeba(Vector3 at, Vector4[] nodes) {
            float sum = 0f;
            foreach (Vector4 n in nodes) {
                if (n.Z >= 0.5f) sum += MathF.Exp(-(Vector2.Distance(new Vector2(-at.X, -at.Y), new Vector2(n.X, n.Y)) - n.Z) * 0.085f);
            }
            if (sum > 0f) Touch(-MathF.Log(sum) / 0.085f, at.Z, 20f);
        }

        readonly float _slack, _view, _cone;
        float _reach, _least;
    }
}
