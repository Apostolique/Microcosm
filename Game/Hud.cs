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
        public bool Help;
        /// <summary>Seconds left to show the hint for the keys.</summary>
        public float Hint = 9f;

        public void Update(float dt, string subject) {
            Hint -= dt;
            _notice -= dt;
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
        public void Notice(string text) {
            _text = text;
            _notice = 2.2f;
        }

        public void Draw(Microscope scope, float width, float height, bool touring) {
            if (!Visible) return;
            float s = MathF.Max(height / 1080f, 0.55f);
            float left = 96f * s, top = 92f * s;
            Color ink = Color.White;

            _batch.Begin();
            if (_subject != null && _shown > 0f) Text(_subject, new Vector2(left, top), 44f * s, ink * _shown);
            string zoom = $"{(int)(MathF.Round(scope.Magnification / 10f) * 10f)}x  {Name(scope.NextOptics)}";
            Text(zoom, new Vector2(left, top + (_subject != null ? 54f : 0f) * s), 30f * s, ink);

            // The longest round length that fits in a fifth of the screen.
            float ppm = height / scope.View;
            float most = width * 0.2f / ppm;
            float unit = MathF.Pow(10f, MathF.Floor(MathF.Log10(most)));
            float length = most >= unit * 5f ? unit * 5f : most >= unit * 2f ? unit * 2f : unit;
            var end = new Vector2(width - 96f * s, height - 96f * s);
            float bar = length * ppm;
            _batch.FillRectangle(end - new Vector2(bar, 0f) + new Vector2(1f, 1f) * s, new Vector2(bar, 3f * s), Color.Black * 0.35f);
            _batch.FillRectangle(end - new Vector2(bar, 0f), new Vector2(bar, 3f * s), ink);
            string label = length.ToString("0", CultureInfo.InvariantCulture) + " µm";
            Text(label, end - new Vector2(_font.MeasureString(label, 36f * s).X, 48f * s), 36f * s, ink);

            if (_notice > 0f) Text(_text, new Vector2(left, height - 134f * s), 30f * s, ink * MathF.Min(_notice, 1f));
            else if (Hint > 0f && !Help) Text(touring ? "Drag or scroll to take over. H for help" : "H for help", new Vector2(left, height - 134f * s), 28f * s, ink * MathF.Min(Hint, 1f));

            if (Help) {
                float line = 34f * s;
                float widest = 0f;
                foreach (var (_, does) in Lines) widest = MathF.Max(widest, _font.MeasureString(does, 24f * s).X);
                var size = new Vector2(widest + 336f * s, line * Lines.Length + 64f * s);
                Vector2 at = (new Vector2(width, height) - size) * 0.5f;
                _batch.FillRectangle(at, size, new Color(4, 10, 14) * 0.82f, 14f * s);
                for (int i = 0; i < Lines.Length; i++) {
                    Text(Lines[i].Key, at + new Vector2(36f * s, 32f * s + i * line), 24f * s, ink);
                    Text(Lines[i].Does, at + new Vector2(300f * s, 32f * s + i * line), 24f * s, ink * 0.85f);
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
            ("Tab", "next species"),
            ("1  2  3  4  5", "brightfield, DIC, darkfield, fluorescence, phase contrast"),
            ("Space", "auto tour"),
            ("V", "look through the eyepiece"),
            ("P", "pause"),
            ("C", "hide the captions"),
            ("O", "settings"),
            ("F11", "fullscreen"),
        ];

        readonly ShapeBatch _batch;
        readonly ShapeFont _font;
        string _subject, _text = "";
        float _shown, _notice;
    }
}
