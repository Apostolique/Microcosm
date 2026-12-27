using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Apos.Gui;
using Apos.Input;
using Apos.Shapes;
using GameProject.Audio;

namespace GameProject {
    public class GameRoot : Game {
        public GameRoot(DevOptions options = null) {
            _options = options ?? new DevOptions();
            _graphics = new GraphicsDeviceManager(this) {
                GraphicsProfile = GraphicsProfile.HiDef
            };
            IsMouseVisible = true;
            // It's made to be watched next to something else, and the default sleeps 20 ms every frame without the focus.
            InactiveSleepTime = TimeSpan.Zero;
            Content.RootDirectory = "Content";

            _settings = Store.Load("Settings.json", SettingsContext.Default.Settings);
        }

        protected override void Initialize() {
            Window.AllowUserResizing = true;
            Window.Title = "Microcosm";

            IsFixedTimeStep = _settings.IsFixedTimeStep;
            _graphics.SynchronizeWithVerticalRetrace = _settings.IsVSync && !_options.Uncapped;

            _settings.IsFullscreen = _settings.IsFullscreen || _settings.IsBorderless;

            RestoreWindow();
            if (_settings.IsFullscreen && _options.At == null) {
                ApplyFullscreenChange(false);
            }

            base.Initialize();
        }

        protected override void LoadContent() {
            _renderer = new Renderer(GraphicsDevice, Content);
            _canvas = new Canvas(_renderer);
            Rng.Seed(_options.Seed);
            if (_options.Sample != null || _options.Checking) _settings.Sample = _options.Sample ?? Sample.Pond;
            _world = Genesis.Create(_settings.Sample);
            _scope.Sample = _world.Sample;
            _batch = new ShapeBatch(GraphicsDevice);
            using (Stream ttf = TitleContainer.OpenStream("Content/Lato-Bold.ttf")) {
                var font = new ShapeFont(ttf);
                _hud = new Hud(_batch, font) { Visible = _options.Hud };
                _previews = new Previews(GraphicsDevice, _renderer);
                _notebook = new Notebook(GraphicsDevice, !_options.Checking);
                _panel = new Panel(this, font, _previews, _notebook);
            }
            _batch.Warmup(ShapeFeatures.Text);
            GuiHelper.ShapeBatch.Warmup(ShapeFeatures.Text | ShapeFeatures.Clips | ShapeFeatures.Gradients);
            _previews.Warm(_world);
            // Making these when the settings open would hold up a frame.
            for (int i = 0; i < _others.Length; i++) Slide((Sample)i);
            _operator = new Operator(_scope, _world, _hud, _canvas);
            _speaker = new Speaker(_sound);
            float next = 0f;
            for (float t = 0f; t < _options.Warp; t += 1f / 30f) {
                _world.Update(1f / 30f, _scope.Position, Vector2.Zero);
                if (!_options.Census || t < next) continue;
                Console.WriteLine(_world.Census());
                next += 120f;
            }
            if (_options.Tour > 0f) {
                WatchTour();
                Exit();
            } else if (_options.ShotFolder != null) {
                TakeShots();
                Exit();
            } else if (_options.Views.Length > 0) {
                Look(_options.Views[0]);
                _operator.TakeOver();
            }
            if (_options.Photo != null) {
                TakePhoto(1920, 1080);
                _saving.Wait();
                Exit();
            }

            if (!_options.Checking) {
                _hud.Visible = _settings.Captions;
                _scope.Eyepiece = _settings.Eyepiece;
                _operator.TourWhenIdle = _settings.AutoTour;
            }
        }

        protected override void UnloadContent() {
            _speaker.Dispose();
            _previews.Dispose();
            _notebook.Dispose();
            if (!_settings.IsFullscreen) {
                SaveWindow();
            }

            Save();

            base.UnloadContent();
        }

