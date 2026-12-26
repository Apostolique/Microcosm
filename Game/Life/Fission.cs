using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A cell that turns into two. The waist gets thinner while each half gets its own set of everything, then they come apart and
    /// grow back to their full size.
    /// </summary>
    public sealed class Fission(float grown = 1f) {
        const float Seconds = 26f, Grows = 90f, Stretch = 0.12f;

        /// <summary>From 0 to 1, how far along it is. It's 0 when nothing is going on.</summary>
        public float Split { get; private set; }
        /// <summary>How long the cell is next to a full size one.</summary>
        public float Grown { get; private set; } = grown;
        /// <summary>How long each half is when they come apart.</summary>
        public const float Born = 0.5f * (1f + Stretch);

        public bool Going => Split > 0f;
        public bool Ready => !Going && Grown >= 1f;
        public float Long => Grown * (1f + Stretch * Split);
        /// <summary>A young cell is stubby.</summary>
        public float Wide => MathF.Pow(Grown, 0.35f);
        /// <summary>It barely moves while it divides.</summary>
        public float Pace => Going ? 0.3f : 1f;
        public Moment Moment => Going ? new Moment(Split < 0.6f ? 0.9f : 0.45f, "dividing") : default;

        public void Start() => Split = 0.001f;
        /// <summary>Returns true when the two halves come apart.</summary>
        public bool Update(float dt) {
            if (!Going) {
                Grown = MathF.Min(Grown + dt / Grows, 1f);
                return false;
            }
            Split += dt / Seconds;
            if (Split < 1f) return false;
            Split = 0f;
            Grown = Born;
            return true;
        }

        /// <summary>The outline goes from one cell to two. `shape` gives the width at a point along a whole cell.</summary>
        public float Waist(float s, Func<float, float> shape) =>
            Going ? MathHelper.Lerp(shape(s), shape(s < 0.5f ? s * 2f : s * 2f - 1f) * Narrow, Ease(Split)) : shape(s);

        /// <summary>From 0 to 1, how far the outline is from one cell to two, and how far what's inside moved to its half.</summary>
        public float Amount => Ease(Split);
        public float Near => Ease(Split * 2f);

        public int Halves => Going ? 2 : 1;
        /// <summary>Whatever gets drawn next goes in one of the halves. Returns what `Leave` needs.</summary>
        public float Enter(Canvas c, Body body, int half) {
            float fade = c.Fade, k = Ease(Split * 2f);
            if (!Going) return fade;
            body.From = half * 0.5f;
            body.Span = half == 0 ? 1f - 0.5f * k : 0.5f;
            if (half == 1) c.Fade = fade * k;
            return fade;
        }
        public static void Leave(Canvas c, Body body, float fade) {
            body.From = 0f;
            body.Span = 1f;
            c.Fade = fade;
        }

        /// <summary>How wide each half is when they come apart.</summary>
        public static readonly float Narrow = MathF.Pow(Born, 0.35f);
        static float Ease(float t) {
            t = Math.Clamp(t, 0f, 1f);
            return t * t * (3f - 2f * t);
        }
    }
}
