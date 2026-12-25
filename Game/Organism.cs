using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    public abstract class Organism {
        public Vector2 Position;
        public float Z;
        public float Heading;
        /// <summary>Reaches past everything it draws.</summary>
        public float Radius = 50f;
        public bool Gone;
        /// <summary>From 0, starved, to about 1. Everyone spends it, and gets it back from light or from food.</summary>
        public float Energy = Rng.Range(0.5f, 0.95f);
        /// <summary>Who's swallowing it.</summary>
        internal Organism Captor;
        internal float Caught;

        /// <summary>Energy that a hunter gets out of it.</summary>
        public virtual float Meat => 0f;
        /// <summary>What it looks like inside a stomach.</summary>
        public virtual Ink Tint => Ink.Cytoplasm;
        public virtual float Bite => 3f;
        /// <summary>Where it swallows.</summary>
        public virtual Vector2 Mouth => Position;
        /// <summary>How many seconds it takes to pull something in.</summary>
        public virtual float Grip => 0.7f;
        public virtual void Digest(Organism prey) => Energy = MathF.Min(Energy + prey.Meat, 1.5f);
        /// <summary>Follows along after something else moved it.</summary>
        public virtual void Carried() { }
        protected virtual void Die(World w) => Gone = true;
        /// <summary>Spends energy. Without a meal, a full one lasts the given number of seconds.</summary>
        protected void Live(World w, float dt, float seconds) {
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
        /// <summary>Time that went by since the last update, when it's too far away to update every frame.</summary>
        internal float Owed;

        /// <summary>What the label says. Null for things that aren't worth a visit.</summary>
        public virtual string Name => null;
        /// <summary>Height of the view that shows it best, in micrometers.</summary>
        public virtual float GoodView => MathF.Max(Radius * 2.6f, 70f);
        /// <summary>Where to look when following it.</summary>
        public virtual Vector2 Center => Position;
        public virtual float CenterZ => Z;

        public abstract void Update(World w, float dt);
        public abstract void Draw(Canvas c);

        protected Vector2 Direction => new(MathF.Cos(Heading), MathF.Sin(Heading));
        protected static float Bump(float x, float at, float width) => MathF.Exp(-(x - at) * (x - at) / (width * width));
    }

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
