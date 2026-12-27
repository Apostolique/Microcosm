using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>One of the many small things that aren't in `World.Organisms`, so that it can be followed too.</summary>
    /// <param name="size">How long it is.</param>
    /// <param name="where">Where it is now, or null once it's gone.</param>
    public sealed class Mote(string label, float size, Func<Vector3?> where) : Organism {
        public override string Label => label;
        public override float GoodView => MathF.Max(size * 14f, Microscope.MinView);
        public override void Update(World w, float dt) {
            if (where() is { } at) (Position, Z) = (new Vector2(at.X, at.Y), at.Z);
            else Gone = true;
        }
        public override void Draw(Canvas c) { }
    }
}
