using System;
using Apos.Gui;
using Apos.Input;
using Apos.Shapes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;

namespace GameProject {
    /// <summary>The settings, and the buttons for whoever doesn't have a keyboard.</summary>
    public sealed class Panel {
        public Panel(Game game, ShapeFont font) {
            GuiHelper.Setup(game, font);
            Theme.UseFilled();
            Theme.Panel = new Color(6, 14, 19) * 0.93f;
            Theme.Surface = new Color(24, 42, 52);
            Theme.Accent = new Color(70, 170, 190);
            Theme.Rounding = 10f;
            _ui = new IMGUI();
        }

        /// <summary>Roughly how much room the settings need from top to bottom.</summary>
        const float Tall = 690f;

        public bool IsOpen;
        /// <summary>Whether the mouse or a finger is busy here, so the stage should ignore it. The keyboard belongs to the panel while it's open.</summary>
        public bool Busy { get; private set; }

        /// <summary>Returns true when something was changed.</summary>
        public bool Update(GameTime time, Screen screen, Microscope scope, Hud hud, Operator hands, Settings settings, Action quit) {
            bool changed = false, wasOpen = IsOpen;
            PhotoClicked = false;
            if (_toggle.Pressed()) IsOpen = !IsOpen;

            // The buttons are only there while something moves, like the controls of a video.
            if (TouchPanel.GetState().Count > 0 || !screen.Touch && InputHelper.NewMouse.Position != InputHelper.OldMouse.Position) _awake = 2.5f;
            float dt = (float)time.ElapsedGameTime.TotalSeconds;
            _awake -= dt;

            float scale = screen.Scale(screen.Touch ? 0.75f : 0.55f);
            // A phone on its side is too short for the settings, so they shrink as long as they can still be read.
            _ui.Scale = IsOpen ? Math.Clamp(screen.Height / Tall, scale * 0.62f, scale) : scale;
            _ui.Bindings = wasOpen ? _all : _pointer;
            _ui.UpdateStart(time);
            Busy = IsOpen || wasOpen;
            if (!IsOpen) {
                bool shown = _awake > 0f && !hud.Help && !hud.Bare;
                if (shown && screen.Touch) {
                    Fingers(screen, dt, scope, hud, hands);
                } else if (shown) {
                    Dock.Put(_ui.Width - 260f, 84f, _ui.Width - 96f, 150f);
                    Button b = Button.Put("Settings", 28);
                    Busy |= b.Interaction.Hovered || b.Interaction.Pressed || b.Clicked;
                    if (b.Interaction.Hovered) _awake = 2.5f;
                    if (b.Clicked) IsOpen = true;
                    Dock.Put(_ui.Width - 400f, 84f, _ui.Width - 274f, 150f);
                    Button photo = Button.Put("Photo", 28);
                    PhotoClicked = Tapped(photo);
                    if (photo.Interaction.Hovered) _awake = 2.5f;
                }
            } else {
                Popup p = Popup.Push(ref IsOpen);
                bool tight = screen.Height < Tall * scale;
                p.Padding = tight ? 20f : 32f;
                p.Spacing = tight ? 8f : 14f;

                Label.Put("Sample", 24, Theme.Text * 0.7f);
                int sample = (int)settings.Sample;
                Horizontal.Push().Spacing = 26f;
                for (int i = 0; i < Samples.Length; i++) changed |= RadioButton.Put(ref sample, i, Samples[i], 28).Changed;
                Horizontal.Pop();
                settings.Sample = (Sample)sample;

                Label.Put("Light", 24, Theme.Text * 0.7f);
                int light = (int)scope.NextOptics;
                int across = _ui.Width < 620f ? 2 : 3;
                for (int row = 0; row * across < _lights.Length; row++) {
                    _ui.PushId(row);
                    Horizontal.Push().Spacing = 26f;
                    for (int i = row * across; i < Math.Min((row + 1) * across, _lights.Length); i++) {
                        if (RadioButton.Put(ref light, i, _lights[i], 28).Changed) scope.SetOptics((Optics)i);
                    }
                    Horizontal.Pop();
                    _ui.PopId();
                }

                Label.Put("View", 24, Theme.Text * 0.7f);
                bool tour = settings.AutoTour;
                if (Checkbox.Put(ref tour, "Auto tour when idle", 28).Changed) {
                    settings.AutoTour = tour;
                    changed = true;
                }
                Checkbox.Put(ref hands.Paused, "Pause", 28);
                changed |= Checkbox.Put(ref hud.Visible, "Captions", 28).Changed;
                changed |= Checkbox.Put(ref scope.Eyepiece, "Look through the eyepiece", 28).Changed;
                Label.Put("Sound", 24, Theme.Text * 0.7f);
                float volume = settings.Volume;
                if (Slider.Put(ref volume, 0f, 1f, 0.05f).Changed) {
                    settings.Volume = volume;
                    changed = true;
                }
#if !BROWSER
                Label.Put("Screen", 24, Theme.Text * 0.7f);
                bool full = settings.IsFullscreen, sync = settings.IsVSync;
                FullscreenClicked = Checkbox.Put(ref full, "Fullscreen", 28).Changed;
                if (Checkbox.Put(ref sync, "Vertical sync (prevents tearing)", 28).Changed) {
                    settings.IsVSync = sync;
                    changed = true;
                }
#endif
                Horizontal.Push().Spacing = 14f;
                if (Button.Put("Close", 28).Clicked) IsOpen = false;
                if (Button.Put("Hide buttons", 28).Clicked) {
                    IsOpen = false;
                    hud.Hide();
                }
                if (Button.Put("Help", 28).Clicked) {
                    IsOpen = false;
                    hud.Help = true;
                }
#if !BROWSER
                if (Button.Put("Quit", 28).Clicked) quit();
#endif
                Horizontal.Pop();
                Popup.Pop();
            }
            _ui.UpdateEnd(time);
            return changed;
        }
        void Fingers(Screen screen, float dt, Microscope scope, Hud hud, Operator hands) {
            const float side = 24f, tall = 60f;
            float middle = _ui.Width * 0.5f, end = _ui.Width - side;
            Dock.Put(middle - 226f, _ui.Height - side - tall, middle + 226f, _ui.Height - side);
            Horizontal.Push().Spacing = 14f;
            if (Tapped(Button.Put("Light", 32))) {
                scope.SetOptics((Optics)(((int)scope.NextOptics + 1) % _lights.Length));
                hands.TakeOver();
            }
            if (Tapped(Button.Put("Next", 32))) hands.Next();
            if (Tapped(Button.Put("Settings", 32))) IsOpen = true;
            if (Tapped(Button.Put("Tour", 32))) {
                hands.StartTour();
                hud.Hide();
            }
            Horizontal.Pop();

            Dock.Put(side, _ui.Height * 0.5f - tall * 0.5f, side + 120f, _ui.Height * 0.5f + tall * 0.5f);
            PhotoClicked = Tapped(Button.Put("Photo", 32));

            // The focus knob goes by the thumb of the right hand.
            float knob = _ui.Height * 0.5f - 90f;
            Dock.Put(end - 72f, knob, end, knob + 180f);
            Vertical v = Vertical.Push();
            v.Spacing = 12f;
            v.Align = CrossAlign.Center;
            Button up = Knob("+");
            Label.Put("Focus", 22).Padding = 0;
            Button down = Knob("−");
            Vertical.Pop();
            Tapped(up);
            Tapped(down);
            float way = (up.Interaction.Pressed ? 1f : 0f) - (down.Interaction.Pressed ? 1f : 0f);
            if (way != 0f) hands.TurnFocus(way, dt);
        }
        static Button Knob(string text) {
            Button b = Button.Put(isAbsoluteId: false, id: text[0]);
            Block.Put(66f, 60f);
            Label.Put(text, 40);
            return b;
        }
        bool Tapped(Button b) {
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
        float _awake;
    }
}