        protected override void Update(GameTime gameTime) {
            GuiHelper.UpdateSetup(gameTime);

            _device.Update((float)gameTime.ElapsedGameTime.TotalSeconds, GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);
            if (!_options.Checking) {
                _pace.Start(_device.Width, _device.Height, _device.Phone);
                _pace.Update((float)gameTime.ElapsedGameTime.TotalSeconds);
            }

            bool wasOpen = _panel.IsOpen, wasSynced = _settings.IsVSync;
            if (_panel.Update(gameTime, _device, _scope, _hud, _operator, _settings, Exit)) {
                _operator.TourWhenIdle = _settings.AutoTour;
                if (_settings.IsVSync != wasSynced) {
                    _graphics.SynchronizeWithVerticalRetrace = _settings.IsVSync;
                    _graphics.ApplyChanges();
                }
                Save();
            }

#if !BROWSER
            if (!wasOpen && _quit.Pressed())
                Exit();
            if (_toggleFullscreen.Pressed()) {
                ToggleFullscreen();
            }
            if (_toggleBorderless.Pressed() || _panel.FullscreenClicked) {
                _panel.FullscreenClicked = false;
                ToggleBorderless();
            }
#endif

            float dt = MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.05f);
            if (_panel.Busy) _operator.Wait(dt);
            else _operator.Update(dt, _device);
            if (!wasOpen && _nextSample.Pressed()) {
                _settings.Sample = (Sample)(((int)_settings.Sample + 1) % Panel.Samples.Length);
                Save();
            }
            ChangeSample();
            _scope.Aside = _panel.IsOpen || _hud.Help;
            _scope.Update(dt);
            long start = Stopwatch.GetTimestamp();
            if (!_operator.Paused) _world.Update(dt, _scope.Position, HalfView, _scope.Spot);
            _simulating += Stopwatch.GetTimestamp() - start;
            _hud.Update(dt, _operator.Caption);
            if (!wasOpen && _mute.Pressed()) {
                _settings.Volume = _settings.Volume > 0f ? 0f : 0.6f;
                _hud.Notice(_settings.Volume > 0f ? "Sound on" : "Sound off");
                Save();
            }
            if (_saving is { IsCompleted: true }) {
                _hud.Notice(_saving.IsFaulted ? "Couldn't save the picture" : _saved);
                _saving = null;
            }
            if (!wasOpen && _shutter.Pressed() || _panel.PhotoClicked) _snap = _saving == null && !_scope.Shut;
            _sound.Volume = _options.Checking ? 0f : _settings.Volume;
            _sound.Still = _operator.Paused;
            _sound.Hear(_world, _scope, HalfView);
            _speaker.Update();

            GuiHelper.UpdateCleanup();
            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime) {
            if (_snap) {
                _snap = false;
                TakePhoto(GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);
                _hud.Blink();
            }
            Preview();
            Render(null, GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight, _options.Checking ? _options.Scale : _pace.Scale);
            _panel.Draw(gameTime);

            base.Draw(gameTime);
        }

        Vector2 HalfView => Half(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);
        Vector2 Half(int width, int height) => new Vector2(width, height) * (0.5f / _scope.PixelsPerUm(Math.Min(width, height)));

        void Render(RenderTarget2D target, int width, int height, float scale = 1f, bool bare = false) {
            long start = Stopwatch.GetTimestamp();
            int w = Math.Max((int)(width * scale), 1), h = Math.Max((int)(height * scale), 1);
            _canvas.Begin(_scope, w, h, _world.Time);
            _world.Draw(_canvas);
            long built = Stopwatch.GetTimestamp();
            _renderer.Draw(_scope, target, w, h, w < width, _world.Time);
            if (target != null) _device.Update(0f, width, height);
            if (!bare) _hud.Draw(_scope, _device, _operator.Touring, false);
            _building += built - start;
            _submitting += Stopwatch.GetTimestamp() - built;
            if (_options.Bench) Report();
        }

        void Preview() {
            if (!_panel.IsOpen || _panel.IsBook) {
                _previews.Rest(_world);
                return;
            }
            int size = Math.Clamp((int)MathF.Ceiling(_panel.PreviewSize / 32f) * 32, 96, 384);
            _previews.Draw(_world, _scope, Slide, size, _device.Phone);
        }
        World Slide(Sample sample) => sample == _world.Sample ? _world : _others[(int)sample] ??= Genesis.Create(sample);

