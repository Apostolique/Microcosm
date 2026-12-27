using System;
using System.Collections.Generic;
using Apos.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;

namespace GameProject {
    /// <summary>Whoever is at the microscope: the player's hands, or the tour when nobody touches anything.</summary>
    public sealed class Operator {
        public Operator(Microscope scope, World world, Hud hud, Canvas canvas) {
            _scope = scope;
            _world = world;
            _hud = hud;
            _canvas = canvas;
        }

        public bool Touring { get; private set; } = true;
        /// <summary>Whether the tour starts by itself and comes back when nobody touches anything.</summary>
        public bool TourWhenIdle {
            get => _tourWhenIdle;
            set {
                if (value != _tourWhenIdle) Touring = value;
                _tourWhenIdle = value;
            }
        }
        public bool Paused;
        public Organism Subject { get; private set; }

        const float IdleBeforeTour = 75f, LeastStay = 8f, MostStay = 50f, Hold = 0.5f;

        /// <summary>Someone put another sample under the microscope.</summary>
        public void Enter(World world) {
            _world = world;
            _visited.Clear();
            _passed.Clear();
            _shown.Clear();
            _met.Clear();
            _stop = 0f;
            Follow(NextSpecies(), true);
            if (Subject == null) return;
            _scope.Position = Subject.Center;
            _scope.Focus = _scope.TargetFocus = Subject.CenterZ;
            _scope.View = _scope.TargetView = Math.Clamp(Subject.GoodView * 1.3f, Microscope.MinView, Microscope.MaxView);
        }

        public void StartTour() {
            Touring = true;
            Paused = false;
            _stop = _idle = 0f;
        }

        /// <summary>For when the input is for something else, like the settings.</summary>
        public void Wait(float dt) {
            _blocked = true;
            _held = _touched = false;
            _dragged = true;
            _apart = _idle = 0f;
            _glide = Vector2.Zero;
            if (Touring) Tour(dt);
            Track(dt);
        }

