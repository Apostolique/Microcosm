using System;
using System.Runtime.CompilerServices;
using Apos.Gui;
using Apos.Input;
using Apos.Shapes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;
using MonoGame.Extended;

namespace GameProject {
    /// <summary>The settings, and the buttons for whoever doesn't have a keyboard.</summary>
    public sealed class Panel {
        public Panel(Game game, ShapeFont font, Previews previews, Notebook notebook) {
            GuiHelper.Setup(game, font);
            Looks.Use();
            _previews = previews;
            _notebook = notebook;
            _ui = new IMGUI();
        }

        /// <summary>How much room the settings need, side by side on a wide screen and stacked on a tall one.</summary>
        static readonly Vector2 Wide = new(1390f, 690f), Tall = new(654f, 1390f), WideBook = new(1480f, 640f), WidePage = new(1480f, 720f), TallBook = new(740f, 1190f);

        public bool IsOpen;
        /// <summary>Whether it's open at the notebook instead of the settings.</summary>
        public bool IsBook;
        /// <summary>Whether the mouse or a finger is busy here, so the stage should ignore it. The keyboard belongs to the panel while it's open.</summary>
        public bool Busy { get; private set; }
        /// <summary>How big the biggest preview is on the screen, in pixels.</summary>
        public float PreviewSize => 172f * _ui.Scale;

        /// <summary>Returns true when something was changed.</summary>
        public bool Update(GameTime time, Screen screen, Microscope scope, Hud hud, Operator hands, Settings settings, Action quit) {
            bool changed = false, wasOpen = IsOpen;
            PhotoClicked = false;
            if (_toggle.Pressed()) (IsOpen, IsBook) = (!IsOpen || IsBook, false);
            if (_read.Pressed()) (IsOpen, IsBook) = (!IsOpen || !IsBook, true);
            _notebook.Update();

            bool moved = TouchPanel.GetState().Count > 0 || InputHelper.NewMouse.Position != InputHelper.OldMouse.Position;
            if (moved) Looks.Keys = false;
            else if (InputHelper.NewKeyboard.GetPressedKeyCount() > 0) Looks.Keys = true;
            // The buttons are only there while something moves, like the controls of a video.
            if (TouchPanel.GetState().Count > 0 || !screen.Touch && moved) _awake = 2.5f;
            float dt = (float)time.ElapsedGameTime.TotalSeconds;
            _awake -= dt;
            bool wanted = _awake > 0f && !hud.Help && !hud.Bare && !IsOpen;
            _shown = Math.Clamp(_shown + (wanted ? dt * 6f : IsOpen ? -1f : dt * -4f), 0f, 1f);

            float scale = screen.Scale(screen.Touch ? 0.75f : 0.55f);
            bool tall = screen.Width < screen.Height * 1.1f;
            Vector2 room = IsBook ? tall ? TallBook : _page == null ? WideBook : WidePage : tall ? Tall : Wide;
            // A phone is too small for all of it, so it shrinks until it fits.
            _ui.Scale = IsOpen ? MathF.Min(scale * 1.15f, MathF.Min(screen.Width / room.X, screen.Height / room.Y)) : scale;
            _ui.Area = new RectangleF(0f, 0f, screen.Width, screen.Height);
            _ui.Bindings = wasOpen ? _all : _pointer;
            Looks.Alpha = scope.Away;
            _swipe.Update(dt, 12f * screen.Density);
            _ui.UpdateStart(time);
            Busy = IsOpen || wasOpen;
            if (!IsOpen) {
                if (_shown > 0f && screen.Touch) Fingers(dt, scope, hud, hands);
                else if (_shown > 0f) Corner();
            } else {
                if (IsBook) Book(tall, screen.Touch, dt);
                else changed = Menu(tall, scope, hud, hands, settings, quit);
            }
            _ui.UpdateEnd(time);
            return changed;
        }

        /// <summary>Brings up the buttons, like moving the mouse does.</summary>
        public void Wake() => _awake = 2.5f;

