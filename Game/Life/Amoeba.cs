using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// It's a chain of discs that stay put on the glass. New ones swell at the front while the ones at the back shrink away,
    /// so the whole thing pours itself forward.
    /// </summary>
    public sealed class Amoeba : Organism {
        public Amoeba(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            Radius = 280f;
            for (int i = 0; i < Count; i++) {
                _nodes[i].Size = 0f;
                _nodes[i].Goal = 0f;
            }
            for (int i = 0; i < _grains.Length; i++) _grains[i] = new Grain { Along = Rng.Next(), Across = Rng.Disc(), Size = 0.7f + 2f * MathF.Pow(Rng.Next(), 2.4f), Kind = Rng.Next(), Wander = Rng.Angle() };
            for (int i = 0; i < 700; i++) Crawl(0.05f);
        }

        const int Count = 14;
        /// <summary>The last few are side arms, which come and go without the body following them.</summary>
        const int Arms = 5;
        const int Trunk = Count - Arms;
        /// <summary>How many of them close around a catch.</summary>
        const int Cup = 4;

        public override string Name => "Amoeba proteus";
        public override float GoodView => 380f;
        public override float Weight => 200f;
        public override void Outline(Contacts c) {
            foreach (Node n in _nodes) if (n.Size > 4f) c.Add(n.At, n.Size * 0.85f, Z, n.Size * 0.4f);
        }
        /// <summary>It pours itself around whatever is in the way.</summary>
        public override void Touched(World w, in Touch t, float dt) { }
        public override Moment Moment(World w) => base.Moment(w) is { Interest: > 0f } m ? m : _hunt is { } to && to.LengthSquared() < 110f * 110f ? new Moment(0.55f, "hunting") : default;
        public override Vector2 Center => World.Home(_middle);

        struct Node {
            public Vector2 At;
            public float Size, Goal, Age, Angle;
        }
        struct Grain {
            public Vector2 Across;
            public float Along, Size, Kind, Wander;
        }

        public override void Update(World w, float dt) {
            if (_held != null && (_held.Gone || _held.Captor != this)) Release();
            Crawl(dt);
            _meal += dt;
            if (_meal > 0.5f) {
                _meal = 0f;
                Energy = MathF.Min(Energy + 0.004f * w.Plankton.Eat(Mouth, Z, 26f), 1.3f);
                Organism prey = Energy < 1.2f && _held == null ? w.Nearest(Mouth, Z, 260f, 30f, Prey) : null;
                _hunt = null;
                if (prey != null) {
                    Vector2 d = World.Delta(Mouth, prey.Position);
                    if (d.Length() < _nodes[_front].Size + prey.HalfLength * 0.4f + 8f) {
                        prey.Captor = this;
                        _held = prey;
                    } else _hunt = d;
                }
                if (Energy > 1f && !w.InView(Position, 260f) && Rng.Next() < 0.01f && w.Room<Amoeba>(5)) {
                    Energy *= 0.5f;
                    w.Add(new Amoeba(World.Home(_nodes[(_front + 4) % Trunk].At), Z));
                }
            }
            if (_hunt is { } to) Heading += Math.Clamp(Toward(to), -1f, 1f) * dt * 0.25f;
            _gut.Update(dt);
            // It can wait for a very long time, so it goes hungry without dying.
            Energy = MathF.Max(Energy - dt / 900f, 0.1f);
        }

        static bool Prey(Organism o) => o is Chlamydomonas or Euglena or SmallCiliate or Diatom { Long: false, Empty: false };
        public override bool Eats(Organism o) => Prey(o);
        public override Vector2 Mouth => World.Home(_nodes[_front].At);
        public override void Digest(Organism prey) {
            base.Digest(prey);
            _gut.Add(prey, prey.Bite * 1.8f, 0.9f, 0f, 7f);
            Release();
            // The front pours over it right away.
            _next = MathF.Min(_next, 0.4f);
        }
        public override float Grip => 6f;
        /// <summary>Two arms grow around it from both sides and close the ring behind it.</summary>
        internal override bool Take(World w, Organism prey, float dt) {
            Node front = _nodes[_front];
            Vector2 d = World.Delta(World.Home(front.At), prey.Position);
            float far = d.Length();
            if (prey.Caught == 0f) _toward = far > 1f ? d / far : Direction;
            prey.Caught += dt;
            float k = Math.Clamp(prey.Caught / Grip, 0f, 1f);
            Vector2 f = _toward, side = new(-f.Y, f.X);
            Vector2 at = f * MathF.Max(front.Size * 0.8f, 10f);
            prey.Position = World.Home(prey.Position + (at - d) * (1f - MathF.Exp(-0.5f * dt)));
            prey.Z = Microscope.Approach(prey.Z, Z, 1f, dt);
            prey.LineUp(f, 1f - MathF.Exp(-1.2f * dt));
            // It still struggles.
            prey.Heading += MathF.Sin(prey.Caught * 11f) * 1.6f * (1f - k) * dt;
            prey.Carried();

            Vector2 middle = front.At + World.Delta(World.Home(front.At), prey.Position);
            float around = prey.Girth + 15f, ahead = prey.HalfLength + 13f;
            for (int i = 0; i < Cup; i++) {
                // Two on each side. The outer ones lead, and meet at the far end.
                float hand = i % 2 == 0 ? 1f : -1f, reach = i < 2 ? MathHelper.Lerp(2.5f, 0.22f, k) : MathHelper.Lerp(2.7f, 1.25f, k);
                Vector2 to = middle + f * (MathF.Cos(reach) * ahead) + side * (hand * MathF.Sin(reach) * around);
                ref Node n = ref _nodes[Trunk + i];
                if (prey.Caught <= dt) n = new Node { At = to, Angle = MathF.Atan2(f.Y, f.X) };
                n.At = to;
                n.Goal = 11f;
                n.Age = 0f;
                n.Size = Microscope.Approach(n.Size, 11f, 1.6f, dt);
            }
            if (prey.Caught < Grip) return false;
            w.Say(Audio.Cue.Gulp, Mouth, Z, 0.4f + prey.Bite * 0.07f);
            return true;
        }
        void Release() {
            _held = null;
            // The arms melt back into the rest.
            for (int i = 0; i < Cup; i++) _nodes[Trunk + i].Age = 10f;
        }

        void Crawl(float dt) {
            _time += dt;
            _turn = Microscope.Approach(_turn, MathF.Sin(_time * 0.11f) * 0.5f + MathF.Sin(_time * 0.047f + 2f) * 0.6f, 1f, dt);
            if (_held != null) Heading += Math.Clamp(Toward(_toward), -1f, 1f) * dt;
            else Heading += _turn * 0.12f * dt;

            // It stops pouring forward while it holds something, and finishes its ring first.
            if (_held == null) _next -= dt;
            if (_next < 0f) {
                _next = 4.4f;
                Vector2 tip = _started ? _nodes[_front].At : Position;
                _front = (_front + 1) % Trunk;
                float a = Heading + Rng.Bell() * 0.45f;
                _nodes[_front] = new Node { At = _started ? tip + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 37f : tip, Goal = Rng.Range(34f, 48f), Size = _started ? 9f : 20f, Angle = a };
                _started = true;
                int arm = Trunk + Rng.Int(Arms);
                if (_nodes[arm].Goal == 0f && Rng.Next() < 0.6f) {
                    float side = a + (Rng.Next() < 0.5f ? 1f : -1f) * Rng.Range(0.7f, 1.4f);
                    _nodes[arm] = new Node { At = tip, Goal = Rng.Range(19f, 27f), Size = 6f, Angle = side };
                }
            }

            Vector2 sum = Vector2.Zero;
            float total = 0f;
            for (int i = 0; i < Count; i++) {
                ref Node n = ref _nodes[i];
                n.Age += dt;
                bool arm = i >= Trunk;
                if (_held != null && arm && i < Trunk + Cup) {
                    sum += n.At * n.Size;
                    total += n.Size;
                    continue;
                }
                if (_held != null && !arm) n.Age -= dt;
                float life = arm ? 15f : 4.4f * (Trunk - 3);
                float goal = n.Age > life ? 0f : n.Goal * (arm ? 1f : 1f - 0.45f * n.Age / life);
                n.Size = Microscope.Approach(n.Size, goal, goal > n.Size ? 0.55f : 0.42f, dt);
                if (arm && n.Goal > 0f) {
                    n.At += new Vector2(MathF.Cos(n.Angle), MathF.Sin(n.Angle)) * (n.Age < 9f ? 9.5f : -7f) * dt;
                    if (n.Age > life && n.Size < 1f) n.Goal = n.Size = 0f;
                }
                Hold(i, dt);
                sum += n.At * n.Size;
                total += n.Size;
            }
            if (total > 0f) _middle = sum / total;
            Position = _middle;

            for (int i = 0; i < _grains.Length; i++) {
                ref Grain g = ref _grains[i];
                // It flows like a fountain: forward down the middle, out to the sides at the front, and back into the middle at the tail.
                g.Along += 0.05f * (0.55f - g.Across.LengthSquared()) * dt;
                if (g.Along > 1f || g.Along < 0f) {
                    float a = Rng.Angle(), r = g.Along > 1f ? Rng.Range(0.78f, 0.94f) : Rng.Range(0f, 0.6f);
                    g.Along = Math.Clamp(g.Along, 0f, 1f);
                    g.Across = new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
                }
                g.Wander += Rng.Bell() * dt * 3f;
                g.Across += new Vector2(MathF.Cos(g.Wander), MathF.Sin(g.Wander)) * dt * 0.03f;
                float l = g.Across.Length();
                if (l > 0.94f) g.Across *= 0.94f / l;
            }
        }

        /// <summary>Keeps a disc in touch with the rest: arms with whatever is closest, and the tail with the disc in front of it.</summary>
        void Hold(int i, float dt) {
            ref Node n = ref _nodes[i];
            if (n.Size < 0.5f || i == _front) return;
            int to = i < Trunk ? (i + 1) % Trunk : 0;
            if (i >= Trunk) {
                float best = float.MaxValue;
                for (int k = 0; k < Trunk; k++) {
                    float gap = Vector2.Distance(_nodes[k].At, n.At) - _nodes[k].Size;
                    if (_nodes[k].Size < 6f || gap >= best) continue;
                    best = gap;
                    to = k;
                }
            }
            Vector2 d = _nodes[to].At - n.At;
            float l = d.Length(), far = l - _nodes[to].Size * 0.9f - n.Size * 0.55f;
            if (far > 0f && l > 0.01f) n.At += d / l * (far * MathF.Min(dt * 4f, 1f));
        }

        /// <summary>The middle of the trunk, from the tail (0) to the front (1). It slides smoothly while a new front swells.</summary>
        void Along(float s, out Vector2 at, out Vector2 side, out float width) {
            float grown = 1f - _next / 4.4f;
            float f = s * (Trunk - 4) + 2f + grown;
            int i = Math.Clamp((int)f, 0, Trunk - 2);
            f = Math.Clamp(f - i, 0f, 1f);
            Node a = _nodes[(_front + 1 + i) % Trunk], b = _nodes[(_front + 2 + i) % Trunk];
            at = Vector2.Lerp(a.At, b.At, f);
            Vector2 d = b.At - a.At;
            d = d.LengthSquared() > 0.01f ? Vector2.Normalize(d) : Direction;
            side = new Vector2(-d.Y, d.X);
            // The skin sits a bit outside the discs where they run into each other.
            float size = MathHelper.Lerp(a.Size, b.Size, f);
            width = size < 3f ? 0f : size * 0.92f + 7f;
            float cap = Math.Clamp((s - 0.84f) / 0.16f, 0f, 1f);
            at += d * (cap * size * 0.75f);
            width *= MathF.Sqrt(1f - cap * cap * 0.72f);
        }

        public override void Draw(Canvas c) {
            Vector2 home = World.Home(_middle);
            Vector3 at = c.At(home, Z);
            for (int i = 0; i < Count; i++) _shape[i] = new Vector4(_nodes[i].At - _middle, _nodes[i].Size, 0f);
            c.Amoeba(at, 300f, _skin, new Vector4(0.62f, 0.95f, _time * 0.004f, 0.3f), _shape);

            for (int i = 0; i < _grains.Length; i++) {
                ref Grain g = ref _grains[i];
                if (g.Size * c.Detail < 0.7f) continue;
                Along(g.Along, out Vector2 p, out Vector2 side, out float width);
                if (width < 4f) continue;
                Vector3 q = at + new Vector3(p - _middle + side * (g.Across.X * width), g.Across.Y * width * 0.4f);
                Ink ink = g.Kind < 0.5f ? Ink.Cytoplasm : g.Kind < 0.75f ? Ink.Olive : g.Kind < 0.92f ? Ink.Golden : Ink.Dark;
                c.Bead(q, g.Size, ink, 1.3f + g.Size * 0.5f, 0.6f, i % 4 == 0 ? 0.6f : 0f);
            }
            for (int k = Trunk; k < Count; k++) {
                Node n = _nodes[k];
                for (int i = 0; i < 26f * MathF.Min(n.Size * n.Size / 361f, 1f) && n.Size > 6f; i++) {
                    float a = Rng.Hash(k * 97 + i * 13) * MathHelper.TwoPi + _time * 0.03f, r = MathF.Sqrt(Rng.Hash(k * 31 + i * 7)) * n.Size * 0.95f;
                    float size = 0.7f + 1.9f * MathF.Pow(Rng.Hash(k + i * 29), 2.4f);
                    c.Bead(at + new Vector3(n.At - _middle + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r, 1f), size, i % 3 == 0 ? Ink.Golden : Ink.Cytoplasm, 1.3f + size * 0.5f, 0.6f);
                }
            }
            for (int i = 0; i < _gut.Count; i++) {
                if (!_gut.Get(i, 0.35f, out float s, out float t, out float r)) continue;
                Along(s, out Vector2 p, out Vector2 side, out float width);
                _gut.Draw(c, i, at + new Vector3(p - _middle + side * (t * MathF.Max(width - r, 0f)), 0f), new Vector2(side.Y, -side.X), MathF.Max(width * 0.9f, 8f));
            }
            for (int i = 0; i < 9; i += 2) {
                float s = 0.12f + 0.09f * i;
                Along(s, out Vector2 p, out Vector2 side, out float width);
                if (width < 9f) continue;
                Vector3 q = at + new Vector3(p - _middle + side * (MathF.Sin(i * 2.4f + _time * 0.05f) * width * 0.55f), MathF.Cos(i * 1.7f) * 5f);
                float r = 4.5f + 4.5f * Rng.Hash(i * 17);
                if (i == 4) {
                    c.Blob(q, 15f, 11.5f, Direction, Ink.Cytoplasm, 2.6f, 0.4f, 0.12f, 0.5f, 8);
                    continue;
                }
                Ink food = i % 3 == 0 ? Ink.Lime : i % 3 == 1 ? Ink.Rust : Ink.Olive;
                c.Bead(q, r, Ink.Water, -0.9f, 0f);
                c.Bead(q, r, Ink.Cytoplasm, 0.35f, 0.3f, 1f);
                c.Bead(q, r * 0.68f, food, 1.4f, 0.8f, 0f, 0.8f, i);
            }
            float fill = _time * 0.045f % 1f;
            Along(0.16f, out Vector2 v, out Vector2 vs, out float vw);
            Vector3 vq = at + new Vector3(v - _middle + vs * vw * 0.3f, 5f);
            c.Bead(vq, 14f * MathF.Sqrt(fill), Ink.Water, -3.4f * fill, 0f);
            c.Bead(vq, 14f * MathF.Sqrt(fill), Ink.Cytoplasm, 0.35f, 0.25f, 1f);
        }

        readonly Node[] _nodes = new Node[Count];
        readonly Vector4[] _shape = new Vector4[Count];
        readonly Grain[] _grains = new Grain[760];
        int _front;
        bool _started;
        Vector2 _middle;
        float _time, _next, _turn, _meal;
        Vector2? _hunt;
        Organism _held;
        Vector2 _toward;
        readonly Gut _gut = new();
        static readonly Ink _skin = new(0.68f, 0.7f, 0.6f);
    }
}
