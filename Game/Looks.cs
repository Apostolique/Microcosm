using System;
using System.Runtime.CompilerServices;
using Apos.Gui;
using Apos.Shapes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;

namespace GameProject {
    /// <summary>Draws the settings and the buttons with the same white ink as the captions and the scale bar.</summary>
    public static class Looks {
        /// <summary>From 0 to 1, for everything that doesn't have its own.</summary>
        public static float Alpha = 1f;
        /// <summary>Whether to show what has the focus. It only matters to a keyboard.</summary>
        public static bool Keys;

        static ShapeBatch Batch => GuiHelper.ShapeBatch;

        // The batch wants colors that aren't multiplied by their alpha yet.
        public static Color Ink(float alpha) => new(Color.White, alpha);
        public static Color Shade(float alpha) => new(Color.Black, alpha);

        public static void Use() {
            Theme.UseFilled();
            Theme.Text = Color.White;
            Theme.Panel = Theme.Backdrop = Theme.Border = Theme.Surface = Color.Transparent;
            Theme.BorderThickness = 0f;
            Theme.Rounding = 0f;
            Label.DefaultLook = l => Text(l.Text, l.XY + new Vector2(l.Padding), l.FontSize, Alpha * l.Color.A / 255f);
            Button.DefaultLook = Word;
            Checkbox.DefaultLook = Switch;
            Slider.DefaultLook = Scale;
        }

        public static void Text(string text, Vector2 at, float size, float alpha) {
            Batch.DrawString(GuiHelper.Font, text, at + new Vector2(size * 0.05f), size, Shade(0.6f * alpha));
            Batch.DrawString(GuiHelper.Font, text, at, size, Ink(alpha));
        }
        static void Bar(Vector2 at, Vector2 size, float alpha) {
            Batch.FillRectangle(at + Vector2.One, size, Shade(0.4f * alpha));
            Batch.FillRectangle(at, size, Ink(alpha));
        }

        /// <summary>A button that's only a word, with a line under it when it's pointed at.</summary>
        static void Word(Button b) {
            float lit = MathF.Max(b.Interaction.Hover, Keys && b.IsFocused ? 1f : 0f);
            if (lit > 0f) Bar(new Vector2(b.X, b.Bottom - 4f), new Vector2(b.Width * lit, 2f), Alpha * lit);
        }

        /// <summary>A word with a line that stays under it.</summary>
        public static void Marked(Button b) => Bar(new Vector2(b.X, b.Bottom - 4f), new Vector2(b.Width, 2f), Alpha);

        /// <summary>A ring that has something in it when it's on.</summary>
        static void Switch(Checkbox c) {
            Vector2 at = c.Box.Center;
            float lit = MathF.Max(c.Interaction.Hover, Keys && c.IsFocused ? 1f : 0f);
            Batch.BorderCircle(at + Vector2.One, 12f, Shade(0.4f * Alpha), 2.5f);
            Batch.BorderCircle(at, 12f, Ink(Alpha * (0.75f + 0.25f * lit)), 2.5f);
            if (lit > 0f) Batch.BorderCircle(at, 17f, Ink(Alpha * 0.5f * lit), 1.5f);
            if (c.IsChecked) Batch.FillCircle(at, 6.5f, Ink(Alpha));
            Text(c.Text, c.TextPosition, c.FontSize, Alpha * (c.IsChecked ? 1f : 0.72f + 0.28f * lit));
        }

        /// <summary>The scale bar, with something to grab.</summary>
        static void Scale(Slider s) {
            float y = s.Top + s.Height * 0.5f, left = s.Left + s.ThumbRadius + 5f, right = s.Right - s.ThumbRadius - 5f;
            float lit = MathF.Max(s.Interaction.Hover, Keys && s.IsFocused ? 1f : 0f);
            Bar(new Vector2(left, y - 1.5f), new Vector2(right - left, 3f), Alpha * 0.55f);
            Bar(new Vector2(left, y - 1.5f), new Vector2(s.ThumbX - left, 3f), Alpha);
            for (int i = 0; i <= 10; i++) {
                float tall = i % 5 == 0 ? 9f : 5f;
                Bar(new Vector2(MathHelper.Lerp(left, right, i / 10f) - 1f, y - tall), new Vector2(2f, tall), Alpha * 0.55f);
            }
            var thumb = new Vector2(s.ThumbX, y);
            Batch.FillCircleBlurred(thumb, 11f, Shade(0.5f * Alpha), 6f);
            Batch.FillCircle(thumb, 9f + 2f * lit, Ink(Alpha));
        }

