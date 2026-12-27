using System;
using System.Collections.Generic;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>Where the drop comes from.</summary>
    public enum Sample { Pond, Sea, Moss }

    /// <summary>A drop of water between two slides. It wraps around at its edges, so the stage can move forever.</summary>
    public sealed class World(Sample sample = Sample.Pond) {
        public readonly Sample Sample = sample;
        /// <summary>Width and height, in micrometers.</summary>
        public const float Size = 2600f;
        /// <summary>The water goes from -Depth to Depth.</summary>
        public const float Depth = 42f;

        public readonly List<Organism> Organisms = [];
        public readonly Plankton Plankton = new();
        public readonly Crowd Crowd = new();
        /// <summary>The biggest debris, where life is crowded. It's open water in between.</summary>
        public readonly List<Clump> Patches = [];
        public float Time { get; private set; }
        /// <summary>Radius of the only light there is, or 0 when there's light everywhere.</summary>
        public float Spot { get; private set; }
        /// <summary>The middle of that light.</summary>
        public Vector2 Light => _camera;

        /// <summary>The shortest way from a to b.</summary>
        public static Vector2 Delta(Vector2 a, Vector2 b) => new(Wrap(b.X - a.X), Wrap(b.Y - a.Y));
        static float Wrap(float d) => d > Size * 0.5f ? (d > Size * 1.5f ? d - Size * MathF.Round(d / Size) : d - Size) : d < -Size * 0.5f ? (d < -Size * 1.5f ? d - Size * MathF.Round(d / Size) : d + Size) : d;

        /// <summary>Something that pushes water: a jet along `Direction` that comes back around the sides.</summary>
        public struct Jet {
            public Vector2 Position, Push;
            public float Reach, Z;
        }
        /// <summary>A sound that something made.</summary>
        public readonly record struct Noise(Cue Cue, Vector2 Position, float Z, float Size);
        /// <summary>What pushed the water during the last step, and what could be heard.</summary>
        public IReadOnlyList<Jet> Currents => _nextJets;
        public readonly List<Noise> Noises = [];
        public void Say(Cue cue, Vector2 position, float z, float size = 1f) => Noises.Add(new Noise(cue, position, z, size));

        /// <summary>Adds a push on the water for the next step, in micrometers per second.</summary>
        public void Stir(Vector2 position, float z, Vector2 push, float reach) => _nextJets.Add(new Jet { Position = position, Z = z, Push = push, Reach = reach });

        /// <summary>The slow drift of the whole drop.</summary>
        Vector2 Tide(Vector2 p) {
            float t = Time * 0.02f;
            const float k = MathHelper.TwoPi / Size;
            return new Vector2(
                MathF.Sin(p.Y * k * 2f + t) + 0.6f * MathF.Sin(p.Y * k * 5f - t * 1.7f),
                MathF.Sin(p.X * k * 2f - t * 1.3f) + 0.6f * MathF.Sin(p.X * k * 4f + t)) * 0.9f;
        }

        const int GridX = 44, GridY = 26;
        /// <summary>The flow around the view, sampled on a coarse grid because thousands of specks read it.</summary>
        void SampleFlow(Vector2 camera, Vector2 halfView) {
            _gridCorner = camera - halfView * 1.12f;
            _gridCell = new Vector2(halfView.X * 2.24f / (GridX - 1), halfView.Y * 2.24f / (GridY - 1));
            for (int y = 0; y < GridY; y++) {
                for (int x = 0; x < GridX; x++) _grid[y * GridX + x] = Tide(_gridCorner + new Vector2(x, y) * _gridCell);
            }
            foreach (Jet j in _jets) {
                Vector2 at = Delta(camera, j.Position) + halfView * 1.12f;
                float reach = j.Reach * 5f;
                int x0 = Math.Max((int)((at.X - reach) / _gridCell.X), 0), x1 = Math.Min((int)((at.X + reach) / _gridCell.X) + 1, GridX - 1);
                int y0 = Math.Max((int)((at.Y - reach) / _gridCell.Y), 0), y1 = Math.Min((int)((at.Y + reach) / _gridCell.Y) + 1, GridY - 1);
                for (int y = y0; y <= y1; y++) {
                    for (int x = x0; x <= x1; x++) _grid[y * GridX + x] += Pull(j, new Vector2(x, y) * _gridCell - at);
                }
            }
        }
        public Vector2 FlowInView(Vector2 fromCamera, Vector2 halfView) {
            float fx = Math.Clamp((fromCamera.X + halfView.X * 1.12f) / _gridCell.X, 0f, GridX - 1.001f);
            float fy = Math.Clamp((fromCamera.Y + halfView.Y * 1.12f) / _gridCell.Y, 0f, GridY - 1.001f);
            int x = (int)fx, y = (int)fy;
            fx -= x;
            fy -= y;
            int i = y * GridX + x;
            return Vector2.Lerp(Vector2.Lerp(_grid[i], _grid[i + 1], fx), Vector2.Lerp(_grid[i + GridX], _grid[i + GridX + 1], fx), fy);
        }
        static Vector2 Pull(in Jet j, Vector2 d) {
            float r2 = d.LengthSquared();
            float reach = j.Reach * 5f;
            if (r2 > reach * reach) return Vector2.Zero;
            float r = MathF.Sqrt(r2);
            float near = j.Reach / (r + j.Reach);
            float fade = 1f - r / reach;
            Vector2 dir = r > 0.01f ? d / r : Vector2.Zero;
            return (j.Push * 0.5f + dir * (Vector2.Dot(dir, j.Push) * 0.9f)) * (near * fade * fade);
        }

        public Vector2 Flow(Vector2 p, float z) {
            Vector2 v = Tide(p);
            foreach (Jet j in _jets) {
                v += Pull(j, Delta(j.Position, p)) / (1f + MathF.Abs(z - j.Z) * 0.04f);
            }
            return v;
        }

        /// <param name="spot">Radius of the light around the camera, or 0 when there's light everywhere.</param>
        public void Update(float dt, Vector2 camera, Vector2 halfView, float spot = 0f) {
            Time += dt;
            Spot = spot;
            _camera = camera;
            _halfView = halfView;
            Nutrients *= MathF.Exp(-dt / 300f);
            (_jets, _nextJets) = (_nextJets, _jets);
            _nextJets.Clear();
            Noises.Clear();

            _tick++;
            SampleFlow(camera, Vector2.Max(halfView, new Vector2(20f)));
            for (int i = 0; i < Organisms.Count; i++) {
                Organism o = Organisms[i];
                o.Owed += dt;
                Vector2 d = Delta(camera, o.Center);
                float margin = o.Extent + 80f;
                bool near = MathF.Abs(d.X) < halfView.X + margin && MathF.Abs(d.Y) < halfView.Y + margin;
                if (!near && (i + _tick) % 5 != 0) continue;
                float step = MathF.Min(o.Owed, 0.25f);
                o.Owed = 0f;
                if (o.Captor != null) Swallow(o, step);
                else {
                    o.Update(this, step);
                    if (!o.Seek(this, step)) o.Home(this, step);
                }
            }
            _contacts.Step(this, dt, camera, halfView);
            if (_births.Count > 0) {
                Organisms.AddRange(_births);
                _births.Clear();
            }
            for (int i = Organisms.Count - 1; i >= 0; i--) {
                Organism o = Organisms[i];
                if (o.Gone) Organisms.RemoveAt(i);
                else o.Position = Home(o.Position);
            }
            Plankton.Update(this, dt, camera, halfView);
            Crowd.Update(this, dt, camera, halfView);
            _visit -= dt;
            if (_visit < 0f) {
                _visit = 4f;
                Genesis.Visit(this);
            }
        }

        void Swallow(Organism prey, float dt) {
            Organism by = prey.Captor;
            if (by.Gone) {
                prey.Captor = null;
                prey.Caught = prey.Limp = prey.Drained = prey.Melted = 0f;
                return;
            }
            by.FedAt = Time;
            bool gone = by.Take(this, prey, dt);
            prey.Limp = MathF.Min(prey.Caught / by.Grip, 1f);
            if (!gone) return;
            prey.Gone = true;
            by.Digest(prey);
        }

        /// <summary>The closest one that a hunter wants, or null.</summary>
        public Organism Nearest(Vector2 at, float z, float reach, float depth, Func<Organism, bool> wanted) {
            Organism best = null;
            float least = reach * reach;
            foreach (Organism o in Organisms) {
                if (o.Gone || o.Captor != null || MathF.Abs(o.Z - z) > depth || !wanted(o)) continue;
                float d = Delta(at, o.Position).LengthSquared();
                if (d < least) {
                    least = d;
                    best = o;
                }
            }
            return best;
        }
        /// <summary>Whether someone is watching. Newcomers and cells that divide without a show wait until nobody is.</summary>
        public bool InView(Vector2 p, float margin) {
            Vector2 d = Delta(_camera, p);
            return MathF.Abs(d.X) < _halfView.X + margin && MathF.Abs(d.Y) < _halfView.Y + margin;
        }
        /// <summary>Whether there's room for one more, which gets less likely as a species fills its place in the drop.</summary>
        public bool Room<T>(int most) where T : Organism => Rng.Next() > (float)Count<T>() / most;

        public string Census() {
            var counts = new SortedDictionary<string, int>();
            int swim = 0, close = 0;
            foreach (Organism o in Organisms) {
                if (o.Homing > 0f) {
                    swim++;
                    if (Patches.Exists(p => Delta(p.Position, o.Position).Length() < 450f)) close++;
                }
                string name = o is SmallCiliate or Diatom ? o.Name.Split(' ')[0] : o.GetType().Name;
                counts[name] = counts.GetValueOrDefault(name) + 1;
            }
            return $"{Time,5:0} s  Gathered {100 * close / Math.Max(swim, 1)}%  Bacteria {Plankton.Alive}  " + string.Join("  ", System.Linq.Enumerable.Select(counts, k => $"{k.Key} {k.Value}"));
        }
        public static Vector2 Home(Vector2 p) => new(p.X - Size * MathF.Floor(p.X / Size), p.Y - Size * MathF.Floor(p.Y / Size));

        public void Add(Organism o) => _births.Add(o);
        public int Count<T>() where T : Organism {
            int n = 0;
            foreach (Organism o in Organisms) if (o is T) n++;
            foreach (Organism o in _births) if (o is T) n++;
            return n;
        }

        public int Count<T>(Func<T, bool> which) where T : Organism {
            int n = 0;
            foreach (Organism o in Organisms) if (o is T t && which(t)) n++;
            foreach (Organism o in _births) if (o is T t && which(t)) n++;
            return n;
        }

        public int CountDiatoms(bool slender) {
            int n = 0;
            foreach (Organism o in Organisms) if (o is Diatom { Empty: false } d && d.Long == slender) n++;
            return n;
        }
        public int CountSmall(bool jumper) {
            int n = 0;
            foreach (Organism o in Organisms) if (o is SmallCiliate s && s.Jumper == jumper) n++;
            return n;
        }

        /// <summary>Which way to turn to stay clear of debris, or zero.</summary>
        public Vector2 Avoid(Vector2 p, float z, float radius) {
            Vector2 away = Vector2.Zero;
            foreach (Organism o in Organisms) {
                if (o is not Clump c || MathF.Abs(c.Z - z) > c.Thickness + 14f) continue;
                Vector2 d = Delta(c.Position, p);
                float r = c.Radius * 0.62f + radius;
                float l2 = d.LengthSquared();
                if (l2 < r * r && l2 > 0.01f) away += d / MathF.Sqrt(l2);
            }
            return away;
        }

        public void Draw(Canvas c) {
            Plankton.Draw(c);
            Crowd.Draw(c);
            foreach (Organism o in Organisms) Draw(c, o);
        }
        static void Draw(Canvas c, Organism o) {
            Vector2 center = o.Center, near = Delta(c.Camera, center);
            // A wide view reaches almost all the way around, so it can see both ends of something across the seam.
            var far = new Vector2(near.X > 0f ? near.X - Size : near.X + Size, near.Y > 0f ? near.Y - Size : near.Y + Size);
            Draw(c, o, center, near);
            Draw(c, o, center, new Vector2(far.X, near.Y));
            Draw(c, o, center, new Vector2(near.X, far.Y));
            Draw(c, o, center, far);
        }
        static void Draw(Canvas c, Organism o, Vector2 center, Vector2 at) {
            if (!c.Sees(at, o.Extent, o.Z)) return;
            c.Around(center, at);
            c.Fade = 1f - o.Melted;
            o.Draw(c);
            c.Fade = 1f;
        }

        /// <summary>Finds what's under the finger, or null when it's only water.</summary>
        /// <param name="at">Where on it the tap landed, with its depth.</param>
        /// <param name="blurry">Whether there's only something too far out of focus to tell.</param>
        public Organism Find(Canvas c, Probe p, out Vector3 at, out bool blurry) {
            Organism best = null;
            float least = float.MaxValue, z = 0f;
            foreach (Organism o in Organisms) {
                if (o.Label == null) continue;
                p.Start(o.Backdrop);
                Draw(c, o);
                // The small ones go before what they're in front of.
                float cost = p.Cost + (o.Backdrop ? 1.2f : 0f) + 0.3f * MathF.Min(o.Radius / c.Span, 1f);
                if (!p.Hit || cost >= least) continue;
                (least, best, z) = (cost, o, p.Z);
            }
            best = Crowd.Find(c, p, ref least) ?? best;
            best = Plankton.Find(c, p, ref least) ?? best;
            at = new Vector3(c.Camera, c.Focus + z);
            blurry = best == null && Crowd.Blurry(c, p);
            return best?.PartAt(c.Camera);
        }
        /// <summary>What it costs to be small. It goes away once there's something to see.</summary>
        internal static float Small(Canvas c, float size) => Math.Clamp(1.2f - 40f * size / c.Span, 0.1f, 1f);

        readonly Vector2[] _grid = new Vector2[GridX * GridY];
        Vector2 _gridCorner, _gridCell = Vector2.One;
        readonly Contacts _contacts = new();
        int _tick;
        float _visit = 4f;
        Vector2 _camera, _halfView;
        /// <summary>What the dead left behind for the bacteria, from 0 to 1. It gets used up.</summary>
        public float Nutrients;
        List<Jet> _jets = [], _nextJets = [];
        readonly List<Organism> _births = [];
    }
}