        void Book(bool tall, bool touch, float dt) {
            Popup p = Leaflet.Push(ref IsOpen);
            p.Padding = 22f;
            p.Spacing = 10f;
            // A swipe can start next to it, so with a finger it takes a whole tap.
            p.CloseOnOutsidePress = !touch;
            if (_swipe.Ended && !_swipe.Moved && !p.Clip.Contains(_ui.ToUI(_swipe.Start))) IsOpen = false;
            Slide(dt);
            Leaflet.Sliding = MathF.Abs(_slide) > 0.5f;
            if (_page == null) Contents(tall);
            else Read(_page, tall);
            Popup.Pop();
        }
        /// <summary>The chapter or the page follows the finger, and the next one comes in from the other side.</summary>
        void Slide(float dt) {
            if (!_swipe.Sideways) {
                _slide = Microscope.Approach(_slide, 0f, 14f, dt);
                return;
            }
            float across = _swipe.Across / _ui.Scale, speed = _swipe.Speed / _ui.Scale;
            bool there = Next(-MathF.Sign(across), out int chapter, out Page page);
            _slide = there ? across : across * 0.25f;
            // A quick flick is enough, unless it goes back.
            if (!_swipe.Ended || !there || across * speed < 0f || MathF.Abs(across) < 150f && MathF.Abs(speed) < 500f) return;
            (_chapter, _page) = (chapter, page);
            _slide = MathF.Sign(across) * -200f;
        }
        /// <summary>What comes after what's open, or before it when `way` is -1. The pages go on from one chapter to the next. Returns false at the ends.</summary>
        bool Next(int way, out int chapter, out Page page) {
            (chapter, page) = (_chapter, _page);
            if (page != null) {
                Page[] pages = Notebook.Chapters[chapter].Pages;
                int at = Array.IndexOf(pages, page) + way;
                if (at >= 0 && at < pages.Length) {
                    page = pages[at];
                    return true;
                }
            }
            chapter += way;
            if (chapter < 0 || chapter >= Notebook.Chapters.Length) return false;
            if (page != null) page = Notebook.Chapters[chapter].Pages[way > 0 ? 0 : ^1];
            return true;
        }
        float Faded => Looks.Alpha * Math.Clamp(1f - MathF.Abs(_slide) / 400f, 0f, 1f);
        void Follow(Bead b) => (b.Shift, b.Alpha) = (_slide, Faded);
        void Contents(bool tall) {
            Horizontal top = Horizontal.Push();
            top.Spacing = tall ? 8f : 26f;
            for (int i = 0; i < Notebook.Chapters.Length; i++) {
                Button b = Button.Put(Notebook.Chapters[i].Name, tall ? 23 : 30, new Color(Color.White, i == _chapter ? 1f : 0.65f), id: i);
                if (i == _chapter) b.Look = Looks.Marked;
                else b.Look = null;
                if (b.Clicked && !_swipe.Moved) _chapter = i;
            }
            Horizontal.Pop();

            Page[] pages = Notebook.Chapters[_chapter].Pages;
            int across = tall ? 4 : 8;
            _ui.PushId(100 + _chapter);
            for (int row = 0; row * across < pages.Length; row++) {
                _ui.PushId(row);
                Beads(4f);
                for (int i = row * across; i < Math.Min((row + 1) * across, pages.Length); i++) {
                    Page page = pages[i];
                    Bead b = Bead.Put(page.Title, 130f, tall ? 164f : 170f, 21f, i);
                    b.NoteLines = 1;
                    b.Picture = _notebook.Cover(page);
                    b.Part = new RectangleF(0f, 0f, Notebook.Side, Notebook.Side);
                    int stars = _notebook.StarsOf(page);
                    b.Note = $"{stars} / {page.Shots.Length * 3}";
                    b.Picked = stars == page.Shots.Length * 3;
                    Follow(b);
                    if (b.Clicked && !_swipe.Moved) _page = page;
                }
                Horizontal.Pop();
                _ui.PopId();
            }
            _ui.PopId();

            Horizontal words = Horizontal.Push();
            words.Spacing = 44f;
            words.Padding = 14f;
            words.Align = CrossAlign.Center;
            if (Button.Put("Close", 30).Clicked) IsOpen = false;
            Label.Put($"{_notebook.Stars} of {_notebook.Most} stars", 26, new Color(Color.White, 0.75f));
            Horizontal.Pop();
        }
        void Read(Page page, bool tall) {
            Label.Put(page.Names[0], 40).Look = l => Looks.Text(l.Text, l.XY + new Vector2(l.Padding + _slide, l.Padding), l.FontSize, Faded);
            int across = tall ? 2 : 4;
            for (int row = 0; row * across < page.Shots.Length; row++) {
                _ui.PushId(200 + row);
                Beads(6f);
                for (int i = row * across; i < Math.Min((row + 1) * across, page.Shots.Length); i++) {
                    Shot shot = page.Shots[i];
                    Merit merit = _notebook.MeritOf(page, shot);
                    Bead b = Bead.Put(shot.Label, tall ? 270f : 280f, 326f, 28f, i);
                    b.Picture = _notebook.Picture(page, shot);
                    b.Part = new RectangleF(0f, 0f, Notebook.Side, Notebook.Side);
                    b.Stars = Notebook.StarsFor(merit);
                    b.Note = merit == Merit.None ? shot.Hint : Notebook.Advice(page, shot, merit) ?? "";
                    b.IsFocusable = false;
                    Follow(b);
                }
                Horizontal.Pop();
                _ui.PopId();
            }
            Horizontal words = Horizontal.Push();
            words.Spacing = 44f;
            words.Padding = 14f;
            if (Button.Put("Back", 30).Clicked) _page = null;
            if (Button.Put("Close", 30).Clicked) IsOpen = false;
            Horizontal.Pop();
        }
        /// <summary>Turns the notebook to a page, for the next time it's opened.</summary>
        public void Turn(Page page) => (_chapter, _page) = (Array.FindIndex(Notebook.Chapters, c => Array.IndexOf(c.Pages, page) >= 0), page);
        /// <summary>Opens the notebook at a page, or at the contents.</summary>
        public void Open(int chapter, Page page) => (IsOpen, IsBook, _chapter, _page) = (true, true, chapter, page);

