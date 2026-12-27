using System;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A water mold on a piece of debris. What's inside of its threads pours out into a bubble, splits up into hundreds of cells, and
    /// they swim off as soon as the bubble opens.
    /// </summary>
    public sealed class Pythium : Organism {
        /// <param name="facing">Away from the debris.</param>
        /// <param name="grown">0 for a spore that just settled, 1 for a full one.</param>
        public Pythium(Vector2 position, float z, float facing, float grown) {
            Position = position;
            Z = z;
            Heading = facing;
            _grown = grown;
            _threads = new Thread[7 + Rng.Int(4)];
            for (int i = 0; i < _threads.Length; i++) {
                float across = (i + 0.5f) / _threads.Length * 2f - 1f, angle = facing + across * 1.35f + Rng.Bell() * 0.15f;
                bool bears = i % 3 == 1;
                _threads[i] = Grow(new Vector3(Rng.Disc() * 15f, 0f), angle, bears ? Rng.Range(85f, 130f) : Rng.Range(110f, 240f), bears);
            }
            _twigs = new Thread[_threads.Length * 2];
            for (int i = 0; i < _twigs.Length; i++) {
                ref Thread from = ref _threads[i / 2];
                int at = 2 + Rng.Int(from.Points.Length - 5);
                Vector3 d = from.Points[at + 1] - from.Points[at];
                _twigs[i] = Grow(from.Points[at], MathF.Atan2(d.Y, d.X) + (i % 2 == 0 ? 1f : -1f) * Rng.Range(0.5f, 1.1f), Rng.Range(30f, 95f), false);
                _twigs[i].Start = at / (from.Points.Length - 1f);
            }
            // `Center` can be on a sac on the other side.
            Radius = 180f + MathF.Max(Longest(_threads), Longest(_twigs));
            int sacs = 0;
            foreach (ref Thread t in _threads.AsSpan()) if (t.Bears) sacs++;
            _sacs = new Sac[sacs];
            sacs = 0;
            for (int i = 0; i < _threads.Length; i++) {
                if (!_threads[i].Bears) continue;
                Vector3 d = _threads[i].Points[^1] - _threads[i].Points[^2];
                _sacs[sacs++] = new Sac(i, Vector2.Normalize(new Vector2(d.X, d.Y)), Rng.Range(20f, 90f) + sacs * 110f);
            }
        }

        const float Pour = 30f, Split = 80f, Open = 104f, Empty = 134f;
        public override string Name => "Pythium";
        public override float GoodView => _busy != null ? 190f : 380f;
        public override Vector2 Center => World.Home(Position + (_busy != null ? _busy.At : new Vector2(MathF.Cos(Heading), MathF.Sin(Heading)) * 70f));
        public override float CenterZ => _busy != null ? Z + _threads[_busy.Thread].Points[^1].Z : Z;
        public override Moment Moment(World w) => _busy == null ? default
            : _busy.Age > Open ? new Moment(0.95f, "releasing spores")
            : _busy.Age > Pour ? new Moment(_busy.Age > Split ? 0.7f : 0.45f, "dividing into spores")
            : new Moment(0.5f, "filling a spore sac");

        struct Thread {
            public Vector3[] Points;
            public bool Bears;
            /// <summary>Where it leaves its parent, from 0 to 1.</summary>
            public float Start;
        }
        static float Longest(Thread[] threads) {
            float far = 0f;
            foreach (Thread t in threads) foreach (Vector3 p in t.Points) far = MathF.Max(far, new Vector2(p.X, p.Y).Length());
            return far;
        }
        static Thread Grow(Vector3 at, float angle, float length, bool bears) {
            var p = new Vector3[12];
            float bend = Rng.Bell() * 0.09f, z = Rng.Bell() * (bears ? 0.2f : 1.2f);
            for (int i = 0; i < p.Length; i++) {
                p[i] = at;
                angle += bend + Rng.Bell() * 0.09f;
                at += new Vector3(MathF.Cos(angle), MathF.Sin(angle), 0f) * (length / (p.Length - 1f)) + new Vector3(0f, 0f, z);
            }
            return new Thread { Points = p, Bears = bears };
        }

        struct Cell {
            public Vector3 At;
            public float Leaves, Seed;
            public bool Out;
        }
        /// <summary>The bubble at the end of a thread.</summary>
        sealed class Sac {
            public Sac(int thread, Vector2 way, float wait) {
                Thread = thread;
                Way = way;
                Wait = wait;
                Refill();
            }
            public void Refill() {
                Size = Rng.Range(37f, 46f);
                // It opens on the side, never back toward the thread.
                float a = MathF.Atan2(Way.Y, Way.X) + Rng.Bell() * 1.1f;
                Mouth = new Vector2(MathF.Cos(a), MathF.Sin(a));
                int n = 0;
                Span<int> shells = [210, 118, 54, 16];
                float turn = Rng.Angle();
                for (int k = 0; k < shells.Length; k++) {
                    float r = 0.93f - 0.21f * k;
                    for (int i = 0; i < shells[k]; i++) {
                        // Evenly spread over a ball.
                        float up = 1f - 2f * (i + 0.5f) / shells[k], flat = MathF.Sqrt(1f - up * up), b = i * 2.39996f + turn + k;
                        var at = new Vector3(MathF.Cos(b) * flat, MathF.Sin(b) * flat, up) * r + new Vector3(Rng.Bell(), Rng.Bell(), Rng.Bell()) * 0.03f;
                        float late = 0.5f - 0.5f * (at.X * Mouth.X + at.Y * Mouth.Y);
                        Cells[n++] = new Cell { At = at, Leaves = MathF.Max(late * 0.72f + Rng.Range(-0.1f, 0.28f), 0f), Seed = Rng.Next() };
                    }
                }
            }
            public readonly int Thread;
            public readonly Vector2 Way;
            public Vector2 Mouth;
            /// <summary>Counted from the colony.</summary>
            public Vector2 At;
            /// <summary>`Wait` counts down to the next round, and `Age` counts up from there. `Full` is how much is stored in the thread behind it.</summary>
            public float Wait, Age, Size, Full;
            public int Rounds;
            public readonly Cell[] Cells = new Cell[398];
        }

        public override void Update(World w, float dt) {
            _time += dt;
            _grown = MathF.Min(_grown + dt / 70f, 1f);
            _busy = null;
            bool spent = true;
            foreach (Sac s in _sacs) {
                Vector3 tip = _threads[s.Thread].Points[^1];
                s.At = new Vector2(tip.X, tip.Y) + s.Way * (s.Size * 0.93f);
                if (s.Rounds >= 3) continue;
                spent = false;
                if (_grown < 1f) continue;
                if (s.Wait > 0f) {
                    s.Wait -= dt;
                    s.Full = MathF.Min(s.Full + dt / 45f, 1f);
                    continue;
                }
                if (s.Age == 0f) w.Say(Cue.Divide, World.Home(Position + s.At), Z);
                bool opens = s.Age <= Open && s.Age + dt > Open;
                s.Age += dt;
                s.Full = MathF.Max(1f - s.Age / Pour, 0f);
                if (opens) {
                    w.Say(Cue.Burst, World.Home(Position + s.At), Z, 1.2f);
                    w.Add(_swarm = new Swarm(World.Home(Position + s.At), Z));
                }
                if (s.Age > Open) Release(s);
                if (s.Age > Empty) {
                    s.Age = 0f;
                    s.Rounds++;
                    s.Wait = Rng.Range(90f, 200f);
                    s.Refill();
                    continue;
                }
                if (_busy == null || s.Age > _busy.Age) _busy = s;
            }
            if (!spent) return;
            // It used up what it was living on.
            _gone += dt / 50f;
            Gone = _gone >= 1f;
        }
        void Release(Sac s) {
            float k = (s.Age - Open) / (Empty - Open - 1f);
            for (int i = 0; i < s.Cells.Length; i++) {
                ref Cell c = ref s.Cells[i];
                if (c.Out || c.Leaves > k && k < 1f) continue;
                c.Out = true;
                Vector3 at = Place(s, c);
                _swarm?.Add(World.Home(Position + new Vector2(at.X, at.Y)), Z + at.Z, MathF.Atan2(s.Mouth.Y, s.Mouth.X) + Rng.Bell() * 0.9f);
            }
        }
        /// <summary>Where a cell is, counted from the colony.</summary>
        Vector3 Place(Sac s, in Cell c) {
            float size = Swell(s) * 0.94f, restless = Ease((s.Age - Split + 14f) / 26f), open = Ease((s.Age - Open + 2f) / 7f);
            var mouth = new Vector3(s.Mouth, 0f);
            Vector3 p = c.At * size;
            float ahead = MathF.Max(Vector3.Dot(c.At, mouth), 0f);
            // They push out where it opens, and those behind them close up.
            p += mouth * (open * size * (0.55f * ahead * ahead - 0.12f));
            float t = _time * (2.2f + 3f * c.Seed) + c.Seed * 90f, shake = restless * (0.8f + 1.5f * open);
            p += new Vector3(MathF.Sin(t) + MathF.Sin(t * 1.7f + 1f), MathF.Cos(t * 1.13f) + MathF.Sin(t * 2.1f), MathF.Sin(t * 0.8f)) * shake;
            p.Z *= 0.8f;
            return p + new Vector3(s.At, _threads[s.Thread].Points[^1].Z);
        }
        static float Swell(Sac s) => s.Size * (0.86f * MathF.Cbrt(Math.Clamp(s.Age / Pour, 0f, 1f)) + 0.14f * Ease((s.Age - Pour * 0.7f) / 45f));
        static float Ease(float x) {
            x = Math.Clamp(x, 0f, 1f);
            return x * x * (3f - 2f * x);
        }

        public override void Draw(Canvas c) {
            Vector3 o = c.At(Position, Z);
            float fade = c.Fade;
            c.Fade = fade * (1f - _gone);
            Span<Vector3> p = stackalloc Vector3[12];
            for (int i = 0; i < _threads.Length; i++) Draw(c, o, _threads[i], Ease(_grown * 1.3f), 1.9f, p, i);
            for (int i = 0; i < _twigs.Length; i++) Draw(c, o, _twigs[i], Ease((_grown - 0.35f * _twigs[i].Start - 0.2f) * 2.2f), 1.45f, p, i + 40);
            foreach (Sac s in _sacs) Draw(c, o, s);
            c.Fade = fade;
        }
        void Draw(Canvas c, Vector3 o, in Thread t, float grown, float width, Span<Vector3> p, int seed) {
            if (grown < 0.03f) return;
            for (int i = 0; i < p.Length; i++) p[i] = o + On(t, grown * i / (p.Length - 1f));
            c.Thread(p, width, width * 0.85f, _wall, 0.55f, 0.5f, 0.6f, 1e6f, true);
            if (c.Detail < 2f) return;
            // What's inside keeps streaming toward the tip.
            for (int i = 0; i < 26; i++) {
                float h = Rng.Hash(seed * 31 + i), g = Rng.Hash(seed * 47 + i), s = (h + _time * 0.02f * (0.5f + g)) % 1f;
                c.Bead(o + On(t, s * grown) + new Vector3((g - 0.5f) * width, (h - 0.5f) * width, 0f), 0.35f + 0.5f * g, i % 4 == 0 ? Ink.Golden : _goop, 0.6f, 0.45f);
            }
        }
        static Vector3 On(in Thread t, float s) {
            float f = Math.Clamp(s, 0f, 1f) * (t.Points.Length - 1);
            int i = Math.Min((int)f, t.Points.Length - 2);
            return Vector3.Lerp(t.Points[i], t.Points[i + 1], f - i);
        }

        void Draw(Canvas c, Vector3 o, Sac s) {
            ref Thread t = ref _threads[s.Thread];
            // The thread gets fat with what will pour out.
            float full = Ease(s.Full);
            for (int i = 0; i < 6 && _grown >= 1f; i++) {
                float at = 0.6f + 0.075f * i, wide = (4.5f + 3.5f * Rng.Hash(s.Thread * 9 + i)) * (0.45f + 0.55f * full);
                Vector3 a = o + On(t, at), d = On(t, at + 0.02f) - On(t, at);
                Vector2 way = d.X * d.X + d.Y * d.Y > 1e-6f ? Vector2.Normalize(new Vector2(d.X, d.Y)) : s.Way;
                c.Blob(a, 8.5f, wide, way, _wall, 0.6f, 0.2f, 0.8f, 0.3f, i);
                if (full > 0.02f) c.Blob(a, 8f, wide * 0.9f, way, _dark, 1f * full, 1.1f * full, 0f, 0.85f, i * 5 + 1, 0.7f);
            }
            if (s.Age <= 0f) return;

            Vector3 middle = o + new Vector3(s.At, t.Points[^1].Z);
            float size = Swell(s), split = Ease((s.Age - Pour * 0.5f) / 50f), open = Ease((s.Age - Open) / 3f);
            float pour = Math.Clamp(s.Age / Pour, 0f, 1f);
            // It fills up from the thread, so it's a bulge there at first.
            middle -= new Vector3(s.Way * ((s.Size - size) * 0.93f), 0f);
            if (s.Age < Pour) {
                Vector3 neck = o + t.Points[^1];
                for (int i = 0; i < 14; i++) {
                    float k = (Rng.Hash(i * 7 + 2) + _time * 0.45f) % 1f;
                    c.Bead(Vector3.Lerp(o + On(t, 0.9f), neck + new Vector3(s.Way * size * 0.7f, 0f), k) + new Vector3((Rng.Hash(i) - 0.5f) * 2.6f, (Rng.Hash(i + 50) - 0.5f) * 2.6f, 0f), 0.8f + Rng.Hash(i + 9), _dark, 0.9f, 1f);
                }
            }
            float dark = (1f - 0.65f * split) * (1f - Ease((s.Age - Split) / 24f));
            if (dark > 0.01f) {
                c.Blob(middle, size, size * 0.96f, s.Way, _dark, 3f * dark, 2.1f * dark, 0f, 0.16f, 21, 0.9f);
                float bulge = 1f - Ease((pour - 0.55f) * 1.6f - 0.1f);
                var side = new Vector2(-s.Way.Y, s.Way.X);
                if (bulge > 0.02f) c.Blob(middle + new Vector3(side * (size * 0.72f) - s.Way * (size * 0.4f), 2f), size * 0.42f, size * 0.36f, side, _dark, 1.8f * bulge, 1.1f * bulge, 0f, 0.5f, 8, 0.9f);
            }
            if (open < 1f) c.Blob(middle, size * 1.03f, size * 1.01f, s.Way, _wall, 0.5f * (1f - open), 0.2f * (1f - open), 1f);
            if (split <= 0.01f) return;

            float r = s.Size * 0.083f * (0.72f + 0.28f * split);
            bool close = c.Detail * r > 5f;
            for (int i = 0; i < s.Cells.Length; i++) {
                ref Cell cell = ref s.Cells[i];
                if (cell.Out) continue;
                Vector3 at = o + Place(s, cell);
                // They're round until they get their whips.
                float ready = Ease((s.Age - Split) / 24f), a = cell.Seed * 40f + _time * (cell.Seed - 0.5f) * 5f * ready;
                var axis = new Vector2(MathF.Cos(a), MathF.Sin(a));
                c.Blob(at, r * (1f + 0.22f * ready), r * (1f - 0.12f * ready), axis, _dark, 2.4f * split, (0.75f - 0.25f * ready) * split, 0.5f, 0.45f, i & 63);
                if (close) c.Bead(at + new Vector3(axis * r * 0.25f, 0f), r * 0.3f, i % 3 == 0 ? Ink.Lime : Ink.Golden, 0.6f * split, 0.45f * split);
            }
        }

        readonly Thread[] _threads, _twigs;
        readonly Sac[] _sacs;
        Sac _busy;
        Swarm _swarm;
        float _grown, _gone, _time;
        internal static readonly Ink _wall = new(0.74f, 0.75f, 0.62f), _goop = new(0.6f, 0.57f, 0.42f), _dark = new(0.46f, 0.45f, 0.32f);
    }

    /// <summary>The spores of a `Pythium`. They swim around with two whips, and settle once they're tired or find something dead.</summary>
    public sealed class Swarm : Organism {
        public Swarm(Vector2 at, float z) {
            Position = at;
            Z = z;
            Radius = 60f;
        }
        public override string Label => "Spores of Pythium";
        public override float GoodView => 380f;
        internal override Organism PartAt(Vector2 at) {
            Vector2 d = World.Delta(Position, at);
            int best = -1;
            float least = float.MaxValue;
            for (int i = 0; i < _count; i++) {
                float far = World.Delta(_all[i].At, d).LengthSquared();
                if (_all[i].Left <= -Fades || far >= least) continue;
                least = far;
                best = i;
            }
            return best < 0 ? this : new Mote("Spore of Pythium", 8f, () => _all[best].Left > -Fades ? new Vector3(World.Home(Position + _all[best].At), _all[best].Z) : null);
        }

        struct Spore {
            public Vector2 At;
            public float Z, Angle, Turn, Speed, Timer, Left, Seed;
            public bool Drawn;
        }
        internal void Add(Vector2 at, float z, float angle) {
            if (_count == _all.Length) return;
            _all[_count++] = new Spore { At = World.Delta(Position, at), Z = z, Angle = angle, Speed = Rng.Range(10f, 30f), Timer = Rng.Range(0.3f, 1.2f), Turn = Rng.Bell(), Left = Rng.Range(28f, 75f), Seed = Rng.Next(), Drawn = Rng.Next() < 0.5f };
        }

        public override void Update(World w, float dt) {
            _age += dt;
            _look -= dt;
            if (_look < 0f) {
                _look = 1f;
                _food = w.Nearest(Position, Z, 900f, 200f, o => o is Remains { Fresh: true });
            }
            if (_food is { Gone: true }) _food = null;
            Vector2 food = _food != null ? World.Delta(Position, _food.Center) : default, flow = w.Flow(Position, Z) * 0.3f;
            float far = 0f;
            bool any = _age < 32f;
            for (int i = 0; i < _count; i++) {
                ref Spore s = ref _all[i];
                if (s.Left <= -Fades) continue;
                any = true;
                s.Left -= dt;
                far = MathF.Max(far, s.At.LengthSquared());
                if (s.Left < 0f) {
                    // It pulled in its whips and sinks.
                    s.Speed *= MathF.Exp(-4f * dt);
                    s.Z = MathF.Max(s.Z - dt * 1.5f, -World.Depth);
                } else {
                    s.Timer -= dt;
                    if (s.Timer < 0f) {
                        s.Timer = Rng.Range(0.4f, 2.2f);
                        s.Turn = Rng.Bell() * 2.6f;
                    }
                    if (_food != null && s.Drawn) {
                        Vector2 d = World.Delta(s.At, food);
                        if (d.LengthSquared() < 900f) s.Left = MathF.Min(s.Left, 1.5f);
                        s.Angle += Math.Clamp(MathHelper.WrapAngle(MathF.Atan2(d.Y, d.X) - s.Angle), -1f, 1f) * 1.6f * dt;
                    }
                    s.Speed += (70f + 60f * s.Seed - s.Speed) * MathF.Min(dt * 0.9f, 1f);
                    s.Angle += (s.Turn + 1.6f * MathF.Sin(_age * 7f + s.Seed * 50f)) * dt;
                    s.Z = Math.Clamp(s.Z + MathF.Sin(_age * (0.3f + s.Seed) + s.Seed * 70f) * 9f * dt, -World.Depth, World.Depth);
                }
                // The ones that go too far come back around, like everything else.
                s.At = World.Delta(Vector2.Zero, s.At + (new Vector2(MathF.Cos(s.Angle), MathF.Sin(s.Angle)) * s.Speed + flow) * dt);
            }
            Radius = MathF.Min(MathF.Sqrt(far), World.Size * 0.5f) + 24f;
            if (any) return;
            Gone = true;
            if (w.Count<Pythium>() < 3) Genesis.Sprout(w, Position, 0f);
        }
        const float Fades = 14f;

        public override void Draw(Canvas c) {
            Vector3 o = c.At(Position, Z);
            Span<Vector3> whip = stackalloc Vector3[7];
            float fade = c.Fade;
            for (int i = 0; i < _count; i++) {
                ref Spore s = ref _all[i];
                if (s.Left <= -Fades) continue;
                Vector3 at = o + new Vector3(s.At, s.Z - Z);
                if (MathF.Abs(at.X) > c.HalfView.X + 25f || MathF.Abs(at.Y) > c.HalfView.Y + 25f) continue;
                float still = Math.Clamp(-s.Left / 2f, 0f, 1f), r = 3.35f + 0.6f * s.Seed;
                c.Fade = fade * Math.Clamp((s.Left + Fades) / 8f, 0f, 1f);
                var f = new Vector2(MathF.Cos(s.Angle), MathF.Sin(s.Angle));
                var n = new Vector2(-f.Y, f.X);
                // It rolls as it swims, and it's flat with a groove on one side.
                float roll = _age * 5f + s.Seed * 60f, thin = MathHelper.Lerp(0.66f + 0.12f * MathF.Sin(roll), 0.95f, still);
                c.Blob(at, r * MathHelper.Lerp(1.3f, 0.95f, still), r * thin, f, Pythium._dark, 2.4f, 0.6f, 0.5f, 0.5f, i & 63);
                if (c.Detail * r > 5f) {
                    c.Bead(at + new Vector3(f * (r * 0.55f), 0f), r * 0.32f, Ink.Water, -0.7f, 0f);
                    c.Bead(at - new Vector3(f * (r * 0.35f), 0f), r * 0.34f, i % 3 == 0 ? Ink.Lime : Ink.Golden, 0.7f, 0.5f);
                }
                if (c.Detail < 1.6f || still >= 1f) continue;
                // One whip pulls in front, and the other trails behind.
                for (int k = 0; k < 2; k++) {
                    float way = k == 0 ? 1f : -1f, length = (k == 0 ? 9f : 15f) * (1f - still);
                    for (int j = 0; j < whip.Length; j++) {
                        float q = j / (whip.Length - 1f), wave = MathF.Sin(q * 8f - _age * 32f * (k == 0 ? 1f : 0.6f) + s.Seed * 30f) * (k == 0 ? 1.5f : 2f) * MathF.Min(q * 3f, 1f);
                        whip[j] = at + new Vector3(n * (r * 0.5f * MathF.Cos(roll) * (1f - q) + wave) + f * (way * (r * 0.4f + q * length)), 0f);
                    }
                    c.Thread(whip, 0.14f, 0.08f, Ink.Cytoplasm, 1.3f, 1.1f);
                }
            }
            c.Fade = fade;
        }

        readonly Spore[] _all = new Spore[398];
        int _count;
        float _age, _look;
        Organism _food;
    }
}
