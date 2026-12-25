using System;
using System.Collections.Generic;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A bouquet of slim bells on clear stalks that fork over and over. The stalks have no muscle, so each bell only pulls in its lid
    /// and shuts. The ones that left their stalk leave it bare.
    /// </summary>
    public sealed class Opercularia : Organism {
        public Opercularia(Vector2 anchor, float z, float heading) {
            Position = anchor;
            Z = z;
            Heading = heading;
            Radius = 420f;
            _seed = Rng.Next() * 20f;
            const int trunks = 5;
            for (int i = 0; i < trunks; i++) {
                float side = (i + 0.5f) / trunks * 2f - 1f;
                Grow(-1, side * 0.62f + Rng.Bell() * 0.05f, Rng.Range(105f, 140f), (i % 2 == 0 ? 1f : -1f) * Rng.Range(0f, 9f), 0);
            }
            Shape();
        }

        /// <summary>A piece of stalk between two joints. The angle is from the middle of the bouquet.</summary>
        struct Stem {
            public int From;
            public float Angle, Length, Z, Wide;
            public Vector2 Base, Tip;
            public float BaseZ;
        }
        sealed class Bell {
            public int Stem;
            public float Lean, Size, Seed, Shut, Hold, Wait;
            public readonly Body Body = new(28);
        }

        void Grow(int from, float angle, float length, float z, int forks) {
            int me = _stems.Count;
            _stems.Add(new Stem { From = from, Angle = angle, Length = length, Z = z, Wide = 2.7f - 0.35f * forks });
            if (forks < 3 && (forks == 0 || Rng.Next() < 0.86f)) {
                float open = Rng.Range(0.13f, 0.21f);
                for (int side = -1; side <= 1; side += 2) Grow(me, angle + side * open + Rng.Bell() * 0.05f, Rng.Range(38f, 78f) * (1f - 0.18f * forks), z + side * Rng.Range(0.5f, 4f), forks + 1);
                return;
            }
            if (_bells.Count > 0 && Rng.Next() < 0.2f) return;
            _bells.Add(new Bell { Stem = me, Lean = Rng.Bell() * 0.25f, Size = Rng.Range(0.88f, 1.1f), Seed = Rng.Next() * 20f, Wait = Rng.Range(2f, 40f) });
        }

        public override string Name => "Opercularia";
        public override float GoodView => 330f;
        public override Vector2 Center => World.Home(Position + Direction * 235f);
        public override float Weight => 300f;
        public override void Outline(Contacts c) {
            for (int i = 0; i < _bells.Count; i++) {
                Body b = _bells[i].Body;
                c.Add(b.Spine[b.N * 2 / 5], b.Width[b.N * 2 / 5], b.Depth[0], b.Width[b.N * 2 / 5], (float)i / _bells.Count);
            }
        }
        public override void Touched(World w, in Touch t, float dt) {
            if (t.Depth < 2f || t.By is not { Weight: > 0.9f }) return;
            Bell b = _bells[Math.Clamp((int)MathF.Round(t.At * _bells.Count), 0, _bells.Count - 1)];
            if (b.Shut < 0.05f) b.Wait = 0f;
        }
        public override void Tapped(World w) {
            foreach (Bell b in _bells) b.Wait = Rng.Range(0f, 0.25f);
        }

        public override void Update(World w, float dt) {
            _time += dt;
            foreach (Bell b in _bells) {
                b.Wait -= dt;
                b.Hold -= dt;
                if (b.Wait < 0f) {
                    b.Wait = Rng.Range(12f, 45f);
                    b.Hold = Rng.Range(0.5f, 2.5f);
                    w.Say(Cue.Twitch, World.Home(b.Body.Spine[0]), b.Body.Depth[0], 0.35f);
                }
                b.Shut = b.Hold > 0f ? MathF.Min(b.Shut + dt * 9f, 1f) : MathF.Max(b.Shut - dt * 0.6f, 0f);
                if (b.Shut > 0.3f) continue;
                Vector2 mouth = World.Home(b.Body.Spine[0]), f = b.Body.Forward[0];
                w.Stir(World.Home(mouth + f * 10f), b.Body.Depth[0], -f * 30f, 16f);
                if (Rng.Chance(0.5f, dt)) w.Plankton.Eat(mouth, b.Body.Depth[0], 11f);
            }
            Shape();
        }

        void Shape() {
            float sway = 0.03f * MathF.Sin(_time * 0.27f + _seed) + 0.015f * MathF.Sin(_time * 0.71f);
            for (int i = 0; i < _stems.Count; i++) {
                Stem s = _stems[i];
                s.Base = s.From < 0 ? Position : _stems[s.From].Tip;
                s.BaseZ = s.From < 0 ? 0f : _stems[s.From].Z;
                float a = Heading + s.Angle + sway * (s.From < 0 ? 1f : 1.6f);
                s.Tip = s.Base + new Vector2(MathF.Cos(a), MathF.Sin(a)) * s.Length;
                _stems[i] = s;
            }
            foreach (Bell b in _bells) {
                Stem s = _stems[b.Stem];
                float shut = Ease(b.Shut), length = 52f * b.Size * (1f - 0.17f * shut);
                float a = Heading + s.Angle + sway * 1.6f + b.Lean + 0.05f * MathF.Sin(_time * 0.8f + b.Seed) + 0.1f * shut * MathF.Sin(b.Seed * 7f);
                Body body = b.Body;
                body.Rest = 52f * b.Size;
                body.Girth = 11f * b.Size;
                body.Bend(s.Tip + new Vector2(MathF.Cos(a), MathF.Sin(a)) * length * 0.5f, a, length, 0.16f * MathF.Sin(b.Seed * 3f));
                body.Anchor(s.Tip);
                for (int i = 0; i < body.N; i++) {
                    float at = body.At[i];
                    // A vase with a neck and a lip.
                    float belly = at < 0.42f ? Ease(at / 0.42f) : 1f - MathF.Pow((at - 0.42f) / 0.58f, 1.5f);
                    float open = (at < 0.42f ? 6f : 1.9f) + (at < 0.42f ? 4.8f : 8.9f) * belly + 1.3f * MathF.Exp(-at * at / 0.0016f);
                    float closed = (at < 0.42f ? 0.8f : 1.9f) + (at < 0.42f ? 11.2f : 10.1f) * (at < 0.42f ? MathF.Sqrt(belly) : belly);
                    body.Width[i] = MathHelper.Lerp(open, closed, shut) * b.Size;
                    body.Depth[i] = Z + s.Z;
                }
            }
        }
        static float Ease(float t) {
            t = Math.Clamp(t, 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        public override void Draw(Canvas c) {
            Vector3 origin = c.At(Position, Z);
            Span<Vector3> p = stackalloc Vector3[3];
            foreach (Stem s in _stems) {
                p[0] = origin + new Vector3(s.Base - Position, s.BaseZ);
                p[2] = origin + new Vector3(s.Tip - Position, s.Z);
                p[1] = (p[0] + p[2]) * 0.5f;
                c.Thread(p, s.Wide, s.Wide * 0.9f, Ink.Cytoplasm, 0.55f, 0.3f);
                // Every joint has a ring that catches the light.
                Vector2 way = Vector2.Normalize(s.Tip - s.Base);
                c.Blob(p[2], 1f, s.Wide * 1.3f, way, Ink.Cytoplasm, 1.7f, 0.55f, 0.2f);
            }
            foreach (Bell b in _bells) Paint(c, b);
        }

        void Paint(Canvas c, Bell b) {
            Body body = b.Body;
            float shut = Ease(b.Shut), open = 1f - shut, size = b.Size;
            int hash = (int)(b.Seed * 50f);
            if (open > 0.05f) Lid(c, b, open);
            body.Skin(c, Kind.Ciliate, _skin, 0.3f, 0.55f, 7f, b.Seed, 0.3f);
            for (int i = 0; i < 5; i++) {
                float s = 0.26f + 0.13f * i;
                c.Blob(body.On(c, s, 0f, 0f), 7.5f * size, body.WidthAt(s) * 0.8f, body.ForwardAt(s), i % 2 == 0 ? Ink.Golden : _skin, 0.7f, 0.2f, 0f, 0.9f, i + hash % 11, 0.4f);
            }
            // The gullet runs deep along one side.
            Span<Vector3> line = stackalloc Vector3[7];
            for (int wall = 0; wall < 2; wall++) {
                for (int i = 0; i < line.Length; i++) {
                    float k = i / (line.Length - 1f);
                    line[i] = body.On(c, 0.03f + 0.4f * k, (wall == 0 ? 0.55f : 0.05f) - 0.35f * k * k + (wall == 0 ? -0.1f : 0.1f) * k + 0.05f * MathF.Sin(_time * 3f - k * 5f), 0.3f);
                }
                c.Thread(line, 0.7f * size, 0.35f * size, Ink.Cytoplasm, 1.4f, 0.75f);
            }
            for (int i = 0; i < 6; i++) {
                float a = (i / 5f - 0.5f) * 3f;
                line[i] = body.On(c, 0.5f + 0.02f * i, 0.5f * MathF.Sin(a), 0.1f);
            }
            c.Thread(line[..6], 1.7f * size, 1.7f * size, _nucleus, 0.7f, 0.35f, 0.5f, 1e6f, true);
            for (int i = 0; i < 5; i++) {
                float h = Rng.Hash(hash + i * 31), g = Rng.Hash(hash + i * 57 + 5), turn = _time * 0.1f + h * 6.28f, r = (1.3f + 1.7f * g) * size;
                c.Bead(body.Within(c, 0.5f + 0.16f * MathF.Cos(turn), 0.6f * MathF.Sin(turn), g - 0.5f, ref r), r, i % 3 == 0 ? Ink.Olive : i % 3 == 1 ? Ink.Golden : Ink.Lime, 1.1f, 0.6f, 0f, 0.6f, i);
            }
            for (int i = 0; i < 14; i++) {
                float h = Rng.Hash(hash + i * 13), g = Rng.Hash(hash + i * 7 + 3), r = (0.5f + 0.7f * g) * size;
                if (r * c.Detail > 0.9f) c.Bead(body.Within(c, 0.2f + 0.62f * h, g * 1.7f - 0.85f, 0.3f, ref r), r, Ink.Cytoplasm, 1.2f, 0.4f);
            }
            float fill = (_time * 0.09f + b.Seed) % 1f, pump = 3.4f * size * MathF.Sqrt(fill);
            Vector3 v = body.On(c, 0.33f, -0.4f, 0.4f);
            c.Bead(v, pump, Ink.Water, -1.6f * fill, 0f);
            c.Bead(v, pump, Ink.Cytoplasm, 0.25f, 0.25f, 1f);
        }

        /// <summary>A slanted disc on a stem, with beating hair around it. It's pulled in like a plug.</summary>
        void Lid(Canvas c, Bell b, float open) {
            Body body = b.Body;
            Vector2 f = body.Forward[0], side = body.Side[0] * (MathF.Sin(b.Seed) < 0f ? -1f : 1f);
            float size = b.Size, bob = 0.6f * MathF.Sin(_time * 1.7f + b.Seed);
            Vector3 mouth = c.At(World.Home(body.Spine[0]), body.Depth[0]);
            Vector3 top = mouth + new Vector3((f * ((9.5f + bob) * open - 3f) + side * 1.2f) * size, 0f);
            var face = Vector2.Normalize(side + f * 0.32f);
            Span<Vector3> p = stackalloc Vector3[4];
            for (int i = 0; i < 3; i++) p[i] = Vector3.Lerp(mouth - new Vector3(f * 9f * size, 0f), top, i / 2f);
            c.Thread(p[..3], 1.7f * size, 2.6f * size, _skin, 0.5f, 0.4f);
            c.Blob(top, 6.2f * size * (0.6f + 0.4f * open), 1.6f * size, face, _skin, 1.8f, 0.6f, 0.3f);
            if (c.Detail < 1f) return;
            var over = new Vector2(-face.Y, face.X);
            if (Vector2.Dot(over, f) < 0f) over = -over;
            // One row on the lid, and one on the lip.
            for (int row = 0; row < 2; row++) {
                int hairs = row == 0 ? 11 : 8;
                float wide = (row == 0 ? 6f : body.Width[0] / size) * size, reach = (row == 0 ? 9.5f : 7f) * size * open;
                Vector3 middle = row == 0 ? top : mouth;
                Vector2 across = row == 0 ? face : side, up = row == 0 ? over : f;
                for (int i = 0; i < hairs; i++) {
                    float t = i / (hairs - 1f) * 2f - 1f, beat = MathF.Sin(_time * 24f - i * 0.9f + b.Seed), lean = t * 0.95f + 0.28f * beat;
                    for (int k = 0; k < p.Length; k++) {
                        float q = k / 3f, a = lean * (0.6f + 0.6f * q);
                        p[k] = middle + new Vector3(across * (t * wide) + (up * MathF.Cos(a) + across * MathF.Sin(a)) * (reach * q), 0f);
                    }
                    c.Thread(p, 0.32f, 0.12f, Ink.Cytoplasm, 1.2f, 0.85f);
                }
            }
        }

        readonly List<Stem> _stems = [];
        readonly List<Bell> _bells = [];
        readonly float _seed;
        float _time;
        static readonly Ink _skin = new(0.72f, 0.71f, 0.58f), _nucleus = new(0.6f, 0.6f, 0.54f);
    }
}