        bool Menu(bool tall, Microscope scope, Hud hud, Operator hands, Settings settings, Action quit) {
            bool changed = false;
            Popup p = Popup.Push(ref IsOpen);
            p.Padding = 22f;
            p.Spacing = 8f;

            if (!tall) Horizontal.Push().Spacing = 76f;

            Vertical fields = Vertical.Push();
            fields.Spacing = 0f;
            fields.Padding = 8f;
            Heading("Sample", 24f);
            Beads(6f);
            for (int i = 0; i < Samples.Length; i++) {
                Bead b = Field(Samples[i], _previews.Samples[i], (int)scope.NextOptics, 172f, 178f, i, (int)settings.Sample == i);
                if (!b.Clicked || (int)settings.Sample == i) continue;
                settings.Sample = (Sample)i;
                changed = true;
            }
            Horizontal.Pop();
            Heading("Light", 24f);
            int across = tall ? 3 : _lights.Length;
            for (int row = 0; row * across < _lights.Length; row++) {
                _ui.PushId(row);
                Beads(6f);
                for (int i = row * across; i < Math.Min((row + 1) * across, _lights.Length); i++) {
                    if (Field(_lights[i], _previews.Lights, i, 134f, tall ? 178f : 150f, i, (int)scope.NextOptics == i).Clicked) {
                        scope.SetOptics((Optics)i);
                        hands.TakeOver();
                    }
                }
                Horizontal.Pop();
                _ui.PopId();
            }
            Vertical.Pop();

            Vertical rest = Vertical.Push();
            rest.Spacing = 13f;
            // Room for the rings that show up around what's pointed at.
            rest.Padding = tall ? 26f : 8f;
            Heading("View");
            bool tour = settings.AutoTour;
            if (Checkbox.Put(ref tour, "Auto tour when idle", 27).Changed) {
                settings.AutoTour = tour;
                changed = true;
            }
            Checkbox.Put(ref hands.Paused, "Pause", 27);
            changed |= Checkbox.Put(ref hud.Visible, "Captions", 27).Changed;
            changed |= Checkbox.Put(ref scope.Eyepiece, "Look through the eyepiece", 27).Changed;
            if (Checkbox.Put(ref scope.Spotlight, "Spotlight", 27).Changed) hands.TakeOver();
            bool files = settings.SavePictures;
            if (Checkbox.Put(ref files, "Save pictures as files", 27).Changed) {
                settings.SavePictures = files;
                changed = true;
            }
#if !BROWSER
            bool full = settings.IsFullscreen, sync = settings.IsVSync;
            FullscreenClicked = Checkbox.Put(ref full, "Fullscreen", 27).Changed;
            if (Checkbox.Put(ref sync, "Vertical sync (prevents tearing)", 27).Changed) {
                settings.IsVSync = sync;
                changed = true;
            }
#endif
            Heading("Sound");
            Horizontal line = Horizontal.Push();
            line.Spacing = 10f;
            line.Align = CrossAlign.Center;
            float volume = settings.Volume;
            Slider s = Slider.Put(ref volume, 0f, 1f, 0.05f);
            s.BarSize = new Vector2(310f, 36f);
            if (s.Changed) {
                settings.Volume = volume;
                changed = true;
            }
            Label.Put(volume > 0f ? $"{volume * 100f:0}%" : "Off", 27);
            Horizontal.Pop();
            Vertical.Pop();
            if (!tall) Horizontal.Pop();

            Horizontal words = Horizontal.Push();
            words.Spacing = tall ? 22f : 44f;
            words.Padding = 18f;
            if (Button.Put("Close", 30).Clicked) IsOpen = false;
            if (Button.Put("Hide buttons", 30).Clicked) {
                IsOpen = false;
                hud.Hide();
            }
            if (Button.Put("Help", 30).Clicked) {
                IsOpen = false;
                hud.Help = true;
            }
#if !BROWSER
            if (Button.Put("Quit", 30).Clicked) quit();
#endif
            Horizontal.Pop();
            Popup.Pop();
            return changed;
        }
        /// <param name="shift">Lines it up with what's under it.</param>
        static void Heading(string text, float shift = 0f) {
            Label l = Label.Put(text, 22);
            l.Padding = 3;
            l.Look = l => Looks.Text(l.Text, l.XY + new Vector2(l.Padding + shift, l.Padding), l.FontSize, Looks.Alpha * 0.7f);
        }
        /// <summary>A row of beads, with enough room around it for their shadows.</summary>
        static void Beads(float spacing) {
            Horizontal row = LooseRow.Push();
            row.Spacing = spacing;
            row.Padding = 14f;
        }
        static Bead Field(string text, Texture2D pictures, int light, float size, float cell, int id, bool picked) {
            Bead b = Bead.Put(text, size, cell, 22f, id);
            b.Picture = pictures;
            if (pictures != null) b.Part = Previews.Part(pictures, light);
            b.Picked = picked;
            return b;
        }

