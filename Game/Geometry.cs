using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GameProject {
    [StructLayout(LayoutKind.Sequential)]
    public struct SpecimenVertex : IVertexType {
        public Vector3 Position;
        public Vector4 UV;
        public Color Color;
        public Vector4 P;

        public SpecimenVertex(Vector3 position, Vector4 uv, Color color, Vector4 p) {
            Position = position;
            UV = uv;
            Color = color;
            P = p;
        }

        public static readonly VertexDeclaration Declaration = new(
            new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            new VertexElement(12, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 0),
            new VertexElement(28, VertexElementFormat.Color, VertexElementUsage.Color, 0),
            new VertexElement(32, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1)
        );
        readonly VertexDeclaration IVertexType.VertexDeclaration => Declaration;
    }

    /// <summary>Matches the techniques in `specimen.fx`.</summary>
    public enum Kind { Blob, Ciliate, Fringe, Filament, Spirogyra, Diatom, Clump, Desmid, Amoeba, Cells, Bladder, Leaf, Bare, Star, Glow }

    /// <summary>
    /// Collects the frame's quads. Each one goes in the index lists of the focus layers it touches, so a frame takes
    /// one vertex upload and at most one draw call per kind and per layer.
    /// </summary>
    public sealed class Geometry : IDisposable {
        public const int LayerCount = 5;
        public const int KindCount = (int)Kind.Glow + 1;
        const int MaxVertices = 524288;

        public Geometry(GraphicsDevice gd) {
            _gd = gd;
            for (int i = 0; i < _indices.Length; i++) _indices[i] = new int[1536];
        }

        /// <summary>Blur diameters where each layer sits. Layers 1 and 2 are the two sides of the focal plane at the same distance.</summary>
        public static readonly float[] Blur = [0f, 5f, 18f, 52f];

        public int VertexCount { get; private set; }
        /// <summary>Gets the quads instead of the screen while there's one.</summary>
        public Probe Probe;

        public static Vector4 LayerRange(int layer, float scale) => layer switch {
            0 => new Vector4(-1f, 0f, Blur[1] * scale, 0f),
            1 => new Vector4(0f, Blur[1] * scale, Blur[2] * scale, -1f),
            2 => new Vector4(0f, Blur[1] * scale, Blur[2] * scale, 1f),
            3 => new Vector4(Blur[1] * scale, Blur[2] * scale, Blur[3] * scale, 0f),
            _ => new Vector4(Blur[2] * scale, Blur[3] * scale, 1e9f, 0f),
        };

        /// <param name="halfView">From the center of the view to its edges, in micrometers.</param>
        public void Clear(float cocPerUm, float blurScale, Vector2 halfView) {
            _edge = halfView;
            VertexCount = 0;
            _uploaded = false;
            Array.Clear(_counts);
            _coc = cocPerUm;
            _b1 = Blur[1] * blurScale;
            _b2 = Blur[2] * blurScale;
            _b3 = Blur[3] * blurScale;
        }

        /// <summary>The corners go in a Z: a and b on one side, c and d on the other. Returns false once the frame is full.</summary>
        public bool Quad(Kind kind, in SpecimenVertex a, in SpecimenVertex b, in SpecimenVertex c, in SpecimenVertex d) {
            int mask = LayersOf(MathF.Min(MathF.Min(a.Position.Z, b.Position.Z), MathF.Min(c.Position.Z, d.Position.Z)), MathF.Max(MathF.Max(a.Position.Z, b.Position.Z), MathF.Max(c.Position.Z, d.Position.Z)));
            return Quad(kind, mask, a, b, c, d);
        }
        public bool Quad(Kind kind, int mask, in SpecimenVertex a, in SpecimenVertex b, in SpecimenVertex c, in SpecimenVertex d) {
            if (Outside(a.Position.X, b.Position.X, c.Position.X, d.Position.X, _edge.X) || Outside(a.Position.Y, b.Position.Y, c.Position.Y, d.Position.Y, _edge.Y)) return true;
            if (Probe != null) {
                Probe.Quad(kind, a, b, c, d);
                return true;
            }
            if (VertexCount + 4 > MaxVertices) return false;
            if (VertexCount + 4 > _vertices.Length) Array.Resize(ref _vertices, _vertices.Length * 2);
            int v = VertexCount;
            _vertices[v] = a;
            _vertices[v + 1] = b;
            _vertices[v + 2] = c;
            _vertices[v + 3] = d;
            VertexCount += 4;
            for (int layer = 0; layer < LayerCount; layer++) {
                if ((mask & (1 << layer)) != 0) Append((int)kind * LayerCount + layer, v);
            }
            return true;
        }

        /// <summary>Big things have most of their quads out of view, and those would fill the frame.</summary>
        static bool Outside(float a, float b, float c, float d, float edge) => a > edge && b > edge && c > edge && d > edge || a < -edge && b < -edge && c < -edge && d < -edge;

        /// <summary>The layers that something between two distances from the focal plane can show up in.</summary>
        public int LayersOf(float zMin, float zMax) {
            float a = zMin * _coc, b = zMax * _coc;
            float near = a > 0f ? a : (b < 0f ? -b : 0f);
            float far = MathF.Max(MathF.Abs(a), MathF.Abs(b));
            int mask = 0;
            if (near < _b1) mask |= 1;
            if (a < 0f && near < _b2) mask |= 2;
            if (b > 0f && near < _b2) mask |= 4;
            if (far > _b1 && near < _b3) mask |= 8;
            if (far > _b2) mask |= 16;
            return mask;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void Append(int list, int v) {
            int n = _counts[list];
            int[] target = _indices[list];
            if (n + 6 > target.Length) {
                Array.Resize(ref target, target.Length * 2);
                _indices[list] = target;
            }
            target[n] = v;
            target[n + 1] = v + 1;
            target[n + 2] = v + 2;
            target[n + 3] = v + 2;
            target[n + 4] = v + 1;
            target[n + 5] = v + 3;
            _counts[list] = n + 6;
        }

        public void Upload() {
            if (VertexCount == 0 || _uploaded) return;
            _uploaded = true;
            if (_vb == null || _vb.VertexCount < VertexCount) {
                _vb?.Dispose();
                _vb = new DynamicVertexBuffer(_gd, SpecimenVertex.Declaration, _vertices.Length, BufferUsage.WriteOnly);
            }
            _vb.SetData(_vertices, 0, VertexCount, SetDataOptions.Discard);

            int total = 0;
            for (int i = 0; i < _counts.Length; i++) {
                _starts[i] = total;
                total += _counts[i];
            }
            if (_merged.Length < total) _merged = new int[Math.Max(total, _merged.Length * 2)];
            for (int i = 0; i < _counts.Length; i++) Array.Copy(_indices[i], 0, _merged, _starts[i], _counts[i]);
            if (_ib == null || _ib.IndexCount < total) {
                _ib?.Dispose();
                _ib = new DynamicIndexBuffer(_gd, IndexElementSize.ThirtyTwoBits, _merged.Length, BufferUsage.WriteOnly);
            }
            _ib.SetData(_merged, 0, total, SetDataOptions.Discard);
        }

        public bool Has(Kind kind, int layer) => _counts[(int)kind * LayerCount + layer] > 0;
        public void Bind() {
            _gd.SetVertexBuffer(_vb);
            _gd.Indices = _ib;
        }
        public void Draw(Kind kind, int layer) {
            int list = (int)kind * LayerCount + layer;
            _gd.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, _starts[list], _counts[list] / 3);
        }
        /// <summary>Draws the quad that starts at a vertex, for the kinds that need parameters of their own.</summary>
        public void DrawOne(Kind kind, int layer, int vertex) {
            int list = (int)kind * LayerCount + layer;
            for (int i = 0; i < _counts[list]; i += 6) {
                if (_indices[list][i] == vertex) {
                    _gd.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, _starts[list] + i, 2);
                    return;
                }
            }
        }

        public void Dispose() {
            _vb?.Dispose();
            _ib?.Dispose();
        }

        readonly GraphicsDevice _gd;
        SpecimenVertex[] _vertices = new SpecimenVertex[8192];
        readonly int[][] _indices = new int[KindCount * LayerCount][];
        readonly int[] _counts = new int[KindCount * LayerCount];
        readonly int[] _starts = new int[KindCount * LayerCount];
        int[] _merged = new int[16384];
        DynamicVertexBuffer _vb;
        DynamicIndexBuffer _ib;
        bool _uploaded;
        float _coc, _b1, _b2, _b3;
        Vector2 _edge;
    }
}