        public void Update(float dt, Screen screen) {
            int width = screen.Width, height = screen.Height, side = Math.Min(width, height);
            if (_blocked) {
                // Whatever is still down was meant for the settings.
                if (Clicking(screen) || TouchPanel.GetState().Count > 0) {
                    Wait(dt);
                    return;
                }
                _blocked = false;
            }
            float umPerPixel = _scope.View / side;
            _fingers.Clear();
            foreach (TouchLocation t in TouchPanel.GetState()) {
                if (t.State is TouchLocationState.Pressed or TouchLocationState.Moved) _fingers.Add(t.Position);
            }
            bool wasHeld = _held;
            _held = Clicking(screen) || _fingers.Count > 0;
            // A finger that lifts leaves no position behind, so the tap ends where it was last seen.
            Vector2 mouse = _fingers.Count > 0 ? _fingers[0] : _touched ? _lastMouse : new Vector2(InputHelper.NewMouse.X, InputHelper.NewMouse.Y);
            _touched = _fingers.Count > 0;
            Vector2 fromCenter = (mouse - new Vector2(width, height) * 0.5f) * umPerPixel;
            bool touched = false;

            int scroll = MouseCondition.Scrolled() ? MouseCondition.ScrollDelta : 0;
            if (scroll != 0) {
                float steps = Math.Clamp(scroll / 120f, -4f, 4f);
                touched = true;
                if (_shift.Held()) {
                    MoveFocus(steps * 1.6f * MathF.Max(_scope.View / 300f, 0.35f));
                } else {
                    float before = _scope.TargetView;
                    _scope.TargetView = Math.Clamp(before * MathF.Pow(0.87f, steps), Microscope.MinView, Microscope.MaxView);
                    _zoomAt = fromCenter / _scope.View;
                }
            }

            bool pinching = Pinch(width, height, side, umPerPixel);
            touched |= pinching;

            if (pinching) {
                // The finger that stays down last shouldn't drag or tap.
                _dragged = _pinched = true;
            } else if (_held && !wasHeld) {
                _pressedAt = _lastMouse = mouse;
                _dragged = _pinched = false;
                _still = 0f;
            }
            if (pinching) {
                _glide = Vector2.Zero;
            } else if (_held) {
                // Fingers are less steady than a mouse.
                float still = (screen.Touch ? 12f : 6f) * screen.Density;
                if (Vector2.DistanceSquared(mouse, _pressedAt) > still * still && !_dragged) {
                    _dragged = true;
                    Subject = null;
                }
                if (_dragged && !_pinched) {
                    Vector2 d = (_lastMouse - mouse) * umPerPixel;
                    _scope.Position += d;
                    if (dt > 0f) _glide = Vector2.Lerp(_glide, d / dt, 0.35f);
                    touched = true;
                }
                _still += dt;
                if (!_hud.Help && !_dragged && _still > Hold) {
                    if (_hud.Bare) _hud.Show();
                    else _hud.Hide();
                    // Letting go shouldn't count as a tap.
                    _dragged = _pinched = true;
                }
                _lastMouse = mouse;
            } else if (wasHeld && !_dragged) {
                touched = true;
                if (_hud.Help) _hud.Help = false;
                else Tap(fromCenter, screen);
            } else {
                _scope.Position += _glide * dt;
                _glide *= MathF.Exp(-4.5f * dt);
            }

            var push = new Vector2((_right.Held() ? 1f : 0f) - (_left.Held() ? 1f : 0f), (_down.Held() ? 1f : 0f) - (_up.Held() ? 1f : 0f));
            if (push != Vector2.Zero) {
                _glide = Vector2.Lerp(_glide, push * _scope.View * 0.9f, 1f - MathF.Exp(-6f * dt));
                Subject = null;
                touched = true;
            }
            float focus = (_closer.Held() ? 1f : 0f) - (_farther.Held() ? 1f : 0f);
            if (focus != 0f) {
                TurnFocus(focus, dt);
                touched = true;
            }

            for (int i = 0; i < _optics.Length; i++) {
                if (!_optics[i].Pressed()) continue;
                _scope.SetOptics((Optics)i);
                touched = true;
            }
            if (_nextSpecies.Pressed()) {
                Next();
                touched = true;
            }
            if (_help.Pressed()) _hud.Help = !_hud.Help;
            if (_captions.Pressed()) _hud.Visible = !_hud.Visible;
            if (_eyepiece.Pressed()) _scope.Eyepiece = !_scope.Eyepiece;
            if (_spotlight.Pressed()) {
                _scope.Spotlight = !_scope.Spotlight;
                touched = true;
            }
            if (_pause.Pressed()) {
                Paused = !Paused;
                _hud.Notice(Paused ? "Paused" : "Running");
            }

            if (touched) {
                _idle = 0f;
                Touring = false;
            }
            _idle += dt;
            if (_tour.Pressed()) {
                Touring = !Touring;
                _stop = 0f;
                _hud.Notice(Touring ? "Auto tour" : "Tour stopped");
            }
            // It takes a while before everyone found the light.
            if (_tourWhenIdle && !Touring && !_scope.Spotlight && _idle > IdleBeforeTour) {
                Touring = true;
                _stop = 0f;
            }

            if (Touring) Tour(dt);
            Track(dt);
        }

        /// <summary>Browsers follow a tap with a click of their own, which would count twice.</summary>
        bool Clicking(Screen screen) => !screen.Touch && _grab.Held();

        /// <summary>Two fingers move and zoom together.</summary>
        bool Pinch(int width, int height, int side, float umPerPixel) {
            if (_fingers.Count < 2) {
                _apart = 0f;
                return false;
            }
            Vector2 middle = (_fingers[0] + _fingers[1]) * 0.5f;
            float apart = MathF.Max(Vector2.Distance(_fingers[0], _fingers[1]), 20f);
            if (_apart > 0f) {
                Subject = null;
                _scope.Position -= (middle - _between) * umPerPixel;
                _scope.TargetView = Math.Clamp(_scope.TargetView * _apart / apart, Microscope.MinView, Microscope.MaxView);
                _zoomAt = (middle - new Vector2(width, height) * 0.5f) / side;
            }
            _apart = apart;
            _between = middle;
            return true;
        }

        /// <summary>The name of the subject, and what it's doing.</summary>
        public string Caption { get; private set; }
        void Describe(float dt) {
            string name = Subject?.Label, what = name == null ? null : Subject.Moment(_world).What;
            // Some things are over in an instant, so they stay up long enough to read.
            _said += dt;
            if (name == _name && (what == _what || _what != null && _said < 3.5f)) {
                if (what == _what && what != null && _said > 3.5f) _said = 2f;
                return;
            }
            (_name, _what, _said) = (name, what, 0f);
            Caption = what == null ? name : $"{name}, {what}";
        }