        /// <summary>
        /// Takes a picture for the notebook. For the ones that get saved, the view is drawn again with more pixels, whatever the screen has.
        /// </summary>
        void TakePhoto(int width, int height) {
            bool saves = _settings.SavePictures || _options.Photo != null;
            float grow = saves ? MathF.Max((_device.Phone ? 2560f : 3840f) / Math.Max(width, height), 1f) : 1f;
            int w = (int)MathF.Round(width * grow), h = (int)MathF.Round(height * grow);
            var pixels = new byte[w * h * 4];
            float away = _scope.Away;
            _scope.Away = 0f;
            Verdict verdict = _notebook.Judge(_world, _scope, Half(w, h), _operator.Subject);
            using (var target = new RenderTarget2D(GraphicsDevice, w, h, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents)) {
                Render(target, w, h, bare: true);
                GraphicsDevice.SetRenderTarget(null);
                target.GetData(pixels);
                if (verdict != null) Judged(verdict, pixels, w, h);
                if (saves && _hud.Visible) {
                    GraphicsDevice.SetRenderTarget(target);
                    _hud.Draw(_scope, _device, _operator.Touring, true);
                    GraphicsDevice.SetRenderTarget(null);
                    target.GetData(pixels);
                }
            }
            _scope.Away = away;
            _device.Update(0f, width, height);
            if (!saves) {
                if (verdict == null) _hud.Notice("Nothing in it for the notebook");
                return;
            }
            string name = Photo.NameFor(_operator.Caption ?? Panel.Samples[(int)_world.Sample]);
#if BROWSER
            _saved = "Picture downloaded";
            BrowserHost.Download(name + ".png", pixels, w, h);
            _saving = Task.CompletedTask;
#else
            _saved = "Picture saved in Pictures/Microcosm";
            string folder = _options.Photo ?? Photo.Folder;
            _saving = Task.Run(() => Photo.Save(folder, name, pixels, w, h));
#endif
        }
        void Judged(Verdict v, byte[] pixels, int width, int height) {
            float ppm = _scope.PixelsPerUm(Math.Min(width, height));
            Vector2 at = World.Delta(_scope.Position, v.Subject.Center) * ppm + new Vector2(width, height) * 0.5f;
            byte[] cut = Notebook.Cut(pixels, width, height, at, v.Subject.GoodView * 1.15f * ppm);
            _panel.Turn(v.Page);
            _hud.Tell(v, v.Better ? _notebook.Keep(v, cut) : _notebook.Reject(cut));
            if (_options.Checking) Console.WriteLine($"{v.Page.Title}, {v.Shot.Label}: {v.Merit}, {v.Advice}, {Notebook.Pack(cut).Length} characters");
        }

        /// <summary>The light goes off, the slides trade places, and the light comes back. The other one waits where it was left.</summary>
        void ChangeSample() {
            _scope.Shut = _settings.Sample != _world.Sample;
            if (!_scope.Shut || _scope.Lamp > 0f) return;
            _others[(int)_world.Sample] = _world;
            _world = Slide(_settings.Sample);
            _scope.Sample = _world.Sample;
            _scope.Shut = false;
            _operator.Enter(_world);
            _hud.Notice(Panel.Samples[(int)_world.Sample]);
        }

        void WatchTour() {
            const float dt = 1f / 30f;
            string last = null;
            using BinaryWriter wav = _options.Listen == null ? null : new BinaryWriter(File.Create(_options.Listen));
            var mix = new float[Soundscape.Rate / 30 * 2];
            var bytes = new byte[mix.Length * 2];
            if (wav != null) {
                _sound.Volume = 1f;
                int size = (int)MathF.Ceiling(_options.Tour / dt) * bytes.Length;
                wav.Write("RIFF"u8);
                wav.Write(size + 36);
                wav.Write("WAVEfmt "u8);
                wav.Write(16);
                wav.Write((short)1);
                wav.Write((short)2);
                wav.Write(Soundscape.Rate);
                wav.Write(Soundscape.Rate * 4);
                wav.Write((short)4);
                wav.Write((short)16);
                wav.Write("data"u8);
                wav.Write(size);
            }
            for (float t = 0f; t < _options.Tour; t += dt) {
                _operator.Wait(dt);
                _scope.Update(dt);
                _world.Update(dt, _scope.Position, Half(_options.Width, _options.Height));
                if (wav != null) {
                    _sound.Hear(_world, _scope, Half(_options.Width, _options.Height));
                    Speaker.Render(_sound, mix, bytes);
                    wav.Write(bytes);
                }
                string caption = _operator.Caption;
                if (caption == last) continue;
                last = caption;
                Console.WriteLine($"{t,5:0} s  {caption}");
            }
        }

