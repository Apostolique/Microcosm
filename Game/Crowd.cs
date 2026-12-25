using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>The tiny ciliates that gather around the biggest debris, and the blurry shapes far above and below everything else.
    /// Nobody eats them, and they only look alive.</summary>
    public sealed class Crowd {
        struct Swimmer {
            public Vector2 Position;
            public float Z, Angle, Turn, Size, Speed, Goal, Timer, Seed;
            /// <summary>Which patch it stays around, or -1.</summary>
            public int Patch;
        }
        struct Shape {
            public Vector2 Position;
            public float Z, Size, Long, Angle, Density;
            public Ink Ink;
        }

        const int PerPatch = 125, Loners = 70;
        const int Slices = 6;

        public void Fill(World w) {
            _swimmers = new Swimmer[w.Patches.Count * PerPatch + Loners];
            for (int i = 0; i < _swimmers.Length; i++) {
                ref Swimmer s = ref _swimmers[i];
                s.Patch = i / PerPatch < w.Patches.Count ? i / PerPatch : -1;
                s.Size = Rng.Range(0.75f, 1.2f);
                s.Angle = Rng.Angle();
                s.Seed = Rng.Next();
                s.Timer = Rng.Range(0f, 3f);
                if (s.Patch < 0) {
                    s.Position = new Vector2(Rng.Next(), Rng.Next()) * World.Size;
                    s.Z = Rng.Range(-34f, 34f);
                } else {
                    s.Position = Around(w, s.Patch, 1f);
                    s.Z = Math.Clamp(w.Patches[s.Patch].Z * 0.4f + Rng.Bell() * 20f, -36f, 36f);
                }
            }
            _shapes = new Shape[w.Patches.Count * 9 + 12];
            for (int i = 0; i < _shapes.Length; i++) {
                ref Shape s = ref _shapes[i];
                int patch = i / 9;
                s.Position = patch < w.Patches.Count ? Around(w, patch, 1.5f) : new Vector2(Rng.Next(), Rng.Next()) * World.Size;
                s.Z = (Rng.Next() < 0.7f ? 1f : -1f) * Rng.Range(64f, 100f);
                s.Size = 11f + 24f * Rng.Next() * Rng.Next();
                s.Long = Rng.Next() < 0.6f ? 1f : Rng.Range(1.2f, 1.9f);
                s.Angle = Rng.Angle();
                s.Density = Rng.Range(0.35f, 0.75f);
                float kind = Rng.Next();
                s.Ink = kind < 0.4f ? Ink.Golden : kind < 0.65f ? Ink.Olive : kind < 0.8f ? Ink.Lime : _pale;
            }
        }
        /// <summary>A spot near the middle of a patch most of the time. Patches are longer than they're wide.</summary>
        static Vector2 Around(World w, int patch, float spread) {
            Clump c = w.Patches[patch];
            float a = patch * 2.1f, reach = (c.Radius * 0.5f + 110f) * spread;
            var u = new Vector2(MathF.Cos(a), MathF.Sin(a));
            return World.Home(c.Position + u * (Rng.Bell() * reach * 1.7f) + new Vector2(-u.Y, u.X) * (Rng.Bell() * reach * 0.8f));
        }

        public void Update(World w, float dt, Vector2 camera, Vector2 halfView) {
            halfView = Vector2.Max(halfView, new Vector2(20f));
            _slice = (_slice + 1) % Slices;
            for (int i = 0; i < _swimmers.Length; i++) {
                ref Swimmer s = ref _swimmers[i];
                Vector2 d = World.Delta(camera, s.Position);
                bool near = MathF.Abs(d.X) < halfView.X + 60f && MathF.Abs(d.Y) < halfView.Y + 60f;
                if (near) Step(w, ref s, dt, w.FlowInView(d, halfView));
                else if (i % Slices == _slice) Step(w, ref s, dt * Slices, Vector2.Zero);
            }
            for (int i = _slice; i < _shapes.Length; i += Slices) _shapes[i].Position = World.Home(_shapes[i].Position + w.Flow(_shapes[i].Position, _shapes[i].Z) * (dt * Slices * 0.3f));
        }
        static void Step(World w, ref Swimmer s, float dt, Vector2 flow) {
            s.Timer -= dt;
            if (s.Timer < 0f) {
                // It sits still to filter the water, then it slides or darts off to another spot.
                bool rests = s.Goal > 0f && Rng.Next() < 0.75f;
                bool darts = Rng.Next() < 0.3f;
                s.Goal = rests ? 0f : darts ? Rng.Range(150f, 260f) : Rng.Range(18f, 60f);
                s.Timer = rests ? Rng.Range(0.6f, 5f) : darts ? Rng.Range(0.12f, 0.4f) : Rng.Range(0.6f, 2.6f);
                s.Turn = Rng.Bell() * (darts ? 1f : 1.8f);
                if (!rests) {
                    s.Angle += Rng.Bell() * 0.9f;
                    if (s.Patch >= 0) {
                        Clump c = w.Patches[s.Patch];
                        Vector2 home = World.Delta(s.Position, c.Position);
                        if (home.Length() > c.Radius * 0.5f + 240f) s.Angle = MathF.Atan2(home.Y, home.X) + Rng.Bell() * 0.6f;
                    }
                }
            }
            s.Speed += (s.Goal - s.Speed) * MathF.Min(dt * 9f, 1f);
            s.Angle += (s.Turn * MathF.Min(s.Speed / 40f, 1f) + 0.25f * MathF.Sin(w.Time * 1.3f + s.Seed * 40f)) * dt;
            s.Z = Math.Clamp(s.Z + MathF.Sin(s.Seed * 30f + w.Time * 0.4f) * s.Speed * 0.06f * dt, -38f, 38f);
            s.Position = World.Home(s.Position + (new Vector2(MathF.Cos(s.Angle), MathF.Sin(s.Angle)) * s.Speed + flow * 0.8f) * dt);
        }

        public void Draw(Canvas c) {
            foreach (ref Shape s in _shapes.AsSpan()) {
                if (!c.Visible(s.Position, s.Size * s.Long, s.Z)) continue;
                c.Blob(c.At(s.Position, s.Z), s.Size * s.Long, s.Size, new Vector2(MathF.Cos(s.Angle), MathF.Sin(s.Angle)), s.Ink, 1.2f, s.Density, 0f, 0.4f, 3, 0.7f);
            }
            foreach (ref Swimmer s in _swimmers.AsSpan()) {
                if (c.Visible(s.Position, 24f, s.Z)) Draw(c, s);
            }
        }
        static void Draw(Canvas c, in Swimmer s) {
            Vector3 at = c.At(s.Position, s.Z);
            // It wobbles around its axis while it swims.
            float roll = c.Time * (1f + s.Speed * 0.05f) + s.Seed * 50f, a = s.Angle + 0.1f * MathF.Sin(roll * 2f) * MathF.Min(s.Speed / 30f, 1f);
            var f = new Vector2(MathF.Cos(a), MathF.Sin(a));
            var n = new Vector2(-f.Y, f.X);
            float l = 10.5f * s.Size, r = 4.7f * s.Size;
            int seed = (int)(s.Seed * 60f);
            c.Blob(at, l, r, f, _pale, 2.3f, 0.42f, 0.25f, 0.45f, seed);
            if (c.Detail * r < 8f) return;
            Vector3 Inside(float x, float y) => at + new Vector3(f * (x * l) + n * (y * r), 0f);
            c.Bead(Inside(0.38f, 0.12f * MathF.Sin(roll)), r * 0.44f, _pale, 0.9f, 0.4f, 0f, 0.5f, seed);
            float pulse = (c.Time * 0.13f + s.Seed * 7f) % 1f;
            c.Bead(Inside(-0.72f, 0.1f), r * 0.34f * MathF.Sqrt(pulse), Ink.Water, -0.9f, 0f, 0.4f);
            for (int i = 0; i < 4; i++) {
                float h = Rng.Hash(seed * 5 + i);
                c.Bead(Inside(-0.45f + 0.24f * i, 0.55f * MathF.Sin(roll * 0.5f + h * 6f)), r * (0.16f + 0.14f * h), i == 1 ? Ink.Lime : i == 2 ? Ink.Golden : _pale, 0.8f, 0.7f);
            }
            if (c.Detail < 2f) return;
            Span<Vector3> hair = stackalloc Vector3[3];
            // The hairs stick out while it rests, and beat when it moves.
            float beat = MathF.Min(s.Speed / 30f, 1f);
            for (int i = 0; i < 18; i++) {
                float x = -0.8f + 1.6f * (i / 2) / 8f, side = i % 2 == 0 ? 1f : -1f, y = MathF.Sqrt(1f - x * x);
                float lean = x * 0.7f - beat * (0.5f + 0.5f * MathF.Sin(c.Time * 38f + i * 1.3f));
                Vector2 d = Vector2.Normalize(n * side + f * lean);
                hair[0] = Inside(x, y * side * 0.96f);
                hair[1] = hair[0] + new Vector3(d * (3.1f * s.Size), 0f);
                hair[2] = hair[1] + new Vector3((d + f * (0.25f - beat * 0.7f)) * (2.6f * s.Size), 0f);
                c.Thread(hair, 0.13f, 0.07f, Ink.Cytoplasm, 0.9f, 0.7f);
            }
            hair[0] = Inside(-0.98f, 0f);
            hair[1] = hair[0] - new Vector3(f * (5f * s.Size) + n * (0.5f * MathF.Sin(c.Time * 3f + s.Seed * 9f)), 0f);
            hair[2] = hair[1] - new Vector3(f * (5f * s.Size) + n * (1.3f * MathF.Sin(c.Time * 3f + s.Seed * 9f)), 0f);
            c.Thread(hair, 0.16f, 0.08f, Ink.Cytoplasm, 1f, 0.8f);
        }

        Swimmer[] _swimmers = [];
        Shape[] _shapes = [];
        int _slice;
        static readonly Ink _pale = new(0.78f, 0.77f, 0.66f);
    }
}
