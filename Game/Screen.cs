using System;
using Apos.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input.Touch;

namespace GameProject {
    /// <summary>What the game is shown on, and whether it's fingers or a mouse that use it.</summary>
    public sealed class Screen {
        public int Width { get; private set; } = 1;
        public int Height { get; private set; } = 1;
        /// <summary>Physical pixels for each pixel that a page counts. Around 3 on a phone.</summary>
        public float Density { get; private set; } = 1f;
        public bool Touch { get; private set; }
        /// <summary>Whether it's held in a hand, going by what the browser says points at it.</summary>
        public bool Phone { get; private set; }
        public bool IsTall => Height > Width;

        /// <summary>Acts like a phone on a screen that isn't one, to check the layout.</summary>
        public void Pretend(float density) {
            Density = density;
            Touch = Phone = true;
        }

        public void Update(float dt, int width, int height) {
            Width = Math.Max(width, 1);
            Height = Math.Max(height, 1);
#if BROWSER
            Density = Math.Clamp((float)BrowserHost.Density(), 1f, 4f);
            if (_first) Touch = Phone = BrowserHost.Coarse();
            _first = false;
#endif
            _sinceTouch += dt;
            if (TouchPanel.GetState().Count > 0) {
                Touch = true;
                _sinceTouch = 0f;
            } else if (_sinceTouch > 1f && InputHelper.NewMouse.Position != InputHelper.OldMouse.Position) {
                // Browsers also move the mouse to where a tap ended, so it takes a moment before a mouse counts.
                Touch = false;
            }
        }

        /// <summary>Pixels for each unit of a layout made for a 1080p screen. It never goes under `least` page pixels, so it stays readable.</summary>
        public float Scale(float least) => MathF.Max(MathF.Min(Height, Width * 1.2f) / 1080f, least * Density);

        float _sinceTouch;
#if BROWSER
        bool _first = true;
#endif
    }
}