        void Film(RenderTarget2D target, string folder) {
            Directory.CreateDirectory(folder);
            const float dt = 1f / 60f;
            Vector2 half = Half(target.Width, target.Height);
            for (int f = 0; f < _options.Film * 60f; f++) {
                _operator.Track(dt);
                _scope.Update(dt);
                _world.Update(dt, _scope.Position, half, _scope.Spot);
                Render(target, target.Width, target.Height, _options.Scale);
                GraphicsDevice.SetRenderTarget(null);
                using FileStream file = File.Create(Path.Combine(folder, $"f{f:0000}.jpg"));
                target.SaveAsJpeg(file, target.Width, target.Height);
            }
        }

        void Report() {
            _frames++;
            long now = Stopwatch.GetTimestamp();
            if (now - _reported < Stopwatch.Frequency * 3) return;
            double ms = 1000.0 / Stopwatch.Frequency / _frames;
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{_frames * (double)Stopwatch.Frequency / (now - _reported):0} fps, simulate {_simulating * ms:0.00} ms, build {_building * ms:0.00} ms, submit {_submitting * ms:0.00} ms, {_renderer.Geometry.VertexCount / 4} quads"));
            _reported = now;
            _frames = 0;
            _simulating = _building = _submitting = 0;
        }

        void Look(string view) {
            string[] v = view.Split(':');
            bool Wanted(Organism o) => o.Name != null && o.Name.Contains(v[0], StringComparison.OrdinalIgnoreCase) && (_options.Until == null || o.Moment(_world).What == _options.Until);
            Organism subject = _world.Organisms.Find(Wanted);
            for (float t = 0f; subject == null && _options.Until != null && t < 1200f; t += 1f / 30f) {
                _world.Update(1f / 30f, _scope.Position, new Vector2(300f));
                subject = _world.Organisms.Find(Wanted);
            }
            string[] feed = _options.Feed?.Split(':');
            if (subject != null && feed != null && _world.Organisms.Find(o => o != subject && subject.Eats(o) && o.Name.Contains(feed[0], StringComparison.OrdinalIgnoreCase)) is { } food) {
                food.Position = World.Home(subject.Mouth + subject.Facing * (feed.Length > 1 ? float.Parse(feed[1], CultureInfo.InvariantCulture) : 12f));
                food.Z = subject.CenterZ;
                subject.Energy = 0.5f;
            }
            _scope.SetOptics(Enum.Parse<Optics>(v[1], true), true);
            _scope.View = _scope.TargetView = float.Parse(v[2], CultureInfo.InvariantCulture);
            float offset = v.Length > 3 ? float.Parse(v[3], CultureInfo.InvariantCulture) : 0f;
            if (subject != null) {
                _scope.Position = subject.Center;
                _scope.Focus = _scope.TargetFocus = subject.CenterZ + offset;
            } else if (v[0].Contains(',')) {
                string[] xy = v[0].Split(',');
                _scope.Position = new Vector2(float.Parse(xy[0], CultureInfo.InvariantCulture), float.Parse(xy[1], CultureInfo.InvariantCulture));
                _scope.Focus = _scope.TargetFocus = offset;
            } else {
                Console.WriteLine($"Nothing called {v[0]}");
            }
            _hud.Hint = 0f;
            for (int k = 0; k < 9; k++) _hud.Update(0.4f, subject?.Name);
            _operator.TakeOver();
            _operator.Follow(subject, true);
            _scope.Spotlight = _options.Spotlight;
        }

