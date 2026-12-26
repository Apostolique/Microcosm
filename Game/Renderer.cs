using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace GameProject {
    /// <summary>
    /// Draws the sample the way the light sees it. Each focus layer goes through the same steps: density and optical path,
    /// then what the optics make of them, then the blur for its distance, then into the light that reaches the camera.
    /// </summary>
    public sealed class Renderer : IDisposable {
        const int Taps = 25;
        /// <summary>Less blur than this, in pixels, and moving edges show the pixels they're made of. The discs read a source of half the size.</summary>
        const float LeastSoft = 0.95f, LeastDisc = 2.3f;

        public Renderer(GraphicsDevice gd, ContentManager content) : this(gd, content.Load<Effect>("specimen"), content.Load<Effect>("optics"), Noise.Create(gd)) {
            _owner = true;
        }
        /// <summary>Another one, for a picture of a different size.</summary>
        public Renderer(Renderer like) : this(like._gd, like._specimen, like._optics, like._noise) { }
        Renderer(GraphicsDevice gd, Effect specimen, Effect optics, Texture2D noise) {
            _gd = gd;
            Geometry = new Geometry(gd);
            _specimen = specimen;
            _optics = optics;
            _noise = noise;
            _specimen.Parameters["NoiseTex"].SetValue(_noise);
            _optics.Parameters["NoiseTex"].SetValue(_noise);

            _screen = new VertexBuffer(gd, VertexPositionTexture.VertexDeclaration, 4, BufferUsage.WriteOnly);
            _screen.SetData(new[] {
                new VertexPositionTexture(new Vector3(-1f, 1f, 0f), new Vector2(0f, 0f)),
                new VertexPositionTexture(new Vector3(1f, 1f, 0f), new Vector2(1f, 0f)),
                new VertexPositionTexture(new Vector3(-1f, -1f, 0f), new Vector2(0f, 1f)),
                new VertexPositionTexture(new Vector3(1f, -1f, 0f), new Vector2(1f, 1f)),
            });

            (_disc, _discMix) = DiscKernel();
            _soft = SoftKernel();
        }

        public Geometry Geometry { get; }
        public readonly List<AmoebaShape> Amoebas = [];

        public struct AmoebaShape {
            public int Vertex;
            public Vector4[] Nodes;
        }

        public static float BlurScale(int shortSide) => shortSide / 1080f;

        public void Draw(Microscope scope, RenderTarget2D output, int width, int height, bool stretched, float time) {
            Resize(width, height);
            int side = Math.Min(width, height);
            float ppm = scope.PixelsPerUm(side);
            float blurScale = BlurScale(side);
            bool adds = scope.Optics is Optics.Darkfield or Optics.Fluorescence or Optics.Phase;

            Geometry.Upload();
            _gd.DepthStencilState = DepthStencilState.None;
            _gd.RasterizerState = RasterizerState.CullNone;

            Look look = Look.For(scope.Optics, scope.Sample);
            _specimen.Parameters["ViewScale"].SetValue(new Vector2(2f * ppm / width, -2f * ppm / height));
            _specimen.Parameters["CocPerUm"].SetValue(scope.Cone * ppm);

            Set("LightColor", look.Light);
            Set("Haze", look.Haze);
            Set("Aspect", new Vector2(width, height) / side);
            // Adding up the steps keeps the clouds from jumping when the stage goes past the seam of the world.
            _moved += World.Delta(_stage, scope.Position);
            _stage = scope.Position;
            Set("Drift", _moved * 0.0004f + new Vector2(time * 0.0015f, 0f));
            Pass("Background", _light, null, BlendState.Opaque);

            BlendState combine = adds ? Over : Multiply;
            string resolve = scope.Optics.ToString();
            Set("Strength", look.Strength);
            Set("Lift", look.Lift);

            // Farthest first, though the order makes no difference to the result.
            for (int layer = Geometry.LayerCount - 1; layer >= 0; layer--) {
                bool empty = true;
                for (int k = 0; k < Geometry.KindCount && empty; k++) empty = !Geometry.Has((Kind)k, layer);
                if (empty) continue;

                RenderTarget2D density = layer == 0 ? _density : _halfDensity;
                DrawLayer(layer, density, blurScale);

                Set("Texel", new Vector2(1f / density.Width, 1f / density.Height));
                Set("UmPerPixel", height / (float)density.Height / ppm);
                Set("Defocus", look.Becke * (layer == 1 ? -1.6f : layer == 2 ? 1.6f : 0.8f));

                float halo = Math.Clamp(1.1f * ppm / blurScale, 2.5f, 9f) * blurScale;
                Set("HaloRadius", new Vector2(halo / width, halo / height));
                if (layer == 0) {
                    Pass(resolve, _sharp, density, BlendState.Opaque);
                    // Stronger objectives resolve more, though not enough to keep up with the magnification.
                    float soft = MathF.Max((0.85f + 0.14f * ppm / blurScale) * blurScale, LeastSoft);
                    Set("DiscRadius", new Vector2(soft / width, soft / height));
                    Pass("Soft", _light, _sharp, combine);
                    continue;
                }

                Pass(resolve, _halfA, density, BlendState.Opaque);
                if (layer <= 2) {
                    float r = MathF.Max(Geometry.Blur[1] * blurScale * 0.5f, LeastDisc);
                    Set("DiscRadius", new Vector2(r / width, r / height));
                    Pass("Disc", _light, _halfA, combine);
                } else {
                    float r = Geometry.Blur[layer - 1] * blurScale * 0.25f;
                    Convolve(_halfA, _halfB, _disc, _discMix, r * DiscEdge);
                    Pass("Copy", _light, _halfB, combine);
                }
            }

            if (Geometry.Has(Kind.Glow, 0)) {
                _gd.SetRenderTarget(_light);
                _gd.BlendState = BlendAdd;
                Geometry.Bind();
                _specimen.Parameters["GlowStrength"].SetValue(look.Glow);
                _specimen.Techniques[(int)Kind.Glow].Passes[0].Apply();
                Geometry.Draw(Kind.Glow, 0);
            }

            // Glare inside the objective.
            Pass("Copy", _halfB, _light, BlendState.Opaque);
            Pass("Copy", _smallA, _halfB, BlendState.Opaque);
            Convolve(_smallA, _smallB, _soft, new Vector4(1f, 0f, 0f, 0f), 34f * blurScale);

            Set("SecondTex", _smallB);
            Set("Texel", new Vector2(1f / width, 1f / height));
            Set("Exposure", look.Exposure);
            Set("Bloom", look.Bloom);
            Set("Saturation", look.Saturation);
            Set("Fringing", 0.006f);
            // The smoother stretch also softens what isn't an edge, which this gives back.
            Set("Sharpen", look.Sharpen + (stretched ? 0.9f : 0f));
            Set("Lamp", scope.Lamp * scope.Lamp * (1f - 0.72f * scope.Away));
            Set("Eyepiece", scope.Eyepiece ? 1f : 0f);
            Set("Iris", scope.Iris);
            Set("GrainAmount", look.Grain);
            int frame = (int)(time * 24f);
            Set("GrainOffset", new Vector2(Hash(frame), Hash(frame + 977)));
            Pass(stretched ? "StretchedCamera" : "Camera", output, _light, BlendState.Opaque);
        }

        /// <summary>
        /// Draws the same small view in every light, side by side. What's in the sample only gets drawn once, and a
        /// pass goes over all of them before the next one starts, so it costs about as much as one of them.
        /// </summary>
        /// <param name="output">As many squares wide as there are lights.</param>
        public void DrawAll(Microscope scope, RenderTarget2D output, float time) {
            int size = output.Height;
            Resize(output.Width, size, size);
            float ppm = scope.PixelsPerUm(size), blurScale = BlurScale(size);

            Geometry.Upload();
            _gd.DepthStencilState = DepthStencilState.None;
            _gd.RasterizerState = RasterizerState.CullNone;
            _specimen.Parameters["ViewScale"].SetValue(new Vector2(2f * ppm / size, -2f * ppm / size));
            _specimen.Parameters["CocPerUm"].SetValue(scope.Cone * ppm);
            for (int i = 0; i < Lights; i++) _looks[i] = Look.For((Optics)i, scope.Sample);

            Set("Aspect", Vector2.One);
            Set("Drift", scope.Position * 0.0004f + new Vector2(time * 0.0015f, 0f));
            _gd.SetRenderTarget(_light);
            _gd.BlendState = BlendState.Opaque;
            for (int i = 0; i < Lights; i++) {
                Square(i, size);
                Set("LightColor", _looks[i].Light);
                Set("Haze", _looks[i].Haze);
                Screen("Background");
            }

            float halo = Math.Clamp(1.1f * ppm / blurScale, 2.5f, 9f) * blurScale / size;
            Set("HaloRadius", new Vector2(halo));
            for (int layer = Geometry.LayerCount - 1; layer >= 0; layer--) {
                bool empty = true;
                for (int k = 0; k < Geometry.KindCount && empty; k++) empty = !Geometry.Has((Kind)k, layer);
                if (empty) continue;

                RenderTarget2D density = layer == 0 ? _density : _halfDensity, resolved = layer == 0 ? _sharp : _halfA;
                DrawLayer(layer, density, blurScale);
                Set("Texel", new Vector2(1f / density.Width, 1f / density.Height));
                Set("UmPerPixel", size / (float)density.Height / ppm);
                Set("SourceTex", density);
                _gd.SetRenderTarget(resolved);
                _gd.BlendState = BlendState.Opaque;
                for (int i = 0; i < Lights; i++) {
                    Square(i, resolved.Height);
                    Set("Strength", _looks[i].Strength);
                    Set("Lift", _looks[i].Lift);
                    Set("Defocus", _looks[i].Becke * (layer == 1 ? -1.6f : layer == 2 ? 1.6f : 0.8f));
                    Screen(Techniques[i]);
                }

                string blur = layer == 0 ? "Soft" : layer <= 2 ? "Disc" : "Copy";
                if (layer > 2) Convolve(_halfA, _halfB, _disc, _discMix, Geometry.Blur[layer - 1] * blurScale * 0.25f * DiscEdge);
                float r = layer == 0 ? MathF.Max((0.85f + 0.14f * ppm / blurScale) * blurScale, LeastSoft) : MathF.Max(Geometry.Blur[1] * blurScale * 0.5f, LeastDisc);
                Set("DiscRadius", new Vector2(r / output.Width, r / size));
                Set("SourceTex", layer > 2 ? _halfB : resolved);
                _gd.SetRenderTarget(_light);
                _gd.RasterizerState = Scissored;
                // The first ones take light away, and the ones after `Darkfield` add some.
                _gd.BlendState = Multiply;
                _gd.ScissorRectangle = new Rectangle(0, 0, (int)Optics.Darkfield * size, size);
                Screen(blur);
                _gd.BlendState = Over;
                _gd.ScissorRectangle = new Rectangle((int)Optics.Darkfield * size, 0, (Lights - (int)Optics.Darkfield) * size, size);
                Screen(blur);
                _gd.RasterizerState = RasterizerState.CullNone;
            }

            if (Geometry.Has(Kind.Glow, 0)) {
                _gd.SetRenderTarget(_light);
                _gd.BlendState = BlendAdd;
                Geometry.Bind();
                for (int i = 0; i < Lights; i++) {
                    Square(i, size);
                    _specimen.Parameters["GlowStrength"].SetValue(_looks[i].Glow);
                    _specimen.Techniques[(int)Kind.Glow].Passes[0].Apply();
                    Geometry.Draw(Kind.Glow, 0);
                }
            }

            Pass("Copy", _halfB, _light, BlendState.Opaque);
            Pass("Copy", _smallA, _halfB, BlendState.Opaque);
            Convolve(_smallA, _smallB, _soft, new Vector4(1f, 0f, 0f, 0f), 34f * blurScale);

            Set("SourceTex", _light);
            Set("SecondTex", _smallB);
            Set("Texel", new Vector2(1f / output.Width, 1f / size));
            Set("Aspect", Vector2.Zero);
            Set("Fringing", 0f);
            Set("Lamp", 1f);
            Set("Eyepiece", 0f);
            Set("Iris", Microscope.Open);
            int frame = (int)(time * 24f);
            Set("GrainOffset", new Vector2(Hash(frame), Hash(frame + 977)));
            _gd.SetRenderTarget(output);
            _gd.BlendState = BlendState.Opaque;
            _gd.RasterizerState = Scissored;
            for (int i = 0; i < Lights; i++) {
                _gd.ScissorRectangle = new Rectangle(i * size, 0, size, size);
                Set("Exposure", _looks[i].Exposure);
                Set("Bloom", _looks[i].Bloom);
                Set("Saturation", _looks[i].Saturation);
                Set("Sharpen", _looks[i].Sharpen);
                Set("GrainAmount", _looks[i].Grain);
                Screen("Camera");
            }
            _gd.RasterizerState = RasterizerState.CullNone;
        }
        void Square(int i, int size) => _gd.Viewport = new Viewport(i * size, 0, size, size);

        static float Hash(int n) => MathF.Abs(MathF.Sin(n * 12.9898f) * 43758.547f) % 1f;

        void DrawLayer(int layer, RenderTarget2D target, float blurScale) {
            _gd.SetRenderTarget(target);
            _gd.Clear(Color.Transparent);
            _gd.BlendState = BlendAdd;
            Geometry.Bind();
            _specimen.Parameters["LayerRange"].SetValue(Geometry.LayerRange(layer, blurScale));
            for (int k = 0; k < Geometry.KindCount; k++) {
                var kind = (Kind)k;
                if (kind == Kind.Glow || !Geometry.Has(kind, layer)) continue;
                EffectPass pass = _specimen.Techniques[k].Passes[0];
                if (kind == Kind.Amoeba) {
                    foreach (AmoebaShape a in Amoebas) {
                        _specimen.Parameters["Nodes"].SetValue(a.Nodes);
                        pass.Apply();
                        Geometry.DrawOne(kind, layer, a.Vertex);
                    }
                } else {
                    pass.Apply();
                    Geometry.Draw(kind, layer);
                }
            }
        }

        /// <summary>Blurs with a separable complex kernel. The radius is how far the taps reach, in pixels of the source.</summary>
        void Convolve(RenderTarget2D source, RenderTarget2D target, Vector4[] kernel, Vector4 mix, float radius) {
            bool small = source == _smallA;
            RenderTargetBinding[] middle = small ? _smallComplex : _halfComplex;
            float step = radius / (Taps / 2);
            Set("Kernel", kernel);
            Set("KernelMix", mix);

            Set("KernelStep", new Vector2(0f, step / source.Height));
            Set("SourceTex", source);
            _gd.SetRenderTargets(middle);
            _gd.BlendState = BlendState.Opaque;
            Screen("BokehFirst");

            Set("KernelStep", new Vector2(step / source.Width, 0f));
            Set("SourceTex", (Texture2D)middle[0].RenderTarget);
            Set("SecondTex", (Texture2D)middle[1].RenderTarget);
            Set("ThirdTex", (Texture2D)middle[2].RenderTarget);
            _gd.SetRenderTarget(target);
            Screen("BokehSecond");
        }

        void Pass(string technique, RenderTarget2D target, Texture2D source, BlendState blend) {
            _gd.SetRenderTarget(target);
            _gd.BlendState = blend;
            if (source != null) Set("SourceTex", source);
            Screen(technique);
        }
        void Screen(string technique) {
            _gd.SetVertexBuffer(_screen);
            _optics.Techniques[technique].Passes[0].Apply();
            _gd.DrawPrimitives(PrimitiveType.TriangleStrip, 0, 2);
        }

        void Set(string name, float v) => _optics.Parameters[name].SetValue(v);
        void Set(string name, Vector2 v) => _optics.Parameters[name].SetValue(v);
        void Set(string name, Vector3 v) => _optics.Parameters[name].SetValue(v);
        void Set(string name, Vector4 v) => _optics.Parameters[name].SetValue(v);
        void Set(string name, Vector4[] v) => _optics.Parameters[name].SetValue(v);
        void Set(string name, Texture2D v) => _optics.Parameters[name].SetValue(v);

        // Two component fit from Olli Niemitalo's circularly symmetric convolution filters. Each row is a, b, A, B.
        static readonly Vector4[] DiscFit = [
            new(0.886528f, 5.268909f, 0.411259f, -0.548794f),
            new(1.960518f, 1.558213f, 0.513282f, 4.561110f),
        ];
        /// <summary>The fit's disc ends at 1, while the kernel has to run past it to fade its ringing out.</summary>
        const float DiscEdge = 1.2f;

        static (Vector4[] Kernel, Vector4 Mix) DiscKernel() {
            var k = new Vector4[Taps];
            int n = Taps / 2;
            for (int i = 0; i < Taps; i++) {
                float x = (i - n) * DiscEdge / n;
                float x2 = x * x;
                float e0 = MathF.Exp(-DiscFit[0].X * x2), e1 = MathF.Exp(-DiscFit[1].X * x2);
                k[i] = new Vector4(e0 * MathF.Cos(DiscFit[0].Y * x2), e0 * MathF.Sin(DiscFit[0].Y * x2), e1 * MathF.Cos(DiscFit[1].Y * x2), e1 * MathF.Sin(DiscFit[1].Y * x2));
            }
            var mix = new Vector4(DiscFit[0].Z, DiscFit[0].W, DiscFit[1].Z, DiscFit[1].W);

            float total = 0f;
            foreach (Vector4 a in k) {
                foreach (Vector4 b in k) {
                    total += mix.X * (a.X * b.X - a.Y * b.Y) + mix.Y * (a.X * b.Y + a.Y * b.X);
                    total += mix.Z * (a.Z * b.Z - a.W * b.W) + mix.W * (a.Z * b.W + a.W * b.Z);
                }
            }
            float scale = 1f / MathF.Sqrt(total);
            for (int i = 0; i < Taps; i++) k[i] *= scale;
            return (k, mix);
        }
        static Vector4[] SoftKernel() {
            var k = new Vector4[Taps];
            float total = 0f;
            for (int i = 0; i < Taps; i++) {
                float x = (i - Taps / 2) / (Taps / 2f);
                k[i].X = MathF.Exp(-x * x * 4f);
                total += k[i].X;
            }
            for (int i = 0; i < Taps; i++) k[i] /= total;
            return k;
        }

        void Resize(int width, int height) => Resize(width, height, width);
        /// <param name="view">How wide the sample gets drawn, when the rest has room for more than one light.</param>
        void Resize(int width, int height, int view) {
            if (_light != null && _light.Width == width && _light.Height == height && _density.Width == view) return;
            DisposeTargets();
            int hw = Math.Max(width / 2, 1), hh = Math.Max(height / 2, 1);
            int sw = Math.Max(width / 8, 1), sh = Math.Max(height / 8, 1);
            _light = Target(width, height, RenderTargetUsage.PreserveContents);
            _density = Target(view, height);
            _sharp = Target(width, height);
            _halfDensity = Target(Math.Max(view / 2, 1), hh);
            _halfA = Target(hw, hh);
            _halfB = Target(hw, hh);
            _halfComplex = [Target(hw, hh), Target(hw, hh), Target(hw, hh)];
            _smallA = Target(sw, sh);
            _smallB = Target(sw, sh);
            _smallComplex = [Target(sw, sh), Target(sw, sh), Target(sw, sh)];
        }
        RenderTarget2D Target(int w, int h, RenderTargetUsage usage = RenderTargetUsage.DiscardContents) {
            var t = new RenderTarget2D(_gd, w, h, false, SurfaceFormat.HalfVector4, DepthFormat.None, 0, usage);
            _targets.Add(t);
            return t;
        }
        void DisposeTargets() {
            foreach (RenderTarget2D t in _targets) t.Dispose();
            _targets.Clear();
        }
        public void Dispose() {
            DisposeTargets();
            Geometry.Dispose();
            if (_owner) _noise.Dispose();
            _screen.Dispose();
        }

        static readonly BlendState BlendAdd = new() {
            ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.One,
            AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.One,
        };
        /// <summary>Adds the light, and lets through what the alpha says of what's already there.</summary>
        static readonly BlendState Over = new() {
            ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.SourceAlpha,
            AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.Zero,
        };
        static readonly BlendState Multiply = new() {
            ColorSourceBlend = Blend.DestinationColor, ColorDestinationBlend = Blend.Zero,
            AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.Zero,
        };

        static readonly RasterizerState Scissored = new() { CullMode = CullMode.None, ScissorTestEnable = true };

        public const int Lights = 5;
        static readonly string[] Techniques = Enum.GetNames<Optics>();
        readonly Look[] _looks = new Look[Lights];
        readonly bool _owner;
        Vector2 _stage, _moved;
        readonly GraphicsDevice _gd;
        readonly Effect _specimen, _optics;
        readonly Texture2D _noise;
        readonly VertexBuffer _screen;
        readonly Vector4[] _disc, _soft;
        readonly Vector4 _discMix;
        readonly List<RenderTarget2D> _targets = [];
        RenderTarget2D _light, _density, _sharp, _halfDensity, _halfA, _halfB, _smallA, _smallB;
        RenderTargetBinding[] _halfComplex, _smallComplex;
    }

    /// <summary>Lamp and camera settings for a kind of microscopy. Colors are linear.</summary>
    public readonly struct Look {
        public Vector3 Light { get; init; }
        public float Haze { get; init; }
        public float Strength { get; init; }
        public float Becke { get; init; }
        public float Exposure { get; init; }
        public float Bloom { get; init; }
        public float Saturation { get; init; }
        public float Sharpen { get; init; }
        public float Grain { get; init; }
        /// <summary>How much brighter pigments are than the background. Without it, everything takes the color of the water.</summary>
        public Vector3 Lift { get; init; }
        /// <summary>How much of the light that the cells make themselves can be seen next to the lamp.</summary>
        public float Glow { get; init; }

        /// <summary>Every sample has a lamp color of its own.</summary>
        public static Look For(Optics optics, Sample sample) {
            Look look = For(optics) with { Lift = Vector3.One };
            if (sample == Sample.Pond) return look;
            if (sample == Sample.Moss) {
                return optics switch {
                    Optics.Brightfield => look with { Light = new Vector3(0.66f, 0.59f, 0.42f) },
                    Optics.Dic => look with { Light = new Vector3(0.06f, 0.138f, 0.155f), Haze = 0.25f, Lift = new Vector3(2.1f, 1.65f, 1f) },
                    Optics.Darkfield => look with { Light = new Vector3(0.0018f, 0.0075f, 0.009f) },
                    _ => look,
                };
            }
            return optics switch {
                Optics.Brightfield => look with { Light = new Vector3(0.74f, 0.69f, 0.60f) },
                Optics.Dic => look with { Light = new Vector3(0.085f, 0.21f, 0.235f), Haze = 0.3f, Lift = new Vector3(2f, 1.25f, 1f) },
                _ => look,
            };
        }
        static Look For(Optics optics) => optics switch {
            Optics.Brightfield => new Look { Light = new Vector3(0.60f, 0.585f, 0.79f), Haze = 0.05f, Strength = 0.85f, Becke = 0.8f, Exposure = 1f, Bloom = 0.0f, Saturation = 1.1f, Sharpen = 0.5f, Grain = 0.022f, Glow = 0.35f },
            Optics.Dic => new Look { Light = new Vector3(0.105f, 0.262f, 0.36f), Haze = 0.14f, Strength = 1.7f, Becke = 0.2f, Exposure = 1f, Bloom = 0.03f, Saturation = 1.08f, Sharpen = 0.4f, Grain = 0.026f, Glow = 0.6f },
            Optics.Darkfield => new Look { Light = new Vector3(0.0016f, 0.0034f, 0.005f), Haze = 1.2f, Strength = 0.9f, Becke = 0f, Exposure = 1.1f, Bloom = 0.12f, Saturation = 1.1f, Sharpen = 0.3f, Grain = 0.032f, Glow = 1f },
            Optics.Phase => new Look { Light = new Vector3(0.030f, 0.056f, 0.29f), Haze = 0.16f, Strength = 0.9f, Becke = 0f, Exposure = 1f, Bloom = 0.05f, Saturation = 1.04f, Sharpen = 0.35f, Grain = 0.026f, Glow = 0.6f },
            _ => new Look { Light = new Vector3(0.0022f, 0.003f, 0.0008f), Haze = 1.2f, Strength = 0.8f, Becke = 0f, Exposure = 1.1f, Bloom = 0.16f, Saturation = 1.05f, Sharpen = 0.15f, Grain = 0.045f, Glow = 1f },
        };
    }
}