        // Every icon fits in a circle with a radius of 1, and `r` makes it as big as it has to be.
        public static void Camera(Vector2 c, float r, Color ink) {
            float t = r * 0.09f;
            Batch.FillRectangle(c + new Vector2(-0.2f, -0.5f) * r, new Vector2(0.4f, 0.2f) * r, ink, 0.06f * r);
            Batch.BorderRectangle(c + new Vector2(-0.56f, -0.36f) * r, new Vector2(1.12f, 0.8f) * r, ink, t, 0.14f * r);
            Batch.BorderCircle(c + new Vector2(0f, 0.04f) * r, 0.24f * r, ink, t);
        }
        public static void Knobs(Vector2 c, float r, Color ink) {
            for (int i = -1; i <= 1; i++) {
                Vector2 y = c + new Vector2(0f, 0.34f * i * r);
                Line(y - new Vector2(0.5f * r, 0f), y + new Vector2(0.5f * r, 0f), r, ink);
                Batch.FillCircle(y + new Vector2((i == 0 ? 0.22f : i < 0 ? -0.2f : -0.05f) * r, 0f), 0.13f * r, ink);
            }
        }
        public static void Lamp(Vector2 c, float r, Color ink) {
            Batch.FillCircle(c, 0.24f * r, ink);
            for (int i = 0; i < 8; i++) {
                (float sin, float cos) = MathF.SinCos(i * MathHelper.PiOver4);
                var d = new Vector2(cos, sin);
                Line(c + d * (0.38f * r), c + d * (0.55f * r), r, ink);
            }
        }
        public static void Arrow(Vector2 c, float r, Color ink) {
            Vector2 tip = c + new Vector2(0.48f * r, 0f);
            Line(c - new Vector2(0.48f * r, 0f), tip, r, ink);
            Line(tip, tip + new Vector2(-0.32f, -0.3f) * r, r, ink);
            Line(tip, tip + new Vector2(-0.32f, 0.3f) * r, r, ink);
        }
        public static void Eye(Vector2 c, float r, Color ink) {
            const float lid = 0.665f, off = 0.325f, open = 1.06f;
            Batch.FillArc(c + new Vector2(0f, off * r), -MathHelper.PiOver2 - open, -MathHelper.PiOver2 + open, lid * r, 0.045f * r, ink);
            Batch.FillArc(c - new Vector2(0f, off * r), MathHelper.PiOver2 - open, MathHelper.PiOver2 + open, lid * r, 0.045f * r, ink);
            Batch.FillCircle(c, 0.17f * r, ink);
        }
        public static void Book(Vector2 c, float r, Color ink) {
            float t = r * 0.09f;
            Batch.BorderRectangle(c + new Vector2(-0.44f, -0.52f) * r, new Vector2(0.88f, 1.04f) * r, ink, t, 0.12f * r);
            Line(c + new Vector2(-0.2f, -0.5f) * r, c + new Vector2(-0.2f, 0.5f) * r, r, ink);
            Batch.BorderCircle(c + new Vector2(0.12f, 0f) * r, 0.17f * r, ink, t);
        }
        /// <summary>Three stars around a point, and the first ones are filled.</summary>
        public static void Stars(ShapeBatch batch, Vector2 c, float r, int count, float alpha) {
            for (int i = 0; i < 3; i++) {
                Vector2 at = c + new Vector2((i - 1) * r * 2.3f, 0f);
                batch.FillStar(at + new Vector2(r * 0.1f), 5, r, r * 0.45f, Shade(0.5f * alpha), r * 0.12f);
                if (i < count) batch.FillStar(at, 5, r, r * 0.45f, Gold(alpha), r * 0.12f);
                else batch.BorderStar(at, 5, r, r * 0.45f, Ink(0.5f * alpha), r * 0.12f, r * 0.12f);
            }
        }
        public static Color Gold(float alpha) => new(new Color(255, 214, 110), alpha);
        public static void Plus(Vector2 c, float r, Color ink) {
            Minus(c, r, ink);
            Line(c - new Vector2(0f, 0.36f * r), c + new Vector2(0f, 0.36f * r), r, ink);
        }
        public static void Minus(Vector2 c, float r, Color ink) => Line(c - new Vector2(0.36f * r, 0f), c + new Vector2(0.36f * r, 0f), r, ink);
        static void Line(Vector2 a, Vector2 b, float r, Color ink) => Batch.FillLine(a, b, 0.045f * r, ink);
    }

    /// <summary>A popup that doesn't cut off what slides out of it.</summary>
    public sealed class Leaflet(long id) : Popup(id) {
        /// <summary>Whether something slides.</summary>
        public static bool Sliding;

        public override void Draw(GameTime gameTime) {
            if (!Sliding) base.Draw(gameTime);
            else foreach (IComponent c in _childrenRenderOrder) c.Draw(gameTime);
        }
        /// <summary>Works like `Popup.Push`, and `Popup.Pop` closes it.</summary>
        public static Leaflet Push(ref bool isOpen, [CallerLineNumber] int id = 0, [CallerFilePath] string file = "") {
            IMGUI ui = GuiHelper.CurrentIMGUI;
            ui.Push(ui);
            Leaflet a = IMGUI.Push(id, false, file, id => new Leaflet(id));
            if (a.Dismissed) isOpen = false;
            return a;
        }
    }
    /// <summary>A row for a `Leaflet`.</summary>
    public sealed class LooseRow(long id) : Horizontal(id) {
        public override void Draw(GameTime gameTime) {
            if (!Leaflet.Sliding) base.Draw(gameTime);
            else foreach (IComponent c in _childrenRenderOrder) c.Draw(gameTime);
        }
        public static new LooseRow Push([CallerLineNumber] int id = 0, bool isAbsoluteId = false, [CallerFilePath] string file = "") => IMGUI.Push(id, isAbsoluteId, file, id => new LooseRow(id));
    }