        void TakeShots() {
            Directory.CreateDirectory(_options.ShotFolder);
            if (_options.Phone > 0f) _device.Pretend(_options.Phone);
            using var target = new RenderTarget2D(GraphicsDevice, _options.Width, _options.Height);
            for (int i = 0; i < _options.Views.Length; i++) {
                string[] v = _options.Views[i].Split(':');
                Look(_options.Views[i]);
                if (_options.Menu != null) {
                    ShootMenu(target, Path.Combine(_options.ShotFolder, $"{i:00}-{_options.Menu}.png".Replace(':', '-')));
                    continue;
                }
                if (_options.Film > 0f) {
                    Film(target, Path.Combine(_options.ShotFolder, $"{i:00}-{v[0]}-{v[1]}".Replace(',', '_')));
                    continue;
                }
                Render(target, target.Width, target.Height, _options.Scale);
                GraphicsDevice.SetRenderTarget(null);
                using FileStream file = File.Create(Path.Combine(_options.ShotFolder, $"{i:00}-{v[0]}-{v[1]}.png".Replace(',', '_')));
                target.SaveAsPng(file, target.Width, target.Height);
                Console.WriteLine($"{file.Name}: {_renderer.Geometry.VertexCount / 4} quads");
                if (_options.Tap > 0) TapAround();
            }
        }
        void TapAround() {
            _device.Update(0f, _options.Width, _options.Height);
            float ppm = _scope.PixelsPerUm(Math.Min(_options.Width, _options.Height));
            for (int y = _options.Tap / 2; y < _options.Height; y += _options.Tap) {
                for (int x = _options.Tap / 2; x < _options.Width; x += _options.Tap) {
                    _operator.Tap(new Vector2(x - _options.Width * 0.5f, y - _options.Height * 0.5f) / ppm, _device);
                    if (_operator.Subject != null) Console.WriteLine($"{x},{y}: {_operator.Subject.Label}");
                }
            }
        }

        /// <summary>Takes a picture of one of every species, and opens the notebook. `notebook:2` opens the third chapter, and `notebook:2:Hydra` a page.</summary>
        void FillNotebook(RenderTarget2D target) {
            _settings.SavePictures = false;
            World here = _world;
            foreach ((string chapter, Page[] pages) in Notebook.Chapters) {
                foreach (Page page in pages) {
                    Organism found = null;
                    for (int i = 0; i < _others.Length && found == null; i++) found = (_world = Slide((Sample)i)).Organisms.Find(o => Array.IndexOf(page.Names, o.Name) >= 0);
                    if (found == null) {
                        Console.WriteLine($"No {page.Title}");
                        continue;
                    }
                    _scope.Sample = _world.Sample;
                    _scope.Position = found.Center;
                    _scope.Focus = _scope.TargetFocus = found.CenterZ;
                    _scope.View = _scope.TargetView = Math.Clamp(found.GoodView, Microscope.MinView, Microscope.MaxView);
                    _scope.SetOptics(page.Light, true);
                    _operator.Follow(found, true);
                    TakePhoto(target.Width, target.Height);
                }
            }
            _world = here;
            _scope.Sample = here.Sample;
            string[] at = _options.Menu.Split(':');
            int open = at.Length > 1 ? int.Parse(at[1], CultureInfo.InvariantCulture) : 0;
            _panel.Open(open, at.Length > 2 ? Array.Find(Notebook.Chapters[open].Pages, p => p.Title == at[2]) : null);
        }