        public void TakeOver() => Touring = false;
        public void Next() {
            // Whatever got here first counts too, like something that was tapped.
            if (Subject?.Name != null) _passed.Add(Subject.Name);
            Organism next = Unpassed();
            if (next == null) {
                _passed.Clear();
                if (Subject?.Name != null) _passed.Add(Subject.Name);
                next = Unpassed();
            }
            if (next != null) {
                Follow(next);
                // Keeps the zoom, unless there wouldn't be much to see.
                _scope.TargetView = Math.Clamp(Math.Clamp(_scope.TargetView, next.GoodView * 0.7f, next.GoodView * 2.2f), Microscope.MinView, Microscope.MaxView);
            }
            Touring = false;
        }
        /// <summary>Turns the focus knob for as long as it's called. 1 goes up and -1 goes down.</summary>
        public void TurnFocus(float way, float dt) {
            MoveFocus(way * dt * 16f * MathF.Max(_scope.View / 300f, 0.35f));
            Touring = false;
        }

        void MoveFocus(float by) {
            _focusOffset += by;
            if (Subject == null) _scope.TargetFocus = Math.Clamp(_scope.TargetFocus + by, -World.Depth - 10f, World.Depth + 10f);
        }

        public void Follow(Organism o, bool there = false) {
            Subject = o;
            _focusOffset = 0f;
            _spot = Vector2.Zero;
            _glide = Vector2.Zero;
            if (o == null) return;
            // Close subjects are reached by moving the stage. Jumping across the drop would only smear.
            _chase = there ? 1f : 0f;
        }

        /// <summary>Follows whatever is there, or nothing.</summary>
        /// <param name="fromCenter">In micrometers, from the center of the view.</param>
        public void Tap(Vector2 fromCenter, Screen screen) {
            Probe probe = _canvas.Lower(_scope, screen.Width, screen.Height, _world.Time, _scope.Position + fromCenter, _scope.View * (screen.Touch ? 0.045f : 0.025f));
            Organism picked = _world.Find(_canvas, probe, out Vector3 at, out bool blurry);
            _canvas.Lift();
            if (blurry) _hud.Notice("Too far out of focus to tell");
            picked?.Tapped(_world);
            Follow(picked);
            if (picked == null) return;
            if (picked is Mote) picked.Update(_world, 0f);
            // The middle of something big can be so far away that the part that was tapped would leave the view.
            Vector2 spot = new(at.X, at.Y);
            if (World.Delta(picked.Center, spot).Length() < _scope.View * 0.45f) return;
            _spot = Turn(World.Delta(picked.Position, spot), -picked.Heading);
            _focusOffset = at.Z - picked.CenterZ;
        }
        static Vector2 Turn(Vector2 v, float a) {
            (float sin, float cos) = MathF.SinCos(a);
            return new Vector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
        }

        public void Track(float dt) {
            if (Subject is Mote) Subject.Update(_world, dt);
            // What gets eaten or falls apart leaves something to look at.
            if (Subject != null && Subject.Gone) (Subject, _spot) = (Subject.Heir ?? Subject.Captor, Vector2.Zero);
            if (Subject != null && Subject.Gone) Subject = null;

            // Zooming keeps what's under the cursor in place.
            float change = _scope.TargetView - _scope.View;
            if (Subject == null && !Touring && MathF.Abs(change) > 0.01f) {
                float next = MathF.Exp(Microscope.Approach(MathF.Log(_scope.View), MathF.Log(_scope.TargetView), 6f, dt));
                _scope.Position += _zoomAt * (_scope.View - next);
            }

            if (Subject != null) {
                _chase = MathF.Min(_chase + dt * 1.2f, 1f);
                Vector2 d = World.Delta(_scope.Position, _spot == Vector2.Zero ? Subject.Center : Subject.Position + Turn(_spot, Subject.Heading));
                _scope.Position += d * (1f - MathF.Exp(-dt * (0.4f + 3.2f * _chase)));
                _scope.TargetFocus = Subject.CenterZ + _focusOffset;
            }
            _scope.Position = World.Home(_scope.Position);
            Describe(dt);
        }

