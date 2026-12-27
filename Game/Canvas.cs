using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>What the organisms draw with. Positions are in micrometers, relative to the center of the view, with the depth relative to the focal plane.</summary>
    public sealed class Canvas {
        public Canvas(Renderer renderer) {
            _renderer = renderer;
            G = renderer.Geometry;
        }

        public readonly Geometry G;
        public float Time;
        /// <summary>Pixels per micrometer, on a 1080p screen, so details drop out at the same zoom whatever the resolution.</summary>
        public float Detail;
        public Vector2 Camera;
        public Vector2 HalfView;
        /// <summary>How many micrometers fit across the short side of the screen.</summary>
        public float Span { get; private set; }
        /// <summary>Depth of the focal plane.</summary>
        public float Focus => _focus;
        /// <summary>1 to draw things as they are, 0 to leave them out.</summary>
        public float Fade = 1f;

        public void Begin(Microscope scope, int width, int height, float time) {
            Time = time;
            Span = scope.View;
            _ppm = scope.PixelsPerUm(Math.Min(width, height));
            Detail = scope.PixelsPerUm(1080f);
            Camera = scope.Position;
            Around(Camera, Vector2.Zero);
            _focus = scope.Focus + scope.Rack;
            HalfView = new Vector2(width, height) * 0.5f / _ppm;
            _cone = scope.Cone;
            G.Clear(_cone * _ppm, Renderer.BlurScale(Math.Min(width, height)), HalfView);
            _halfFrom = Geometry.Blur[1] * Renderer.BlurScale(Math.Min(width, height));
            _renderer.Amoebas.Clear();
        }
        /// <summary>Looks at a small part of what `Begin` with the same microscope shows, to find out what's there. Call `Lift` after that.</summary>
        /// <param name="slack">How far off the tap can be, in micrometers.</param>
        public Probe Lower(Microscope scope, int width, int height, float time, Vector2 at, float slack) {
            Begin(scope, width, height, time);
            Camera = at;
            Around(at, Vector2.Zero);
            HalfView = new Vector2(slack + scope.View * 0.02f);
            G.Clear(_cone * _ppm, Renderer.BlurScale(Math.Min(width, height)), HalfView);
            return G.Probe = new Probe(slack, scope.View, _cone);
        }
        public void Lift() => G.Probe = null;

        public bool Visible(Vector2 position, float radius, float z) => Sees(World.Delta(Camera, position), radius, z);
        /// <summary>Same as `Visible`, for something that's already relative to the camera.</summary>
        public bool Sees(Vector2 d, float radius, float z) {
            float margin = radius + MathF.Min(MathF.Abs(z - _focus) * _cone, 30f / Detail);
            return MathF.Abs(d.X) < HalfView.X + margin && MathF.Abs(d.Y) < HalfView.Y + margin;
        }
        /// <summary>Places what comes next around a center, so that something across the seam of the world stays whole.</summary>
        /// <param name="at">Where the center goes, relative to the camera.</param>
        public void Around(Vector2 center, Vector2 at) {
            _center = center;
            _at = at;
        }
        public Vector3 At(Vector2 position, float z) {
            Vector2 d = _at + World.Delta(_center, position);
            return new Vector3(d.X, d.Y, z - _focus);
        }

        /// <summary>The opposite of `At`.</summary>
        public Vector2 Where(Vector3 at, out float z) {
            z = at.Z + _focus;
            return _center + new Vector2(at.X, at.Y) - _at;
        }

        /// <summary>An ellipse with its long radius `rx` along `axis`.</summary>
        /// <param name="path">Optical path through the middle. Negative for watery insides like vacuoles.</param>
        /// <param name="rim">0 for a solid bead, 1 for a hollow shell.</param>
        /// <param name="mottle">How grainy it is, from 0 to 0.99.</param>
        /// <param name="hard">0 fades out toward the edge.</param>
        public void Blob(Vector3 at, float rx, float ry, Vector2 axis, in Ink ink, float path, float density, float rim = 0f, float mottle = 0f, int seed = 0, float hard = 1f) {
            // The optics react to the square of the path's slope, so it can't fade as much as the density.
            path *= Fade;
            density *= Fade;
            float smallest = 1.1f * PixelAt(at.Z);
            if (ry < smallest) {
                float fade = ry / smallest;
                path *= MathF.Sqrt(fade);
                density *= fade;
                ry = smallest;
                if (rx < smallest) {
                    fade = rx / smallest;
                    path *= MathF.Sqrt(fade);
                    density *= fade;
                    rx = smallest;
                }
                if (MathF.Abs(path) + density < 0.012f) return;
            }
            float grow = 1f + 1f / (_ppm * MathF.Min(rx, ry));
            if (MathF.Abs(at.X) - rx * grow > HalfView.X + 30f / Detail || MathF.Abs(at.Y) - rx * grow > HalfView.Y + 30f / Detail) return;
            Vector2 u = axis * rx * grow, v = new Vector2(-axis.Y, axis.X) * ry * grow;
            Color color = ink.WithAlpha(hard);
            var p = new Vector4(path, density * ink.Strength, rim, seed + mottle);
            int mask = G.LayersOf(at.Z, at.Z);
            G.Quad(Kind.Blob, mask,
                new SpecimenVertex(new Vector3(at.X - u.X - v.X, at.Y - u.Y - v.Y, at.Z), new Vector4(-grow, -grow, 0f, 0f), color, p),
                new SpecimenVertex(new Vector3(at.X + u.X - v.X, at.Y + u.Y - v.Y, at.Z), new Vector4(grow, -grow, 0f, 0f), color, p),
                new SpecimenVertex(new Vector3(at.X - u.X + v.X, at.Y - u.Y + v.Y, at.Z), new Vector4(-grow, grow, 0f, 0f), color, p),
                new SpecimenVertex(new Vector3(at.X + u.X + v.X, at.Y + u.Y + v.Y, at.Z), new Vector4(grow, grow, 0f, 0f), color, p));
        }
        /// <summary>Micrometers per pixel at a depth. What's out of focus is drawn in layers of half the size.</summary>
        float PixelAt(float z) => (1f + Math.Clamp(MathF.Abs(z) * _cone * _ppm / _halfFrom, 0f, 1f)) / _ppm;

        public void Bead(Vector3 at, float r, in Ink ink, float path, float density, float rim = 0f, float mottle = 0f, int seed = 0, float hard = 1f) =>
            Blob(at, r, r, Vector2.UnitX, ink, path, density, rim, mottle, seed, hard);

        /// <summary>A spot of light that the cell makes itself. It spreads out when it isn't in focus.</summary>
        public void Glow(Vector3 at, float r, Vector3 color, float strength) {
            float blur = MathF.Abs(at.Z) * _cone * 0.5f, wide = MathF.Max(MathF.Sqrt(r * r + blur * blur), 1.2f / _ppm);
            strength *= Fade * r * r / (wide * wide);
            wide *= 1.6f;
            if (strength < 0.002f || MathF.Abs(at.X) - wide > HalfView.X || MathF.Abs(at.Y) - wide > HalfView.Y) return;
            var tint = new Color(color.X, color.Y, color.Z, 1f);
            var p = new Vector4(strength, 0f, 0f, 0f);
            G.Quad(Kind.Glow, 1,
                new SpecimenVertex(new Vector3(at.X - wide, at.Y - wide, at.Z), new Vector4(-1f, -1f, 0f, 0f), tint, p),
                new SpecimenVertex(new Vector3(at.X + wide, at.Y - wide, at.Z), new Vector4(1f, -1f, 0f, 0f), tint, p),
                new SpecimenVertex(new Vector3(at.X - wide, at.Y + wide, at.Z), new Vector4(-1f, 1f, 0f, 0f), tint, p),
                new SpecimenVertex(new Vector3(at.X + wide, at.Y + wide, at.Z), new Vector4(1f, 1f, 0f, 0f), tint, p));
        }

        /// <summary>A square whose shader works in its own coordinates, going from -1 to 1.</summary>
        public int Plate(Kind kind, Vector3 at, float size, Vector2 axis, in Ink ink, Vector4 p, float tilt = 0f, float unit = 1f) {
            Vector2 u = axis * size, v = new Vector2(-axis.Y, axis.X) * size;
            Color color = ink.WithAlpha(1f);
            p.Y *= ink.Strength;
            int first = G.VertexCount;
            G.Quad(kind,
                new SpecimenVertex(new Vector3(at.X - u.X - v.X, at.Y - u.Y - v.Y, at.Z - tilt), new Vector4(-unit, -unit, size, 0f), color, p),
                new SpecimenVertex(new Vector3(at.X + u.X - v.X, at.Y + u.Y - v.Y, at.Z + tilt), new Vector4(unit, -unit, size, 0f), color, p),
                new SpecimenVertex(new Vector3(at.X - u.X + v.X, at.Y - u.Y + v.Y, at.Z - tilt), new Vector4(-unit, unit, size, 0f), color, p),
                new SpecimenVertex(new Vector3(at.X + u.X + v.X, at.Y + u.Y + v.Y, at.Z + tilt), new Vector4(unit, unit, size, 0f), color, p));
            return first;
        }

        public void Amoeba(Vector3 at, float size, in Ink ink, Vector4 p, Vector4[] nodes) {
            G.Probe?.Amoeba(at, nodes);
            int vertex = Plate(Kind.Amoeba, at, size, Vector2.UnitX, ink, p, 0f, size);
            if (G.VertexCount > vertex) _renderer.Amoebas.Add(new Renderer.AmoebaShape { Vertex = vertex, Nodes = nodes });
        }

        /// <summary>One straight piece of a tube. The arc lengths keep the pattern continuous from one piece to the next.</summary>
        /// <param name="change">What to add to the last two parameters at the second end.</param>
        /// <param name="far">The color at the second end, when it's another one.</param>
        /// <param name="thicker">How much more light the second end bends.</param>
        /// <param name="strips">How many quads go side by side. One is enough unless the tube turns sharply.</param>
        public void Tube(Kind kind, Vector3 a, Vector3 b, Vector2 normalA, Vector2 normalB, float widthA, float widthB, float arcA, float arcB, float alongA, float alongB, Color color, Vector4 p, float fadeA = 1f, float fadeB = 1f, Vector2 change = default, Color? far = null, int strips = 1, float thicker = 1f) {
            p.X *= Fade;
            p.Y *= Fade;
            Vector4 q = p;
            p.X *= fadeA;
            p.Y *= fadeA;
            q.X *= fadeB * thicker;
            q.Y *= fadeB;
            q.Z += change.X;
            q.W += change.Y;
            Color end = far ?? color;
            float pad = 1.2f / _ppm;
            // The shader widens what's thinner than a pixel, and a pixel can be twice as big out of focus.
            float least = 2.2f / _ppm;
            float wa = MathF.Max(widthA + pad, least), wb = MathF.Max(widthB + pad, least);
            for (int i = 0; i < strips; i++) {
                float t0 = 2f * i / strips - 1f, t1 = 2f * (i + 1) / strips - 1f;
                float a0 = wa * t0, a1 = wa * t1, b0 = wb * t0, b1 = wb * t1;
                G.Quad(kind,
                    new SpecimenVertex(new Vector3(a.X + normalA.X * a0, a.Y + normalA.Y * a0, a.Z), new Vector4(arcA, a0, alongA, widthA), color, p),
                    new SpecimenVertex(new Vector3(b.X + normalB.X * b0, b.Y + normalB.Y * b0, b.Z), new Vector4(arcB, b0, alongB, widthB), end, q),
                    new SpecimenVertex(new Vector3(a.X + normalA.X * a1, a.Y + normalA.Y * a1, a.Z), new Vector4(arcA, a1, alongA, widthA), color, p),
                    new SpecimenVertex(new Vector3(b.X + normalB.X * b1, b.Y + normalB.Y * b1, b.Z), new Vector4(arcB, b1, alongB, widthB), end, q));
            }
        }

        /// <summary>A thin thread through some points, like a flagellum.</summary>
        /// <param name="rest">Its length when the grain isn't stretched, for threads that change length. The points have to be evenly spaced.</param>
        public void Thread(ReadOnlySpan<Vector3> points, float width, float tipWidth, in Ink ink, float path, float density, float grain = 0f, float walls = 1e6f, bool capped = false, float rest = 0f) {
            Color color = ink.WithAlpha(grain);
            var p = new Vector4(path, density * ink.Strength, walls, 0.25f);
            float arc = 0f;
            Vector2 last = Normal(points[0], points[1]);
            for (int i = 0; i < points.Length - 1; i++) {
                Vector2 next = i + 2 < points.Length ? Normal(points[i], points[i + 2]) : Normal(points[i], points[i + 1]);
                float length = Vector2.Distance(new Vector2(points[i].X, points[i].Y), new Vector2(points[i + 1].X, points[i + 1].Y));
                float t0 = (float)i / (points.Length - 1), t1 = (float)(i + 1) / (points.Length - 1);
                bool pinned = rest > 0f;
                Tube(Kind.Filament, points[i], points[i + 1], last, next, MathHelper.Lerp(width, tipWidth, t0), MathHelper.Lerp(width, tipWidth, t1), pinned ? t0 * rest : arc, pinned ? t1 * rest : arc + length, t0, t1, color, p);
                arc += length;
                last = next;
            }
            if (capped) {
                Vector2 n0 = Normal(points[0], points[1]);
                Cap(points[0], new Vector2(-n0.Y, n0.X), width, ink, path, density, grain, walls);
                Cap(points[^1], new Vector2(last.Y, -last.X), tipWidth, ink, path, density, grain, walls);
            }
        }
        /// <summary>A round end for a tube, facing `dir`.</summary>
        public void Cap(Vector3 at, Vector2 dir, float width, in Ink ink, float path, float density, float grain = 0.9f, float walls = 1e6f) {
            var side = new Vector2(-dir.Y, dir.X);
            Color color = ink.WithAlpha(grain);
            var p = new Vector4(path, density * ink.Strength, walls, 0.25f);
            float x0 = 0f, w0 = width;
            for (int i = 1; i <= 4; i++) {
                float a = i / 4f * MathHelper.PiOver2;
                float x1 = MathF.Sin(a) * width, w1 = MathF.Max(MathF.Cos(a) * width, 0.02f);
                Tube(Kind.Filament, at + new Vector3(dir * x0, 0f), at + new Vector3(dir * x1, 0f), side, side, w0, w1, x0, x1, 0f, 1f, color, p);
                x0 = x1;
                w0 = w1;
            }
        }
        static Vector2 Normal(Vector3 a, Vector3 b) {
            float x = b.X - a.X, y = b.Y - a.Y;
            float l = MathF.Sqrt(x * x + y * y);
            return l > 1e-5f ? new Vector2(-y / l, x / l) : Vector2.UnitY;
        }

        readonly Renderer _renderer;
        Vector2 _center, _at;
        float _ppm, _focus, _cone, _halfFrom;
    }
}