        void Corner() {
            Dock.Put(_ui.Width - 410f, 56f, _ui.Width - 70f, 190f);
            Beads(4f);
            PhotoClicked = Tapped(Glass("Photo", Looks.Camera, 68f, 22f));
            if (Tapped(Glass("Notebook", Looks.Book, 68f, 22f))) (IsOpen, IsBook) = (true, true);
            if (Tapped(Glass("Settings", Looks.Knobs, 68f, 22f))) (IsOpen, IsBook) = (true, false);
            Horizontal.Pop();
            if (Busy) _awake = 2.5f;
        }
        void Fingers(float dt, Microscope scope, Hud hud, Operator hands) {
            const float side = 24f, size = 80f, high = size + 62f, across = 460f;
            float middle = _ui.Width * 0.5f, end = _ui.Width - side;
            Dock.Put(middle - across * 0.5f, _ui.Height - 2f - high, middle + across * 0.5f, _ui.Height - 2f);
            Beads(10f);
            if (Tapped(Glass("Light", Looks.Lamp, size, 23f))) {
                scope.SetOptics((Optics)(((int)scope.NextOptics + 1) % _lights.Length));
                hands.TakeOver();
            }
            if (Tapped(Glass("Next", Looks.Arrow, size, 23f))) hands.Next();
            if (Tapped(Glass("Settings", Looks.Knobs, size, 23f))) (IsOpen, IsBook) = (true, false);
            if (Tapped(Glass("Tour", Looks.Eye, size, 23f))) {
                hands.StartTour();
                hud.Hide();
            }
            Horizontal.Pop();

            float knob = _ui.Height * 0.5f - 106f;
            // The captions are right above this on a wide phone.
            float low = _ui.Width > _ui.Height ? 40f : 0f;
            Dock.Put(side - 14f, knob + low - 14f, side + 114f, knob + low + 260f);
            Vertical left = Vertical.Push();
            left.Spacing = 6f;
            left.Padding = 14f;
            PhotoClicked = Tapped(Glass("Photo", Looks.Camera, size, 23f));
            if (Tapped(Glass("Notebook", Looks.Book, size, 23f))) (IsOpen, IsBook) = (true, true);
            Vertical.Pop();

            // The focus knob goes by the thumb of the right hand.
            Dock.Put(end - 114f, knob - 14f, end + 14f, knob + 226f);
            Vertical v = Vertical.Push();
            v.Spacing = 6f;
            v.Padding = 14f;
            Bead up = Glass("Focus", Looks.Plus, size, 23f), down = Glass("", Looks.Minus, size, 23f);
            Vertical.Pop();
            Tapped(up);
            Tapped(down);
            float way = (up.Interaction.Pressed ? 1f : 0f) - (down.Interaction.Pressed ? 1f : 0f);
            if (way != 0f) hands.TurnFocus(way, dt);
        }
        Bead Glass(string text, Action<Vector2, float, Color> icon, float size, float fontSize, [CallerLineNumber] int id = 0) {
            Bead b = Bead.Put(text, size, 100f, fontSize, id);
            b.Icon = icon;
            b.Alpha = _shown;
            return b;
        }
        bool Tapped(Bead b) {
            Busy |= b.Interaction.Hovered || b.Interaction.Pressed || b.Clicked;
            return b.Clicked;
        }
        /// <summary>True on the frame the photo button is clicked.</summary>
        public bool PhotoClicked { get; private set; }
        /// <summary>True on the frame the fullscreen box is clicked.</summary>
        public bool FullscreenClicked;

        public void Draw(GameTime time) => _ui.Draw(time);

        public static readonly string[] Samples = ["Pond", "Seawater", "Moss"];
        static readonly string[] _lights = ["Brightfield", "DIC", "Darkfield", "Fluorescence", "Phase contrast"];
        static readonly ICondition _never = new AnyCondition();
        readonly IMGUI _ui;
        readonly Bindings _all = new();
        readonly Bindings _pointer = new() {
            ButtonInteraction = _never, FocusPrev = _never, FocusNext = _never, Back = _never, OpenKeyboard = _never,
            MoveLeft = _never, MoveRight = _never, MoveUp = _never, MoveDown = _never,
        };
        readonly ICondition _toggle = new KeyboardCondition(Keys.O);
        readonly ICondition _read = new KeyboardCondition(Keys.N);
        readonly Previews _previews;
        readonly Notebook _notebook;
        int _chapter;
        Page _page;
        float _awake, _shown;
        readonly Swipe _swipe = new();
        /// <summary>How far to the right the chapter is from where it belongs.</summary>
        float _slide;
    }
}
