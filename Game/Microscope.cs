using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    public enum Optics { Brightfield, Dic, Darkfield, Fluorescence, Phase }

    /// <summary>Where the stage is, how far the objective is from the sample, and how the sample is lit.</summary>
    public sealed class Microscope {
        public const float MinView = 56f;
        public const float MaxView = 1000f;

        /// <summary>What's under it.</summary>
        public Sample Sample;
        /// <summary>Center of the view, in micrometers.</summary>
        public Vector2 Position;
        /// <summary>Depth of the focal plane, in micrometers.</summary>
        public float Focus;
        public float TargetFocus;
        /// <summary>How many micrometers fit across the short side of the screen.</summary>
        public float View = 420f;
        public float TargetView = 420f;
        public Optics Optics { get; private set; } = Optics.Dic;
        /// <summary>How open the light path is. It closes while the optics change.</summary>
        public float Lamp { get; private set; }
        public bool Eyepiece;
        /// <summary>Whether only a spot in the middle of the view gets light.</summary>
        public bool Spotlight;
        /// <summary>How far from the middle the light reaches. The short side of the view counts as 1.</summary>
        public float Iris { get; private set; } = Open;
        /// <summary>Radius of the spot in micrometers, or 0 when the whole view is lit.</summary>
        public float Spot => Spotlight ? Closed * View : 0f;
        /// <summary>The iris is out of sight at `Open`, even on a wide screen.</summary>
        public const float Open = 1.6f, Closed = 0.31f;
        /// <summary>Keeps the light off, for when someone changes the slide.</summary>
        public bool Shut;
        /// <summary>Whether whoever is at the eyepiece looks at something else, like the settings.</summary>
        public bool Aside;
        /// <summary>From 0 to 1. The sample goes dim and out of focus with it.</summary>
        public float Away;
        /// <summary>How far that takes the focal plane from where it should be.</summary>
        public float Rack => Away * 110f * MathF.Max(View / 400f, 1f);

        public float PixelsPerUm(float shortSide) => shortSide / View;
        /// <summary>A 1080p frame that covers 557 micrometers from top to bottom counts as 100x.</summary>
        public float Magnification => 100f * 557f / View;
        /// <summary>Blur diameter in micrometers for each micrometer out of focus. Stronger objectives take in a wider cone of light.</summary>
        public float Cone {
            get {
                float na = MathHelper.Lerp(0.2f, 0.62f, MathHelper.Clamp(MathF.Log2(Magnification / 60f) / 4f, 0f, 1f));
                return 2f * na / MathF.Sqrt(1.77f - na * na);
            }
        }

        public void SetOptics(Optics optics, bool instant = false) {
            _next = optics;
            if (instant) {
                Optics = optics;
                Lamp = 1f;
            }
        }
        public Optics NextOptics => _next;

        public void Update(float dt) {
            View = MathF.Exp(Approach(MathF.Log(View), MathF.Log(TargetView), 6f, dt));
            Focus = Approach(Focus, TargetFocus, 5f, dt);
            Away = Aside ? MathF.Min(Approach(Away, 1.02f, 6f, dt), 1f) : MathF.Max(Approach(Away, -0.02f, 7f, dt), 0f);

            Iris = Approach(Iris, Spotlight ? Closed : Open, Spotlight ? 4f : 2.5f, dt);
            if (_next != Optics || Shut) {
                Lamp = MathF.Max(Lamp - dt * 4f, 0f);
                if (Lamp == 0f) Optics = _next;
            } else {
                Lamp = MathF.Min(Lamp + dt * 1.8f, 1f);
            }
        }

        public static float Approach(float value, float target, float speed, float dt) => MathHelper.Lerp(value, target, 1f - MathF.Exp(-speed * dt));

        Optics _next = Optics.Dic;
    }
}
