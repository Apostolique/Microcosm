using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;

namespace GameProject {
    /// <summary>Small round views for the settings: what's under the microscope in every light, and a picture of every sample.</summary>
    public sealed class Previews : IDisposable {
        public Previews(GraphicsDevice gd, Renderer like) {
            _gd = gd;
            _renderer = new Renderer(like);
            _canvas = new Canvas(_renderer);
        }

        /// <summary>Every light side by side, in the order of `Optics`.</summary>
        public RenderTarget2D Lights;
        /// <summary>The same for every sample.</summary>
        public readonly RenderTarget2D[] Samples = new RenderTarget2D[3];

        /// <summary>For while nobody looks. What's under the microscope needs a new picture after that, and the rest doesn't move.</summary>
        public void Rest(World world) {
            _frame = 0;
            _built = false;
            _seen[(int)world.Sample] = false;
        }

        /// <param name="split">Spreads an update over two frames, for a slow device.</param>
        public void Draw(World world, Microscope scope, Func<Sample, World> find, int size, bool split) {
            if (size != _size) {
                Free();
                _size = size;
                _built = false;
            }
            // One thing per frame, so that opening the settings doesn't make a frame late. The pictures wait for the first lights.
            int next = _frame > 6 && _frame % 4 == 0 ? Array.IndexOf(_seen, false) : -1;
            if (next >= 0) {
                World w = find((Sample)next);
                Organism star = w.Organisms.Find(o => w.Sample switch { Sample.Pond => o is Volvox, Sample.Sea => o is Noctiluca, _ => o is Tardigrade });
                _eye.Position = star?.Center ?? w.Organisms[0].Center;
                _eye.Focus = star?.CenterZ ?? 0f;
                _eye.View = (star?.GoodView ?? 400f) * 1.1f;
                Build(w);
                Finish(ref Samples[next], w);
                _seen[next] = true;
                _built = false;
            } else if (_built) {
                Finish(ref Lights, world);
                _built = false;
            } else {
                _eye.Position = scope.Position;
                _eye.Focus = scope.Focus;
                _eye.View = MathF.Max(scope.View * 0.85f, Microscope.MinView);
                Build(world);
                if (split) _built = true;
                else Finish(ref Lights, world);
            }
            _frame++;
        }
        /// <summary>
        /// Draws a bit of everything in every light where nobody sees it. A browser stops for a moment the first time it
        /// gets a shader, so that's better done before there's something to watch.
        /// </summary>
        public void Warm(World w) {
            _size = 64;
            Build(w);
            for (int k = 0; k < Geometry.KindCount; k++) {
                if ((Kind)k == Kind.Amoeba) _renderer.Amoebas.Add(new Renderer.AmoebaShape { Nodes = new Vector4[14], Vertex = _renderer.Geometry.VertexCount });
                _renderer.Geometry.Quad((Kind)k, (1 << Geometry.LayerCount) - 1, default, default, default, default);
            }
            Finish(ref Lights, w);
            Free();
        }

        /// <summary>The square to show of a picture. The edges are left out, since the blur mixes them with the light next to them.</summary>
        public static RectangleF Part(Texture2D all, int light) {
            float edge = all.Height * 0.04f;
            return new RectangleF(all.Height * light + edge, edge, all.Height - edge * 2f, all.Height - edge * 2f);
        }

        void Build(World w) {
            _eye.Sample = w.Sample;
            _canvas.Begin(_eye, _size, _size, w.Time);
            w.Draw(_canvas);
        }
        void Finish(ref RenderTarget2D target, World w) {
            target ??= new RenderTarget2D(_gd, _size * Renderer.Lights, _size);
            _renderer.DrawAll(_eye, target, w.Time);
            _gd.SetRenderTarget(null);
        }

        void Free() {
            Lights?.Dispose();
            Lights = null;
            for (int i = 0; i < Samples.Length; i++) {
                Samples[i]?.Dispose();
                Samples[i] = null;
                _seen[i] = false;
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
        readonly bool[] _seen = new bool[3];
        int _size, _frame;
        bool _built;
    }
}
