using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GameProject {
    /// <summary>Makes the tiling texture that gives everything its grain. r: soft clouds, g: fine clouds, b: round bumps, a: white noise.</summary>
    public static class Noise {
        const int Size = 256;

        public static Texture2D Create(GraphicsDevice gd) {
            float[] soft = Clouds(4, 5, 11);
            float[] fine = Clouds(16, 4, 23);
            float[] bumps = Bumps(26, 37);
            var rng = new Random(5);

            var level = new Color[Size * Size];
            for (int i = 0; i < level.Length; i++) {
                level[i] = new Color(ToByte(soft[i]), ToByte(fine[i]), ToByte(bumps[i]), (byte)rng.Next(256));
            }

            var texture = new Texture2D(gd, Size, Size, true, SurfaceFormat.Color);
            int size = Size;
            for (int mip = 0; mip < texture.LevelCount; mip++) {
                texture.SetData(mip, null, level, 0, size * size);
                if (size > 1) level = Halve(level, size);
                size = Math.Max(size / 2, 1);
            }
            return texture;
        }

        static byte ToByte(float v) => (byte)(Math.Clamp(v, 0f, 1f) * 255f);

        static Color[] Halve(Color[] src, int size) {
            int half = size / 2;
            var dst = new Color[half * half];
            for (int y = 0; y < half; y++) {
                for (int x = 0; x < half; x++) {
                    Color a = src[y * 2 * size + x * 2], b = src[y * 2 * size + x * 2 + 1];
                    Color c = src[(y * 2 + 1) * size + x * 2], d = src[(y * 2 + 1) * size + x * 2 + 1];
                    dst[y * half + x] = new Color((byte)((a.R + b.R + c.R + d.R) / 4), (byte)((a.G + b.G + c.G + d.G) / 4), (byte)((a.B + b.B + c.B + d.B) / 4), (byte)((a.A + b.A + c.A + d.A) / 4));
                }
            }
            return dst;
        }

        static float[] Clouds(int frequency, int octaves, int seed) {
            var result = new float[Size * Size];
            float amplitude = 1f;
            for (int o = 0; o < octaves; o++) {
                int cells = frequency << o;
                var rng = new Random(seed + o * 101);
                var lattice = new float[cells * cells];
                for (int i = 0; i < lattice.Length; i++) lattice[i] = (float)rng.NextDouble();
                for (int y = 0; y < Size; y++) {
                    float fy = (float)y * cells / Size;
                    int y0 = (int)fy;
                    float ty = Smooth(fy - y0);
                    int y1 = (y0 + 1) % cells;
                    for (int x = 0; x < Size; x++) {
                        float fx = (float)x * cells / Size;
                        int x0 = (int)fx;
                        float tx = Smooth(fx - x0);
                        int x1 = (x0 + 1) % cells;
                        float top = MathHelper.Lerp(lattice[y0 * cells + x0], lattice[y0 * cells + x1], tx);
                        float bottom = MathHelper.Lerp(lattice[y1 * cells + x0], lattice[y1 * cells + x1], tx);
                        result[y * Size + x] += MathHelper.Lerp(top, bottom, ty) * amplitude;
                    }
                }
                amplitude *= 0.55f;
            }
            return Stretch(result);
        }

        static float[] Bumps(int cells, int seed) {
            var rng = new Random(seed);
            var points = new Vector3[cells * cells];
            for (int i = 0; i < points.Length; i++) points[i] = new Vector3((float)rng.NextDouble(), (float)rng.NextDouble(), 0.35f + 0.65f * (float)rng.NextDouble());
            var result = new float[Size * Size];
            for (int y = 0; y < Size; y++) {
                for (int x = 0; x < Size; x++) {
                    float fx = (float)x * cells / Size, fy = (float)y * cells / Size;
                    int cx = (int)fx, cy = (int)fy;
                    float best = 0f;
                    for (int j = -1; j <= 1; j++) {
                        for (int i = -1; i <= 1; i++) {
                            Vector3 p = points[(cy + j + cells) % cells * cells + (cx + i + cells) % cells];
                            float dx = cx + i + p.X - fx, dy = cy + j + p.Y - fy;
                            float r = 0.62f * p.Z;
                            best = MathF.Max(best, MathF.Sqrt(MathF.Max(1f - (dx * dx + dy * dy) / (r * r), 0f)) * p.Z);
                        }
                    }
                    result[y * Size + x] = best;
                }
            }
            return result;
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>Spreads the values so that most of them fill 0 to 1.</summary>
        static float[] Stretch(float[] v) {
            double mean = 0, square = 0;
            foreach (float f in v) { mean += f; square += f * f; }
            mean /= v.Length;
            double deviation = Math.Sqrt(square / v.Length - mean * mean);
            for (int i = 0; i < v.Length; i++) v[i] = (float)((v[i] - mean) / (deviation * 4.4) + 0.5);
            return v;
        }
    }
}