    /// <summary>A round button, with either a picture or an icon in it and its name under it.</summary>
    public sealed class Bead(long id) : Component(id) {
        public Interaction Interaction { get; } = new();
        public bool Clicked => Interaction.Clicked;
        public override bool IsFocusable { get; set; } = true;

        public string Text = "";
        public new float Size;
        public float FontSize, Cell;
        public Texture2D Picture;
        /// <summary>Which part of the picture to show.</summary>
        public RectangleF Part;
        public Action<Vector2, float, Color> Icon;
        public bool Picked;
        /// <summary>Less than 0 follows `Looks.Alpha`.</summary>
        public float Alpha = -1f;
        /// <summary>How far to the right it's drawn from where it is.</summary>
        public float Shift;
        /// <summary>How many of the three stars it has, or -1 for something that doesn't get any.</summary>
        public int Stars = -1;
        /// <summary>Smaller lines under the rest.</summary>
        public string Note;
        /// <summary>How many lines to leave room for, so that the ones next to each other line up.</summary>
        public int NoteLines = 2;

        public override void UpdateInput(GameTime gameTime) => Interaction.UpdateInput(this);
        public override void UpdatePrefSize(GameTime gameTime) {
            PrefWidth = MathF.Max(Cell, Size);
            PrefHeight = Size + (Text.Length > 0 ? FontSize * 1.45f : 0f) + (Stars >= 0 ? FontSize * 1.3f : 0f) + (Note != null ? FontSize * 1.1f * NoteLines : 0f);
        }
        public override void Draw(GameTime gameTime) {
            ShapeBatch batch = GuiHelper.ShapeBatch;
            float alpha = Alpha < 0f ? Looks.Alpha : Alpha, lit = MathF.Max(Interaction.Hover, Looks.Keys && IsFocused ? 1f : 0f);
            float r = Size * (0.46f + 0.02f * lit - 0.03f * Interaction.Press);
            var c = new Vector2(X + Shift + Width * 0.5f, Y + Size * 0.5f);
            batch.FillCircleBlurred(c, r, Looks.Shade(0.55f * alpha), Size * 0.08f);
            if (Picture != null) batch.FillRectangle(c - new Vector2(r), new Vector2(r * 2f), Picture, r, source: Part, mask: Color.White * alpha);
            else batch.FillCircle(c, r, Looks.Shade(alpha * (Icon != null ? 0.3f : 0.6f)));
            // The rim of the lens.
            batch.BorderCircleBlurred(c, r, Looks.Shade(0.5f * alpha), Size * 0.05f, Size * 0.04f);
            batch.BorderCircle(c, r + (Picked ? 2f : 0f), Looks.Ink(alpha * (Picked ? 1f : 0.55f + 0.45f * lit)), Picked ? 4f : 2f);
            if (Looks.Keys && IsFocused) batch.BorderCircle(c, r + 8f, Looks.Ink(alpha), 2f);
            Icon?.Invoke(c, r, Looks.Ink(alpha));
            if (Text.Length == 0) return;
            float wide = GuiHelper.MeasureString(Text, FontSize).X;
            Looks.Text(Text, new Vector2(c.X - wide * 0.5f, Y + Size + FontSize * 0.15f), FontSize, alpha * (Picked || Icon != null ? 1f : 0.75f + 0.25f * lit));
            float y = Y + Size + FontSize * 1.45f;
            if (Stars >= 0) {
                Looks.Stars(batch, new Vector2(c.X, y + FontSize * 0.6f), FontSize * 0.5f, Stars, alpha);
                y += FontSize * 1.3f;
            }
            if (Note == null) return;
            float small = FontSize * 0.82f;
            foreach (string line in Note.Split('\n')) {
                Looks.Text(line, new Vector2(c.X - GuiHelper.MeasureString(line, small).X * 0.5f, y), small, alpha * 0.7f);
                y += small * 1.2f;
            }
        }

        public static Bead Put(string text, float size, float cell, float fontSize = 24f, [CallerLineNumber] int id = 0, bool isAbsoluteId = false, [CallerFilePath] string file = "") {
            Bead a = IMGUI.Put(id, isAbsoluteId, file, id => new Bead(id));
            a.Text = text;
            a.Size = size;
            a.Cell = cell;
            a.FontSize = fontSize;
            return a;
        }
    }
}
