using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    public abstract class Organism {
        public Vector2 Position;
        public float Z;
        public float Heading;
        /// <summary>Reaches past everything it draws, measured from `Center`.</summary>
        public float Radius = 50f;
        /// <summary>The same, for something whose `Radius` has to say how big it is instead.</summary>
        public virtual float Extent => Radius;
        public bool Gone;
        /// <summary>From 0, starved, to about 1. Everyone spends it, and gets it back from light or from food.</summary>
        public float Energy = Rng.Range(0.5f, 0.95f);
        /// <summary>Who's swallowing it.</summary>
        internal Organism Captor;
        internal float Caught;

        /// <summary>What's left of it, once it died.</summary>
        internal Organism Heir;
        internal float FedAt = float.MinValue;

        /// <summary>What it's doing, when that's worth watching.</summary>
        public virtual Moment Moment(World w) {
            if (_lasts > 0f && Energy * _lasts < 9f) return new Moment(0.8f, "starving");
            // Most of them swallow before anyone could get there, though it's worth staying for.
            return w.Time - FedAt < 1f ? new Moment(Grip > 2f ? 0.7f : 0.3f, "feeding") : default;
        }

        /// <summary>Energy that a hunter gets out of it.</summary>
        public virtual float Meat => 0f;
        /// <summary>What it looks like inside a stomach.</summary>
        public virtual Ink Tint => Ink.Cytoplasm;
        public virtual float Bite => 3f;
        /// <summary>Where it swallows.</summary>
        public virtual Vector2 Mouth => Position;
        /// <summary>How many seconds it takes to pull something in.</summary>
        public virtual float Grip => 0.7f;
        /// <summary>Half of how wide it is.</summary>
        public virtual float Girth => 8f;
        public virtual float HalfLength => Girth;
        /// <summary>How much of it is digested, from 0 to 1, when it can still be seen inside of what ate it.</summary>
        internal float Melted;
        /// <summary>How much of its hair and whips it pulled in since it got caught, from 0 to 1.</summary>
        internal float Limp;
        /// <summary>How much of what's inside of it is gone, from 0 to 1. Only the skin is left at the end.</summary>
        internal float Drained;
        /// <summary>Where something waits right before it goes in, and which way it lines up.</summary>
        protected virtual void Door(Organism prey, out Vector2 at, out Vector2 way) {
            way = Direction;
            at = Mouth + way * prey.HalfLength;
        }
        /// <summary>The door of something round that takes its food in from any side.</summary>
        protected void Edge(Organism prey, float size, out Vector2 at, out Vector2 way) {
            Vector2 d = World.Delta(Position, prey.Position);
            way = d.LengthSquared() > 0.01f ? Vector2.Normalize(d) : Direction;
            at = Position + way * (size + prey.HalfLength * 0.8f);
        }
        /// <summary>Turns to lie along a direction, with whichever end is closer.</summary>
        internal void LineUp(Vector2 way, float k) {
            float turn = MathHelper.WrapAngle(MathF.Atan2(way.Y, way.X) - Heading);
            if (MathF.Abs(turn) > MathHelper.PiOver2) turn -= MathF.Sign(turn) * MathF.PI;
            Heading += turn * k;
        }
        /// <summary>Pulls something in for one step. Returns true once it's on its way down, which is up to the `Gut` from there.</summary>
        internal virtual bool Take(World w, Organism prey, float dt) {
            prey.Caught += dt;
            float k = 1f - MathF.Exp(-dt * 5f / Grip);
            Door(prey, out Vector2 at, out Vector2 way);
            prey.Position += World.Delta(prey.Position, at) * k;
            prey.Z = MathHelper.Lerp(prey.Z, CenterZ, k);
            prey.LineUp(way, k);
            prey.Carried();
            if (prey.Caught < Grip) return false;
            w.Say(Audio.Cue.Gulp, Mouth, CenterZ, 0.4f + prey.Bite * 0.07f);
            return true;
        }
        public virtual void Digest(Organism prey) => Energy = MathF.Min(Energy + prey.Meat, 1.5f);
        /// <summary>Follows along after something else moved it.</summary>
        public virtual void Carried() { }
        protected virtual void Die(World w) => Gone = true;
        /// <summary>Kills it on the spot.</summary>
        internal void Poison(World w) {
            if (Gone) return;
            Die(w);
            Gone = true;
        }
        /// <summary>Spends energy. Without a meal, a full one lasts the given number of seconds.</summary>
        protected void Live(World w, float dt, float seconds) {
            _lasts = seconds;
            Energy -= dt / seconds;
            if (Energy > 0f || Gone) return;
            Die(w);
            Gone = true;
        }
        /// <summary>How much to turn to face a direction, from -pi to pi.</summary>
        protected float Toward(Vector2 d) {
            Vector2 f = Direction;
            return MathF.Atan2(f.X * d.Y - f.Y * d.X, f.X * d.X + f.Y * d.Y);
        }
        float _lasts;
        /// <summary>Time that went by since the last update, when it's too far away to update every frame.</summary>
        internal float Owed;

        /// <summary>What the label says. Null for things that aren't worth a visit.</summary>
        public virtual string Name => null;
        /// <summary>What it's called when someone taps on it. Everything that can be seen should have one.</summary>
        public virtual string Label => Name;
        /// <summary>Height of the view that shows it best, in micrometers.</summary>
        public virtual float GoodView => MathF.Max(Radius * 2.6f, 70f);
        /// <summary>Where to look when following it.</summary>
        public virtual Vector2 Center => Position;
        public virtual float CenterZ => Z;

        public abstract void Update(World w, float dt);
        public abstract void Draw(Canvas c);

        /// <summary>How fast it turns toward the busy patches, in radians per second. It's 0 for whatever lives everywhere.</summary>
        public virtual float Homing => 0f;
        /// <summary>Some of them stay out in the open water.</summary>
        internal readonly bool Loner = Rng.Next() < 0.3f;
        internal void Home(World w, float dt) {
            if (Loner || Homing <= 0f || w.Patches.Count == 0) return;
            float least = float.MaxValue, edge = 0f;
            Vector2 way = default;
            foreach (Clump c in w.Patches) {
                Vector2 d = World.Delta(Position, c.Position);
                float l = d.LengthSquared();
                if (l >= least) continue;
                (least, way, edge) = (l, d, c.Radius * 0.5f + 230f);
            }
            if (least > edge * edge) Heading += Math.Clamp(Toward(way), -1f, 1f) * Homing * dt;
        }

        /// <summary>How fast it turns toward the light when the rest is dark, in radians per second.</summary>
        public virtual float Sunny => 0f;
        /// <summary>Swims to the light, and turns back when it's about to leave it. Returns false when it has no reason to.</summary>
        internal bool Seek(World w, float dt) {
            // It has to fit in there too.
            if (w.Spot <= 0f || Sunny <= 0f || Girth > w.Spot * 0.4f) return false;
            Vector2 way = World.Delta(Position, w.Light);
            float far = way.Length(), near = w.Spot * 0.75f;
            if (far < near) return true;
            // The glow doesn't reach that far.
            float bright = Math.Clamp((1100f - far) / 500f, 0f, 1f);
            Heading += Math.Clamp(Toward(way) * 1.5f, -1f, 1f) * Sunny * bright * dt;
            return bright > 0f;
        }

        /// <summary>How hard it is to push. Nothing touches it when it's 0.</summary>
        public virtual float Weight => 0f;
        /// <summary>Whether it wants to swallow the other, which has to get close for that.</summary>
        public virtual bool Eats(Organism o) => false;
        /// <summary>Adds the discs that stand for its body.</summary>
        public virtual void Outline(Contacts c) { }
        /// <summary>Something bumped into it.</summary>
        public virtual void Touched(World w, in Touch t, float dt) {
            Position += t.Push;
            Heading += t.Turn;
            Z = Math.Clamp(Z + t.Lift, -World.Depth, World.Depth);
        }
        /// <summary>Someone tapped on the glass right above it.</summary>
        public virtual void Tapped(World w) { }
        /// <summary>Whether a tap goes to anything else that's there first.</summary>
        internal virtual bool Backdrop => false;
        /// <summary>What to follow when someone taps on a part of it.</summary>
        internal virtual Organism PartAt(Vector2 at) => this;
        /// <summary>1 to turn left or -1 to turn right, whichever leads away from what it touched.</summary>
        protected float Away(in Touch t) {
            Vector2 f = Direction;
            return f.X * t.Normal.Y >= f.Y * t.Normal.X ? 1f : -1f;
        }

        internal Vector2 Facing => Direction;
        protected Vector2 Direction => new(MathF.Cos(Heading), MathF.Sin(Heading));
        protected static float Bump(float x, float at, float width) => MathF.Exp(-(x - at) * (x - at) / (width * width));
    }

    /// <summary>Something worth watching.</summary>
    /// <param name="Interest">From 0 to 1. The tour leaves what it's looking at for anything from 0.5 up.</param>
    /// <param name="What">How the caption says it, or null.</param>
    public readonly record struct Moment(float Interest, string What);

    /// <summary>Random numbers for the whole simulation, seeded so that a run can be repeated.</summary>
    public static class Rng {
        static uint _s = 7;
        public static void Seed(int seed) => _s = (uint)seed * 2654435761u | 1u;
        // Xorshift. `System.Random` with a seed is several times slower, and the plankton asks for a lot of numbers.
        public static float Next() {
            _s ^= _s << 13;
            _s ^= _s >> 17;
            _s ^= _s << 5;
            return (_s >> 8) * (1f / 16777216f);
        }
        public static float Range(float a, float b) => a + (b - a) * Next();
        public static int Int(int n) => Math.Min((int)(Next() * n), n - 1);
        public static bool Chance(float perSecond, float dt) => Next() < perSecond * dt;
        public static float Bell() => (Next() + Next() + Next() - 1.5f) * 1.35f;
        public static float Angle() => Next() * MathHelper.TwoPi;
        public static Vector2 Disc() {
            float a = Angle(), r = MathF.Sqrt(Next());
            return new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r);
        }
        /// <summary>The same number every time for the same input.</summary>
        public static float Hash(int n) {
            uint h = (uint)n * 2654435761u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }
}