        void ShootMenu(RenderTarget2D target, string file) {
            _panel.IsOpen = _options.Menu == "settings";
            if (_options.Menu.StartsWith("notebook", StringComparison.Ordinal)) FillNotebook(target);
            if (_options.Menu == "card") {
                _settings.SavePictures = false;
                TakePhoto(target.Width, target.Height);
            }
            _hud.Help = _options.Menu == "help";
            var time = new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1.0 / 60.0));
            for (int i = 0; i < 60; i++) {
                time.TotalGameTime += time.ElapsedGameTime;
                GuiHelper.UpdateSetup(time);
                _device.Update(1f / 60f, target.Width, target.Height);
                if (_options.Menu is "buttons" or "card") {
                    _panel.Wake();
                    _hud.Update(1f / 60f, _operator.Caption);
                }
                _panel.Update(time, _device, _scope, _hud, _operator, _settings, Exit);
                GuiHelper.UpdateCleanup();
                _scope.Aside = _panel.IsOpen || _hud.Help;
                _scope.Update(1f / 60f);
                Preview();
            }
            Render(target, target.Width, target.Height, _options.Scale);
            _panel.Draw(time);
            GraphicsDevice.SetRenderTarget(null);
            using FileStream stream = File.Create(file);
            target.SaveAsPng(stream, target.Width, target.Height);
        }

        private void ToggleFullscreen() {
            bool oldIsFullscreen = _settings.IsFullscreen;

            if (_settings.IsBorderless) {
                _settings.IsBorderless = false;
            } else {
                _settings.IsFullscreen = !_settings.IsFullscreen;
            }

            ApplyFullscreenChange(oldIsFullscreen);
        }
        private void ToggleBorderless() {
            bool oldIsFullscreen = _settings.IsFullscreen;

            _settings.IsBorderless = !_settings.IsBorderless;
            _settings.IsFullscreen = _settings.IsBorderless;

            ApplyFullscreenChange(oldIsFullscreen);
        }

        void Save() {
            // A run that only checks something shouldn't change what the player picked.
            if (_options.Checking) return;
            _settings.Captions = _hud.Visible;
            _settings.Eyepiece = _scope.Eyepiece;
            Store.Save("Settings.json", _settings, SettingsContext.Default.Settings);
        }

        private void ApplyFullscreenChange(bool oldIsFullscreen) {
            if (_settings.IsFullscreen) {
                if (oldIsFullscreen) {
                    ApplyHardwareMode();
                } else {
                    SetFullscreen();
                }
            } else {
                UnsetFullscreen();
            }
        }
        private void ApplyHardwareMode() {
            _graphics.HardwareModeSwitch = !_settings.IsBorderless;
            _graphics.ApplyChanges();
        }
        private void SetFullscreen() {
            SaveWindow();

            _graphics.PreferredBackBufferWidth = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode.Width;
            _graphics.PreferredBackBufferHeight = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode.Height;
            _graphics.HardwareModeSwitch = !_settings.IsBorderless;

            _graphics.IsFullScreen = true;
            _graphics.ApplyChanges();
        }
        private void UnsetFullscreen() {
            _graphics.IsFullScreen = false;
            RestoreWindow();
        }
        private void SaveWindow() {
            _settings.X = Window.ClientBounds.X;
            _settings.Y = Window.ClientBounds.Y;
            _settings.Width = Window.ClientBounds.Width;
            _settings.Height = Window.ClientBounds.Height;
        }
        private void RestoreWindow() {
            Window.Position = _options.At ?? new Point(_settings.X, _settings.Y);
            _graphics.PreferredBackBufferWidth = _settings.Width;
            _graphics.PreferredBackBufferHeight = _settings.Height;
            _graphics.ApplyChanges();
        }

        readonly GraphicsDeviceManager _graphics;
        readonly DevOptions _options;
        readonly Microscope _scope = new();
        readonly Screen _device = new();
        readonly Pace _pace = new();
        Renderer _renderer;
        Canvas _canvas;
        World _world;
        readonly World[] _others = new World[Panel.Samples.Length];
        ShapeBatch _batch;
        Hud _hud;
        Panel _panel;
        Previews _previews;
        Notebook _notebook;
        Operator _operator;
        long _simulating, _building, _submitting, _reported;
        int _frames;

        readonly Settings _settings;

        readonly Soundscape _sound = new();
        Speaker _speaker;
        Task _saving;
        string _saved;
        bool _snap;
        readonly ICondition _shutter = new KeyboardCondition(Keys.F);
        readonly ICondition _nextSample = new KeyboardCondition(Keys.X);
        readonly ICondition _mute = new KeyboardCondition(Keys.M);
        ICondition _quit =
            new AnyCondition(
                new KeyboardCondition(Keys.Escape),
                new GamePadCondition(GamePadButton.Back, 0)
            );
        ICondition _toggleFullscreen =
            new AllCondition(
                new KeyboardCondition(Keys.LeftAlt),
                new KeyboardCondition(Keys.Enter)
            );
        ICondition _toggleBorderless = new KeyboardCondition(Keys.F11);
    }
}