        /// <summary>Visits something new every now and then, like an episode would: find it, look at it, sometimes switch the light.</summary>
        void Tour(float dt) {
            _scope.Spotlight = false;
            _stop -= dt;
            _shot -= dt;
            _stayed += dt;
            _clock += dt;
            _look -= dt;
            _calm += dt;
            Organism next = null;
            if (_look <= 0f && Subject != null) {
                _look = 0.5f;
                Moment now = Subject.Moment(_world);
                _met[Subject.GetType()] = _clock;
                if (now.Interest >= 0.4f) _calm = 0f;
                if (now.Interest > 0f) {
                    _shown[(Subject.GetType(), now.What)] = _clock;
                    // Stays until it's over, and a little after.
                    if (_stayed < MostStay) _stop = MathF.Max(_stop, 6f);
                }
                // Two cells that just divided still have to swim apart.
                if (_stayed > LeastStay && (_calm == 0f || _calm > 5f)) next = Happening(now.Interest + 0.3f);
            }
            if (next != null || _stop <= 0f || Subject == null) {
                Follow(next ?? NextSpecies());
                _stayed = 0f;
                _calm = 100f;
                if (Subject != null && !_visited.Contains(Subject.GetType())) {
                    _visited.Enqueue(Subject.GetType());
                    if (_visited.Count > 9) _visited.Dequeue();
                }
                _stop = Rng.Range(17f, 26f);
                _shot = Rng.Range(6f, 10f);
                if (Subject == null) return;
                _zoom = next != null ? 1.1f : Rng.Range(1f, 1.45f);
                if (Rng.Next() < 0.62f) _scope.SetOptics(Favorite(Subject));
            }
            if (_shot <= 0f) {
                // A closer or a wider look at the same thing.
                _shot = Rng.Range(7f, 11f);
                _zoom = _zoom > 1.05f ? Rng.Range(0.6f, 0.85f) : Rng.Range(1.2f, 1.9f);
            }
            _scope.TargetView = Math.Clamp(Subject.GoodView * _zoom, Microscope.MinView, Microscope.MaxView);
            // Nobody holds the focus knob perfectly still.
            _drift += dt;
            _focusOffset = MathF.Sin(_drift * 0.7f) * 1.6f + MathF.Sin(_drift * 0.31f) * 2.2f * MathF.Min(_scope.View / 250f, 1f);
        }
        static Optics Favorite(Organism o) {
            if (Rng.Next() < 0.2f) return Optics.Phase;
            float r = Rng.Next();
            return o switch {
                Pythium => r < 0.6f ? Optics.Brightfield : r < 0.85f ? Optics.Dic : Optics.Darkfield,
                Paramecium or Didinium or Dileptus or Euplotes or Loxodes or SmallCiliate or Lacrymaria or Nassula or Suctorian => r < 0.6f ? Optics.Dic : r < 0.85f ? Optics.Darkfield : Optics.Brightfield,
                Dinoflagellate => r < 0.62f ? Optics.Darkfield : r < 0.82f ? Optics.Dic : Optics.Brightfield,
                Ostracod => r < 0.45f ? Optics.Darkfield : r < 0.75f ? Optics.Dic : Optics.Brightfield,
                LooseLeaf or Moss => r < 0.45f ? Optics.Brightfield : r < 0.85f ? Optics.Dic : Optics.Fluorescence,
                Yeast => r < 0.6f ? Optics.Dic : Optics.Fluorescence,
                Mycelium => r < 0.45f ? Optics.Dic : r < 0.75f ? Optics.Brightfield : Optics.Fluorescence,
                Stentor or Vorticella or Zoothamnium or Opercularia => r < 0.4f ? Optics.Darkfield : r < 0.7f ? Optics.Brightfield : Optics.Dic,
                _ => r < 0.4f ? Optics.Brightfield : r < 0.65f ? Optics.Dic : r < 0.88f ? Optics.Darkfield : Optics.Fluorescence,
            };
        }

