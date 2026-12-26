using System;
using System.Globalization;
using Apos.Shapes;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>The caption, the scale bar and the help, laid out for a 1080p screen and scaled from there.</summary>
    public sealed class Hud {
        public Hud(ShapeBatch batch, ShapeFont font) {
            _batch = batch;
            _font = font;
        }

        public bool Visible = true;
        /// <summary>Whether the buttons are out of the way. They stay like that until someone asks for them back.</summary>
        public bool Bare { get; private set; }
        public bool Help;
        /// <summary>Seconds left to show the hint for the keys.</summary>
        public float Hint = 9f;

        public void Update(float dt, string subject) {
            Hint -= dt;
            _notice -= dt;
            _told -= dt;
            _blink -= dt * 3.5f;
            if (subject == _subject) {
                _shown = MathF.Min(_shown + dt * 1.6f, 1f);
            } else {
                _shown -= dt * 3f;
                if (_shown <= 0f) {
                    _shown = 0f;
                    _subject = subject;
                }
            }
        }
        /// <summary>The view goes dark for a moment, like when a shutter closes.</summary>
        public void Blink() => _blink = 1f;
        public void Notice(string text) {
            _text = text;
            _notice = 2.2f;
        }

        public void Hide() {
            Bare = true;
            _told = 4f;
        }
        public void Show() {
            Bare = false;
            _told = 0f;
        }

        /// <param name="photo">Leaves out what's only meant for whoever is at the controls.</param>
        public void Draw(Microscope scope, Screen screen, bool touring, bool photo) {
            if (!Visible && (photo || !Help && _told <= 0f && _blink <= 0f)) return;
            float width = screen.Width, height = screen.Height;
            float s = screen.Scale(0.55f);
            float margin = MathF.Min(96f * s, width * 0.07f), top = MathF.Min(92f * s, width * 0.12f), bottom = MathF.Min(96f * s, width * 0.1f);
            // The buttons for fingers take the bottom when there's no room next to them.
            if (screen.Touch && screen.IsTall && !photo) bottom += 128f * s;
            // The captions make room for the settings.
            float here = photo ? 1f : MathF.Max(1f - scope.Away * 1.6f, 0f);
            Color Ink(float alpha) => new(Color.White, alpha * here);
            // A tall screen has no room for both this and the scale bar on one line.
            var low = new Vector2(margin, height - bottom - (screen.IsTall ? 104f : 38f) * s);

            _batch.Begin();
            if (_blink > 0f && !photo) _batch.FillRectangle(Vector2.Zero, new Vector2(width, height), Color.Black * (0.85f * _blink));
            if (_told > 0f && !photo) Text(screen.Touch ? "Hold a finger still for the buttons" : "Hold the mouse button still for the buttons", low, 28f * s, Ink(MathF.Min(_told, 1f)));
            if (Visible && here > 0f) {
                if (_subject != null && _shown > 0f) {
                    float fit = MathF.Min(1f, (width - margin * 2f) / _font.MeasureString(_subject, 44f * s).X);
                    Text(_subject, new Vector2(margin, top), 44f * s * fit, Ink(_shown));
                }
                string zoom = $"{(int)(MathF.Round(scope.Magnification / 10f) * 10f)}x  {Name(scope.NextOptics)}";
                Text(zoom, new Vector2(margin, top + (_subject != null ? 54f : 0f) * s), 30f * s, Ink(1f));

                // The longest round length that fits.
                float ppm = scope.PixelsPerUm(MathF.Min(width, height));
                float most = MathF.Max(width * 0.2f, MathF.Min(width * 0.35f, 220f * s)) / ppm;
                float unit = MathF.Pow(10f, MathF.Floor(MathF.Log10(most)));
                float length = most >= unit * 5f ? unit * 5f : most >= unit * 2f ? unit * 2f : unit;
                var end = new Vector2(width - margin, height - bottom);
                float bar = length * ppm;
                _batch.FillRectangle(end - new Vector2(bar, 0f) + new Vector2(1f, 1f) * s, new Vector2(bar, 3f * s), Color.Black * (0.35f * here));
                _batch.FillRectangle(end - new Vector2(bar, 0f), new Vector2(bar, 3f * s), Ink(1f));
                string label = length.ToString("0", CultureInfo.InvariantCulture) + " µm";
                Text(label, end - new Vector2(_font.MeasureString(label, 36f * s).X, 48f * s), 36f * s, Ink(1f));

                string hint = screen.Touch ? touring ? "Drag or pinch to take over" : "" : touring ? "Drag or scroll to take over. H for help" : "H for help";
                if (_told > 0f || photo) {
                    // One line at a time.
                } else if (_notice > 0f) Text(_text, low, 30f * s, Ink(MathF.Min(_notice, 1f)));
                else if (Hint > 0f && !Help) Text(hint, low, 28f * s, Ink(MathF.Min(Hint, 1f)));
            }

            if (Help && !photo) {
                (string Key, string Does)[] lines = screen.Touch ? Fingers : Lines;
                float keys = 0f, widest = 0f;
                foreach ((string key, string does) in lines) {
                    keys = MathF.Max(keys, _font.MeasureString(key, 24f).X);
                    widest = MathF.Max(widest, _font.MeasureString(does, 24f).X);
                }
                var size = new Vector2(keys + widest + 120f, 34f * lines.Length + 64f);
                float h = MathF.Min(s * 1.35f, MathF.Min(width * 0.94f / size.X, height * 0.94f / size.Y));
                Vector2 at = (new Vector2(width, height) - size * h) * 0.5f;
                for (int i = 0; i < lines.Length; i++) {
                    Text(lines[i].Key, at + new Vector2(36f, 32f + i * 34f) * h, 24f * h, new Color(Color.White, scope.Away));
                    Text(lines[i].Does, at + new Vector2(84f + keys, 32f + i * 34f) * h, 24f * h, new Color(Color.White, scope.Away * 0.85f));
                }
            }
            _batch.End();
        }

        void Text(string text, Vector2 at, float size, Color color) {
            _batch.DrawString(_font, text, at + new Vector2(size * 0.05f), size, Color.Black * (0.6f * color.A / 255f));
            _batch.DrawString(_font, text, at, size, color);
        }

        public static string Name(Optics o) => o switch {
            Optics.Brightfield => "brightfield",
            Optics.Dic => "DIC",
            Optics.Darkfield => "darkfield",
            Optics.Phase => "phase contrast",
            _ => "fluorescence",
        };

        static readonly (string Key, string Does)[] Lines = [
            ("Drag, WASD", "move the stage"),
            ("Scroll", "zoom"),
            ("Shift + scroll, Q E", "focus up and down"),
            ("Click", "follow an organism"),
            ("Click and hold", "hide or show the buttons"),
            ("Tab", "next species"),
            ("X", "next sample"),
            ("1  2  3  4  5", "brightfield, DIC, darkfield, fluorescence, phase contrast"),
            ("Space", "auto tour"),
            ("V", "look through the eyepiece"),
            ("L", "spotlight, which the algae swim to"),
            ("P", "pause"),
            ("C", "hide the captions"),
            ("M", "sound on and off"),
            ("F", "take a picture"),
            ("O", "settings"),
            ("F11", "fullscreen"),
        ];

        static readonly (string Key, string Does)[] Fingers = [
            ("Drag", "move the stage"),
            ("Pinch", "zoom"),
            ("Tap", "follow an organism"),
            ("+ and -", "focus up and down"),
            ("Light", "change the light"),
            ("Next", "next species"),
            ("Settings", "change the sample, the sound, and more"),
            ("Tour", "hide the buttons and watch"),
            ("Photo", "save a picture"),
            ("Hold", "hide or show the buttons"),
        ];

        readonly ShapeBatch _batch;
        readonly ShapeFont _font;
        string _subject, _text = "";
        float _shown, _notice, _told, _blink;
    }
}
