using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>What a pigment absorbs, made from the color that white light has after going through it.</summary>
    public readonly struct Ink {
        public readonly Vector3 Absorb;
        public readonly float Strength;

        public Ink(float r, float g, float b) {
            var d = new Vector3(-MathF.Log(MathF.Max(r, 0.01f)), -MathF.Log(MathF.Max(g, 0.01f)), -MathF.Log(MathF.Max(b, 0.01f)));
            Strength = MathF.Max(MathF.Max(d.X, d.Y), MathF.Max(d.Z, 0.0001f));
            Absorb = d / Strength;
        }

        public Color WithAlpha(float a) => new(Absorb.X, Absorb.Y, Absorb.Z, a);

        public static readonly Ink Water = new(0.97f, 0.97f, 0.97f);
        public static readonly Ink Cytoplasm = new(0.72f, 0.72f, 0.66f);
        public static readonly Ink Dark = new(0.10f, 0.09f, 0.08f);
        public static readonly Ink Brown = new(0.52f, 0.33f, 0.12f);
        public static readonly Ink Rust = new(0.72f, 0.42f, 0.08f);
        public static readonly Ink Golden = new(0.72f, 0.5f, 0.08f);
        public static readonly Ink Chlorophyll = new(0.24f, 0.55f, 0.05f);
        public static readonly Ink Lime = new(0.46f, 0.72f, 0.10f);
        public static readonly Ink BlueGreen = new(0.20f, 0.50f, 0.36f);
        public static readonly Ink Teal = new(0.34f, 0.66f, 0.60f);
        public static readonly Ink Olive = new(0.62f, 0.58f, 0.26f);
        public static readonly Ink Red = new(0.85f, 0.14f, 0.06f);
        public static readonly Ink Mauve = new(0.60f, 0.52f, 0.60f);
    }
}
