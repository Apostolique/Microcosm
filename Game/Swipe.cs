using System;
using Apos.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input.Touch;

namespace GameProject {
    /// <summary>Follows one finger, to tell a sideways swipe from a tap. Everything is in pixels.</summary>
    public sealed class Swipe {
        public Vector2 Start { get; private set; }
        /// <summary>Whether it moved too far to be a tap.</summary>
        public bool Moved { get; private set; }
        /// <summary>Whether it goes sideways. The way it starts decides that.</summary>
        public bool Sideways { get; private set; }
        /// <summary>Whether the finger is on the screen.</summary>
        public bool Down { get; private set; }
        /// <summary>True on the frame the finger lifts. The rest stays as it was until then.</summary>
        public bool Ended { get; private set; }
        /// <summary>How far it went to the right.</summary>
        public float Across => _at.X - Start.X;
        /// <summary>How fast it goes to the right, for each second.</summary>
        public float Speed { get; private set; }

        /// <param name="still">How far a tap can move.</param>
        public void Update(float dt, float still) {
            if (Ended) Ended = Moved = Sideways = false;
            TouchCollection touches = InputHelper.NewTouch;
            if (!Down) {
                foreach (TouchLocation t in touches) {
                    if (t.State != TouchLocationState.Pressed) continue;
                    (_id, Start, _at, Speed, Down) = (t.Id, t.Position, t.Position, 0f, true);
                    break;
                }
                return;
            }
            bool there = touches.FindById(_id, out TouchLocation finger);
            if (there) {
                float x = finger.Position.X - _at.X;
                // A finger that lifts doesn't move anymore, which shouldn't slow it down.
                if (dt > 0f && (x != 0f || finger.State == TouchLocationState.Moved)) Speed = MathHelper.Lerp(Speed, x / dt, 0.4f);
                _at = finger.Position;
            }
            Vector2 d = _at - Start;
            if (!Moved && d.LengthSquared() > still * still) {
                Moved = true;
                Sideways = MathF.Abs(d.X) > MathF.Abs(d.Y) * 1.3f;
            }
            if (there && finger.State != TouchLocationState.Released) return;
            Down = false;
            Ended = true;
        }

        int _id;
        Vector2 _at;
    }
}