        /// <summary>The best thing going on right now that's worth leaving the subject for, or null.</summary>
        Organism Happening(float least) {
            Organism best = null;
            float most = 0.3f;
            foreach (Organism o in _world.Organisms) {
                if (o.Name == null || o == Subject) continue;
                Moment m = o.Moment(_world);
                if (m.Interest < MathF.Max(least, 0.5f)) continue;
                // The same thing again gets old.
                float fresh = _shown.TryGetValue((o.GetType(), m.What), out float at) ? Math.Clamp((_clock - at) / 200f, 0f, 1f) : 1f;
                if (_met.TryGetValue(o.GetType(), out at)) fresh *= Math.Clamp((_clock - at) / 120f, 0f, 1f);
                float score = m.Interest * fresh * (1f - World.Delta(_scope.Position, o.Center).Length() / 3000f);
                if (score < most) continue;
                most = score;
                best = o;
            }
            return best;
        }
        /// <summary>The closest one of a species that `Next` didn't show yet.</summary>
        Organism Unpassed() {
            Organism best = null;
            float least = float.MaxValue;
            foreach (Organism o in _world.Organisms) {
                if (o.Name == null || _passed.Contains(o.Name)) continue;
                float d = World.Delta(_scope.Position, o.Center).LengthSquared();
                if (d >= least) continue;
                least = d;
                best = o;
            }
            return best;
        }
        Organism NextSpecies() {
            // The closest one of a species that wasn't visited lately.
            Organism best = null;
            float least = float.MaxValue;
            foreach (Organism o in _world.Organisms) {
                if (o.Name == null || o.Radius < 20f && _visited.Count < 2) continue;
                Type type = o.GetType();
                if (_visited.Contains(type)) continue;
                float d = World.Delta(_scope.Position, o.Center).Length() * Rng.Range(0.6f, 1.4f);
                if (d < least) {
                    least = d;
                    best = o;
                }
            }
            if (best == null) return null;
            return best;
        }

        readonly Microscope _scope;
        World _world;
        readonly Hud _hud;
        readonly Canvas _canvas;
        readonly Queue<Type> _visited = new();
        readonly HashSet<string> _passed = [];
        /// <summary>When the tour last showed each kind of moment.</summary>
        readonly Dictionary<(Type, string), float> _shown = [];
        readonly Dictionary<Type, float> _met = [];
        string _name, _what;
        /// <summary>The part of the subject to look at when that isn't its center, from its position and turned along with it.</summary>
        Vector2 _spot;
        Vector2 _lastMouse, _pressedAt, _glide, _zoomAt, _between;
        readonly List<Vector2> _fingers = new();
        bool _tourWhenIdle = true, _blocked, _dragged = true, _pinched, _held, _touched;
        float _idle, _still, _stop, _shot, _zoom = 1.2f, _focusOffset, _chase, _drift, _apart, _stayed, _clock, _look, _said, _calm;

        readonly ICondition _grab = new AnyCondition(new MouseCondition(MouseButton.LeftButton), new MouseCondition(MouseButton.MiddleButton));
        readonly ICondition _shift = new AnyCondition(new KeyboardCondition(Keys.LeftShift), new KeyboardCondition(Keys.RightShift), new KeyboardCondition(Keys.LeftControl), new MouseCondition(MouseButton.RightButton));
        readonly ICondition _left = new AnyCondition(new KeyboardCondition(Keys.A), new KeyboardCondition(Keys.Left));
        readonly ICondition _right = new AnyCondition(new KeyboardCondition(Keys.D), new KeyboardCondition(Keys.Right));
        readonly ICondition _up = new AnyCondition(new KeyboardCondition(Keys.W), new KeyboardCondition(Keys.Up));
        readonly ICondition _down = new AnyCondition(new KeyboardCondition(Keys.S), new KeyboardCondition(Keys.Down));
        readonly ICondition _closer = new KeyboardCondition(Keys.E);
        readonly ICondition _farther = new KeyboardCondition(Keys.Q);
        readonly ICondition _nextSpecies = new KeyboardCondition(Keys.Tab);
        readonly ICondition _tour = new KeyboardCondition(Keys.Space);
        readonly ICondition _help = new AnyCondition(new KeyboardCondition(Keys.H), new KeyboardCondition(Keys.F1));
        readonly ICondition _captions = new KeyboardCondition(Keys.C);
        readonly ICondition _eyepiece = new KeyboardCondition(Keys.V);
        readonly ICondition _spotlight = new KeyboardCondition(Keys.L);
        readonly ICondition _pause = new KeyboardCondition(Keys.P);
        readonly ICondition[] _optics = [new KeyboardCondition(Keys.D1), new KeyboardCondition(Keys.D2), new KeyboardCondition(Keys.D3), new KeyboardCondition(Keys.D4), new KeyboardCondition(Keys.D5)];
    }
}
