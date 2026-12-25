using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GameProject {
    /// <summary>Small round views for the settings: what's under the microscope in every light, and what's on every slide.</summary>
    public sealed class Previews : IDisposable {
        public Previews(GraphicsDevice gd, Renderer like) {
            _gd = gd;
            _renderer = new Renderer(like);
            _canvas = new Canvas(_renderer);
        }

        public readonly RenderTarget2D[] Lights = new RenderTarget2D[5], Samples = new RenderTarget2D[3];

        /// <summary>The next `Draw` starts over, since a lot can happen while nobody looks.</summary>
        public void Reset() {
            _frame = 0;
            Array.Clear(_seen);
        }

        /// <param name="find">Gets a sample, which can take a moment when it's the first time.</param>
        /// <param name="most">How many of them to draw per frame. They take turns.</param>
        public void Draw(World world, Microscope scope, Func<Sample, World> find, int size, int most) {
            if (size != _size) {
                Free();
                Reset();
                _size = size;
            }
            _frame++;

            _eye.Sample = world.Sample;
            _eye.Position = scope.Position;
            _eye.Focus = scope.Focus;
            _eye.View = MathF.Max(scope.View * 0.8f, Microscope.MinView);
            bool built = false, live = false;
            for (int k = 0; k < most; k++) {
                int i = _turn++ % (Lights.Length + 1);
                if (i == Lights.Length) {
                    live = true;
                    continue;
                }
                if (!built) Build(world);
                built = true;
                Shoot(ref Lights[i], (Optics)i, world);
            }

            // The slides that aren't under the microscope don't move, so once is enough.
            for (int i = 0; i < Samples.Length; i++) {
                bool here = i == (int)world.Sample;
                if (here ? !live : _seen[i] == 1 + (int)scope.NextOptics || _frame < 12 + i * 6) continue;
                World w = here ? world : find((Sample)i);
                Organism star = w.Organisms.Find(o => w.Sample switch { Sample.Pond => o is Volvox, Sample.Sea => o is Noctiluca, _ => o is Tardigrade });
                _eye.Sample = w.Sample;
                _eye.Position = star?.Center ?? w.Organisms[0].Center;
                _eye.Focus = star?.CenterZ ?? 0f;
                _eye.View = (star?.GoodView ?? 400f) * 1.05f;
                Build(w);
                Shoot(ref Samples[i], scope.NextOptics, w);
                _seen[i] = 1 + (int)scope.NextOptics;
            }
            _gd.SetRenderTarget(null);
        }
        /// <summary>
        /// Draws a bit of everything in every light where nobody sees it. A browser stops for a moment the first time it
        /// gets a shader, so that's better done before there's something to watch.
        /// </summary>
        public void Warm(World w) {
            _size = 64;
            _eye.Sample = w.Sample;
            Build(w);
            for (int k = 0; k < Geometry.KindCount; k++) {
                if ((Kind)k == Kind.Amoeba) _renderer.Amoebas.Add(new Renderer.AmoebaShape { Nodes = new Vector4[14], Vertex = _renderer.Geometry.VertexCount });
                _renderer.Geometry.Quad((Kind)k, (1 << Geometry.LayerCount) - 1, default, default, default, default);
            }
            for (int i = 0; i < Lights.Length; i++) Shoot(ref Lights[i], (Optics)i, w);
            _gd.SetRenderTarget(null);
            Free();
        }
        void Build(World w) {
            _canvas.Begin(_eye, _size, _size, w.Time);
            w.Draw(_canvas);
        }
        void Shoot(ref RenderTarget2D target, Optics optics, World w) {
            target ??= new RenderTarget2D(_gd, _size, _size);
            _eye.SetOptics(optics, true);
            _renderer.Draw(_eye, target, _size, _size, false, w.Time);
        }

        void Free() {
            foreach (RenderTarget2D[] all in new[] { Lights, Samples }) {
                for (int i = 0; i < all.Length; i++) {
                    all[i]?.Dispose();
                    all[i] = null;
                }
            }
        }
        public void Dispose() {
            Free();
            _renderer.Dispose();
        }

        readonly GraphicsDevice _gd;
        readonly Renderer _renderer;
        readonly Canvas _canvas;
        readonly Microscope _eye = new();
        readonly int[] _seen = new int[3];
        int _size, _frame, _turn;
    }
}
