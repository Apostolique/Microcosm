using System;
using Apos.Gui;
using Apos.Input;
using Apos.Shapes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;

namespace GameProject {
    /// <summary>The settings, and the button in the corner that opens them for whoever doesn't have a keyboard.</summary>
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

        public bool IsOpen;
        /// <summary>Whether the mouse or a finger is busy here, so the stage should ignore it. The keyboard belongs to the panel while it's open.</summary>
        public bool Busy { get; private set; }

        /// <summary>Returns true when something was changed.</summary>
        public bool Update(GameTime time, int height, Microscope scope, Hud hud, Settings settings, Action quit) {
            bool changed = false, wasOpen = IsOpen;
            if (_toggle.Pressed()) IsOpen = !IsOpen;

            // The button is only there while the mouse moves, like the controls of a video.
            if (InputHelper.NewMouse.Position != InputHelper.OldMouse.Position || TouchPanel.GetState().Count > 0) _awake = 2.5f;
            _awake -= (float)time.ElapsedGameTime.TotalSeconds;

            _ui.Scale = MathF.Max(height / 1080f, 0.55f);
            _ui.Bindings = wasOpen ? _all : _pointer;
            _ui.UpdateStart(time);
            Busy = IsOpen || wasOpen;
            if (!IsOpen) {
                if (_awake > 0f) {
                    Dock.Put(_ui.Width - 260f, 84f, _ui.Width - 96f, 150f);
                    Button b = Button.Put("Settings", 28);
                    Busy |= b.Interaction.Hovered || b.Interaction.Pressed || b.Clicked;
                    if (b.Interaction.Hovered) _awake = 2.5f;
                    if (b.Clicked) IsOpen = true;
                }
            } else {
                Popup p = Popup.Push(ref IsOpen);
                p.Padding = 32f;
                p.Spacing = 14f;

                Label.Put("Light", 24, Theme.Text * 0.7f);
                int light = (int)scope.NextOptics;
                for (int row = 0; row < 2; row++) {
                    _ui.PushId(row);
                    Horizontal.Push().Spacing = 26f;
                    for (int i = row * 3; i < Math.Min(row * 3 + 3, _lights.Length); i++) {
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
                changed |= Checkbox.Put(ref hud.Visible, "Captions", 28).Changed;
                changed |= Checkbox.Put(ref scope.Eyepiece, "Look through the eyepiece", 28).Changed;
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
#if !BROWSER
                if (Button.Put("Quit", 28).Clicked) quit();
#endif
                Horizontal.Pop();
                Popup.Pop();
            }
            _ui.UpdateEnd(time);
            return changed;
        }
        /// <summary>True on the frame the fullscreen box is clicked.</summary>
        public bool FullscreenClicked;

        public void Draw(GameTime time) => _ui.Draw(time);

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
