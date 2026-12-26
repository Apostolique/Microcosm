using System;
using GameProject.Audio;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// A long ciliate that sweeps a trunk full of poison around. Whatever the trunk touches goes limp or bursts, and gets eaten by
    /// the mouth at the bottom of it.
    /// </summary>
    public sealed class Dileptus : Organism {
        public Dileptus(Vector2 position, float z) {
            Position = position;
            Z = z;
            Heading = Rng.Angle();
            _full = Rng.Range(290f, 370f);
            _seed = Rng.Next() * 20f;
            _roll = Rng.Angle();
            for (int i = 0; i < _grains.Length; i++) {
                Vector2 d = Rng.Disc();
                _grains[i] = new Vector4(MouthAt + 0.02f + 0.24f * (Rng.Next() + Rng.Next()), d.X * 0.9f, d.Y * 0.9f, 0.85f + 1.7f * MathF.Pow(Rng.Next(), 2f));
            }
            Shape();
        }
        /// <summary>Where the trunk ends and the belly starts.</summary>
        const float MouthAt = 0.38f;

        public override string Name => "Dileptus";
        public override float GoodView => 400f;
        public override float Homing => 0.25f;
        public override float Weight => 4f;
        public override float Girth => _thick * 0.066f;
        public override float HalfLength => _length * 0.5f;
        public override float Grip => 5.5f;
        public override Vector2 Mouth => World.Home(Flat(_body.Map(MouthAt, MathF.Cos(_roll) * 0.9f, 0f)));
        public override void Outline(Contacts c) => c.Add(_body);
        public override void Touched(World w, in Touch t, float dt) {
            base.Touched(w, t, dt);
            if (t.Ahead < 0.3f || t.Depth < 3f || _go <= 0f || _held != null || _fission.Going) return;
            _go = -22f;
            _timer = Rng.Range(0.8f, 1.8f);
            _turn = Rng.Range(0.3f, 0.8f) * Away(t);
        }

        static bool Small(Organism o) => o is SmallCiliate or Euglena or Chlamydomonas;
        public override bool Eats(Organism o) => Small(o) || o is Paramecium;
        public override Moment Moment(World w) => _held != null ? new Moment(0.7f, _held.Caught < Stun ? "poisoning" : "feeding")
            : _spill is { Gone: false } ? new Moment(0.85f, "scooping up its prey")
            : base.Moment(w) is { Interest: > 0f } m ? m : _fission.Going ? _fission.Moment : _hunting > 0f ? new Moment(0.6f, "hunting") : default;

        public override void Update(World w, float dt) {
            _time += dt;
            _gut.Update(dt);
            Live(w, dt, 560f);
            if (_held != null && (_held.Gone || _held.Captor != this)) _held = null;
            if (_aim != null && (_aim.Gone || _aim.Captor != null)) _aim = null;
            if (_spill is { Fresh: false } || _spill is { Gone: true }) _spill = null;
            _hunting -= dt;
            _look -= dt;
            if (_look < 0f) {
                _look = 0.25f;
                Look(w);
            }
            if (_fission.Update(dt)) Part(w);
            _ease = MathF.Max(_ease - dt / 2.5f, 0f);
            Trunk(w, dt);
            Swim(w, dt);
            Shape();
            _young?.Cling(w, this, dt);
        }

        /// <summary>The back half is already a cell of its own, and only its trunk shows until they come apart.</summary>
        void Divide() {
            _fission.Start();
            _aim = null;
            _go = 14f;
            _young = new Dileptus(Position, Z) { _full = _full, _seed = _seed, _grains = _grains, _fission = new(Fission.Born), _attached = true, _side = Rng.Next() < 0.5f ? 1f : -1f };
            _young._base = _young._to = _young._side * 1.2f;
            _young.Cling(null, this, 0f);
        }
        void Part(World w) {
            Dileptus young = _young;
            _young = null;
            Energy *= 0.5f;
            w.Say(Cue.Divide, World.Home(_body.Spine[_body.N / 2]), Z);
            young.Energy = Energy;
            young._attached = false;
            young._bend = _bend;
            young._go = 0f;
            young._timer = Rng.Range(3f, 6f);
            young.Position = World.Home(Flat(young._body.Place(0.6f, 0f, 0f)));
            young._body.Take(young._body, 0f, 1f);
            Position = World.Home(Flat(_body.Place(0.6f * Share, 0f, 0f)));
            _body.Take(_body, 0f, Share);
            _ease = young._ease = 1f;
            _go = 40f;
            _timer = 6f;
            young.Shape();
            w.Add(young);
        }
        /// <summary>Follows the cell that it's still a part of, while its trunk grows out of the side.</summary>
        void Cling(World w, Dileptus from, float dt) {
            _time = from._time;
            _roll = from._roll;
            Heading = from.Heading;
            Z = from.Z;
            if (dt > 0f) Trunk(w, dt);
            float apart = 1f - from._fission.Amount, grown = Ease((from._fission.Split - 0.08f) / 0.92f), thick = _full * _fission.Wide * MathF.Min(grown * 3f, 1f);
            float waist = from.Waist, joint = MouthAt * from.Front;
            _body.Origin = from._body.Origin + from._length - _length;
            _body.Girth = from._body.Girth;
            _body.Length = _length;
            Vector2 root = default;
            float turn = 0f;
            for (int i = _body.N - 1; i >= 0; i--) {
                float s = _body.At[i];
                _body.Arc[i] = s * _length;
                if (s >= MouthAt) {
                    // The trunk ends right at the waist.
                    float at = _body.At[i - 1] < MouthAt ? waist : waist + (1f - waist) * (s - MouthAt) / (1f - MouthAt);
                    Vector3 p = from._body.Place(at, 0f, 0f);
                    Vector2 f = from._body.ForwardAt(at);
                    _body.Spine[i] = Flat(p);
                    _body.Depth[i] = p.Z;
                    _body.Forward[i] = f;
                    _body.Width[i] = MathF.Max(from._body.WidthAt(at), Profile(s) * thick * (1f - apart));
                    turn = MathF.Atan2(f.Y, f.X) - Swing(0f);
                    root = new Vector2(-f.Y, f.X) * (_side * _body.Width[i] * 0.75f * apart);
                } else {
                    float q = (MouthAt - s) / MouthAt, angle = turn + Swing(q) + _side * 1.3f * apart;
                    var f = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                    _body.Forward[i] = f;
                    _body.Spine[i] = _body.Spine[i + 1] + root + (f + (root == default ? _body.Forward[i + 1] : f)) * (0.5f * (_body.At[i + 1] - s) * _length * grown);
                    _body.Depth[i] = _body.Depth[i + 1] + 4f * q * (_body.At[i + 1] - s);
                    _body.Width[i] = MathF.Max(Profile(s) * thick, 0.08f);
                    root = default;
                }
                _body.Side[i] = new Vector2(-_body.Forward[i].Y, _body.Forward[i].X);
            }
            _shown = MathF.Min(grown * 8f, 1f);
        }
        /// <summary>While it divides: where the front cell ends, in lengths of a whole one, and where the waist is along the body.</summary>
        float Front => MathHelper.Lerp(1f, Share, _fission.Near);
        float Waist => 0.5f + 0.5f * MouthAt * Front;
        /// <summary>The trunk of the back half sticks out of the side, so the front one takes up more than half of the body.</summary>
        const float Share = 1f / (2f - MouthAt);
        void Look(World w) {
            if (_held == null && _spill == null && !_fission.Going) {
                // Something as big as a Paramecium is only worth it when there's nothing else.
                _aim = Energy < 0.8f ? w.Nearest(Joint, Z, _length * 0.8f, 30f, Small) : null;
                if (_aim == null && Energy < 0.6f) _aim = w.Nearest(Joint, Z, _length * 0.9f, 34f, o => o is Paramecium { Dividing: false });
                if (_aim != null && World.Delta(Joint, _aim.Position).Length() < _length * 0.5f) _hunting = 2f;
            }
            if (_spill != null) {
                // What bursts gets scooped up grain by grain.
                for (int i = 0; i < 5; i++) {
                    if (!_spill.Nibble(Mouth, 26f)) break;
                    Energy = MathF.Min(Energy + 0.006f, 1.3f);
                    if (_crumbs++ % 28 == 0) _gut.Add(_spill.Tint, _length * 0.028f, 0.5f, Rng.Range(-0.4f, 0.4f));
                }
            }
            if (Energy > 0.95f && _held == null && _spill == null && _fission.Ready && Rng.Next() < 0.02f && w.Room<Dileptus>(4)) Divide();
        }

        Vector2 Joint => World.Home(Flat(_body.Place(MouthAt - 0.03f, 0f, 0f)));
        static Vector2 Flat(Vector3 p) => new(p.X, p.Y);

        void Trunk(World w, float dt) {
            _sweep -= dt;
            if (_held != null) {
                // It curls around toward the mouth.
                _to = _side * 1.1f;
                _sweep = 0.4f;
            } else if (_aim != null && World.Delta(Joint, _aim.Position) is var d && d.Length() < _length * 0.46f && MathF.Abs(Toward(d)) < 2.4f) {
                // A little to the left and right of it, so that something in between gets hit too.
                _to = Toward(d) + 0.22f * MathF.Sin(_time * 9f);
                _sweep = 0.3f;
                Strike(w);
            } else if (_sweep < 0f) {
                // Most sweeps go over to the other side.
                _sweep = Rng.Range(0.7f, 2.4f);
                if (_attached) _to = _side * Rng.Range(0.6f, 2f);
                else _to = Rng.Next() < 0.75f ? -MathF.Sign(_to + 0.001f) * Rng.Range(0.4f, 2.3f) : Rng.Bell() * 1.6f;
                _curlTo = Rng.Bell() * 1.3f;
            }
            float before = _base;
            _pull += ((_to - _base) * 26f - _pull * 7f) * dt;
            _base = Math.Clamp(_base + _pull * dt, -2.6f, 2.6f);
            // The tip lags behind.
            float lag = Math.Clamp((_base - before) / MathF.Max(dt, 0.001f) * -0.42f, -2.2f, 2.2f);
            _tip = Microscope.Approach(_tip, lag + _curlTo * 0.7f, 5f, dt);
        }
        void Strike(World w) {
            for (int i = 0; _body.At[i] < MouthAt; i++) {
                Vector2 at = World.Home(_body.Spine[i]);
                if (World.Delta(at, _aim.Position).Length() > _aim.Girth + _body.Width[i] + 2f) continue;
                Vector2 way = World.Delta(at, _aim.Position);
                w.Add(new Needles(at, Z, way.LengthSquared() > 0.01f ? new Vector2(-way.Y, way.X) : _body.Side[i]));
                w.Say(Cue.Snap, at, Z, 0.6f);
                if (Small(_aim)) {
                    _aim.Captor = this;
                    _held = _aim;
                    _hit = MathF.Max(_body.At[i], 0.02f);
                    _side = MathF.Sign(Vector2.Dot(_body.Side[i], way) + 0.001f);
                } else {
                    _aim.Poison(w);
                    _spill = _aim.Heir as Remains;
                }
                _aim = null;
                return;
            }
        }

        void Swim(World w, float dt) {
            _timer -= dt;
            if (_timer < 0f) {
                // It often holds on with its tail and lets the trunk do the work.
                float r = Rng.Next();
                _go = _go < 0f || r < 0.55f ? Rng.Range(26f, 52f) : 0f;
                _timer = _go == 0f ? Rng.Range(5f, 13f) : Rng.Range(4f, 10f);
                _turn = Rng.Bell() * 0.5f;
            }
            float go = _go, turn = _turn * (_go == 0f ? 0.3f : 1f);
            if (_held != null) go = 0f;
            else if (_spill != null) {
                Vector2 d = World.Delta(Mouth, _spill.Center);
                turn = Math.Clamp(Toward(d) * 1.5f, -1f, 1f);
                go = d.Length() > 22f ? MathF.Min(d.Length(), 46f) * MathF.Max(MathF.Cos(Toward(d)), -0.4f) : 0f;
            } else if (_aim != null) {
                Vector2 d = World.Delta(Joint, _aim.Position);
                turn = Math.Clamp(Toward(d) * 1.2f, -0.9f, 0.9f);
                go = d.Length() > _length * 0.3f ? 58f : 6f;
            } else {
                Vector2 away = w.Avoid(Position, Z, 14f);
                if (away != Vector2.Zero) turn = Math.Clamp(Toward(away), -1f, 1f) * 0.7f;
            }
            _speed = Microscope.Approach(_speed, go * _fission.Pace, 1.8f, dt);
            _spin = Microscope.Approach(_spin, turn, 2f, dt);
            // The trunk pulls the front of the body along when it swings.
            Heading += (_spin + _pull * 0.02f) * dt;
            _bend = Microscope.Approach(_bend, _spin * 0.9f + 0.45f * MathF.Sin(_time * 0.37f + _seed), 1.2f, dt);
            _roll += dt * (0.12f + MathF.Abs(_speed) * 0.016f);
            Vector2 v = Direction * _speed;
            Position += (v + w.Flow(Position, Z) * 0.2f) * dt;
            float deep = _spill?.Z ?? _aim?.Z ?? MathF.Sin(_time * 0.07f + _seed) * 16f;
            Z = Microscope.Approach(Z, Math.Clamp(deep, -30f, 30f), _aim != null || _spill != null ? 0.9f : 0.2f, dt);
            w.Stir(Position, Z, v * 0.6f, 26f);
        }

        const float Stun = 1.3f;
        internal override bool Take(World w, Organism prey, float dt) {
            float before = prey.Caught;
            prey.Caught += dt;
            // It stays where it got hit at first, then the hair on the trunk moves it down to the mouth, and it goes in from the side.
            float slide = Ease((prey.Caught - Stun) / 2.2f), enter = Ease((prey.Caught - Stun - 2f) / 2f);
            float s = MathHelper.Lerp(_hit, MouthAt + 0.02f, slide), wide = MathF.Max(_body.WidthAt(s), 1f);
            float out1 = 1f + (prey.Girth * 0.8f) / wide;
            Vector2 to = World.Home(Flat(_body.Map(s + 0.08f * enter, _side * out1 * (1f - enter), 0f)));
            prey.Position = World.Home(prey.Position + World.Delta(prey.Position, to) * (1f - MathF.Exp(-13f * dt)));
            prey.Z = Microscope.Approach(prey.Z, Z, 4f, dt);
            if (slide > 0f) prey.LineUp(_body.ForwardAt(s), 1f - MathF.Exp(-3f * dt));
            prey.Carried();
            _swallow = enter;
            if (before < Stun + 3f && prey.Caught >= Stun + 3f) w.Say(Cue.Gulp, Mouth, Z, 0.9f);
            if (prey.Caught < Grip) return false;
            _held = null;
            _swallow = 0f;
            return true;
        }
        public override void Digest(Organism prey) {
            base.Digest(prey);
            _gut.Add(prey, MathF.Min(prey.Bite * 1.3f, Girth * 0.6f), 0.55f, Rng.Range(-0.3f, 0.3f), 2f, MouthAt + 0.1f);
        }
        public override void Carried() => Shape();
        protected override void Die(World w) => w.Add(new Remains(this, "Dileptus, dying", _body, _skin, 0.14f, 0.6f, 0.4f, Ink.Cytoplasm, Ink.Golden, 420));

        static float Ease(float x) {
            x = Math.Clamp(x, 0f, 1f);
            return x * x * (3f - 2f * x);
        }

        /// <summary>How much the trunk is turned, from its base (0) to its tip (1).</summary>
        float Swing(float q) => _base * Ease((q + 0.12f) * 2.1f) + _tip * q * q + 0.3f * q * MathF.Sin(q * 5.5f - _time * 3.1f);
        /// <summary>Half the width at a point along a whole cell, next to how long it gets.</summary>
        static float Profile(float s) {
            float q = MathF.Max(MouthAt - s, 0f) / MouthAt, tip = MathF.Min(s / 0.018f, 1f);
            float trunk = s < MouthAt + 0.08f ? (0.0125f + 0.011f * MathF.Pow(1f - q, 3f)) * MathF.Sqrt(tip * (2f - tip)) : 0f;
            float u = Math.Clamp((s - MouthAt + 0.055f) / 0.535f, 0f, 1f);
            float belly = 0.066f * MathF.Pow(MathF.Max(MathF.Sin(MathF.PI * MathF.Pow(u, 0.82f)), 0f), 0.8f);
            float tail = s > 0.8f ? 0.0105f * MathF.Pow(MathF.Max((1f - s) / 0.2f, 0f), 0.75f) : 0f;
            // They run into each other without a corner.
            return MathF.Cbrt(trunk * trunk * trunk + belly * belly * belly + tail * tail * tail);
        }
        static readonly Func<float, float> _rump = v => Profile(MouthAt + (1f - MouthAt) * v);

        void Shape() {
            Radius = _full * 0.75f;
            Span<float> turn = stackalloc float[_body.N];
            float joint = MouthAt * Front;
            float lift = 9f * MathF.Sin(_time * 0.8f + _seed) + 5f * MathF.Sin(_time * 1.9f);
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i], q = MathF.Max(joint - s, 0f) / joint;
                // The trunk bends the most right above the mouth.
                turn[i] = _bend * (0.6f - s) + 0.05f * MathF.Sin(s * 7f + _time * 1.1f) + Swing(q);
            }
            _body.Lay(Position, 0.6f, Heading, _length, turn);
            _body.Girth = _full * 0.066f;
            float full = _gut.Widest * 1.08f, wide = _full * _fission.Wide, narrow = MathHelper.Lerp(1f, Fission.Narrow, _fission.Amount);
            for (int i = 0; i < _body.N; i++) {
                float s = _body.At[i], q = MathF.Max(joint - s, 0f) / joint;
                float girth = wide * (s < joint ? Profile(s / Front) * narrow : _fission.Waist((s - joint) / (1f - joint), _rump));
                girth = MathF.Max(girth, MathF.Min(full, Girth * 1.5f) * Bump(s / Front, 0.57f, 0.12f));
                if (_held != null && _swallow > 0f) girth = MathF.Max(girth, _held.Girth * 1.15f * Bump(s, MouthAt + 0.04f + 0.08f * _swallow, 0.05f) * MathF.Sin(MathF.PI * MathF.Min(_swallow, 0.6f)));
                _body.Width[i] = MathF.Max(girth, 0.08f);
                _body.Depth[i] = Z + lift * q * q + 3f * MathF.Sin(s * 4f + _time * 0.5f);
            }
            _body.Ease(0.6f, Ease(_ease));
        }

        public override void Draw(Canvas c) {
            _body.Skin(c, Kind.Ciliate, _skin, 0.15f, 0.52f, 15f, _roll + _seed, 0.5f);
            Arm(c);
            float fade = c.Fade, back = (1f - Waist) / (1f - MouthAt);
            for (int half = 0; half < _fission.Halves; half++) {
                (_body.From, _body.Span) = half == 0 ? (0f, Front) : (1f - back, back);
                if (half == 1) c.Fade = fade * _fission.Near;
                Fill(c, half);
            }
            (_body.From, _body.Span, c.Fade) = (0f, 1f, fade);
            if (_young == null) return;
            c.Fade = fade * _young._shown;
            _young._body.Skin(c, Kind.Ciliate, _skin, 0.15f, 0.52f, 15f, _roll + _seed, 0.5f, MouthAt);
            _young._body.Cilia(c, Ink.Cytoplasm, 5.2f, 1.5f, 24f, 14f, 3f, 0.7f, 0.11f, 0f, MouthAt);
            _young.Arm(c);
            c.Fade = fade;
        }
        /// <summary>What's on the trunk.</summary>
        void Arm(Canvas c) {
            float shift = MathF.Cos(_roll), lift = MathF.Sin(_roll), hair = 1f - Limp;
            if (_fission.Going) (_body.From, _body.Span) = (0f, Front);
            // The side of the trunk that moves food down has a thicker row.
            if (hair > 0.02f) _body.Cilia(c, Ink.Cytoplasm, 6.5f, 1.2f, 13f, 22f, 3.4f, 0.6f * hair, 0.12f, 0.01f, MouthAt);
            // The poison waits in rods that stand side by side under the skin of the trunk.
            if (c.Detail > 1.6f) {
                Span<Vector3> rod = stackalloc Vector3[2];
                const int rods = 58;
                for (int i = 0; i < rods; i++) {
                    float s = 0.012f + (MouthAt - 0.02f) * i / rods, lean = 0.006f * (Rng.Hash(i + 3) - 0.5f);
                    rod[0] = _body.On(c, s, 0.88f * shift, 0.88f * lift);
                    rod[1] = _body.On(c, s + 0.004f + lean, 0.15f * shift, 0.15f * lift);
                    c.Thread(rod, 0.28f, 0.2f, Ink.Cytoplasm, 0.8f, 0.7f);
                }
            }
            (_body.From, _body.Span) = (0f, 1f);
        }
        /// <summary>Everything else that a cell has, for each half while it divides.</summary>
        void Fill(Canvas c, int half) {
            float shift = MathF.Cos(_roll), lift = MathF.Sin(_roll), hair = 1f - Limp;
            if (hair > 0.02f) _body.Cilia(c, Ink.Cytoplasm, 5.2f, 1.5f, 24f, 14f, 3f, 0.7f * hair, 0.11f, half == 0 ? 0f : MouthAt, 0.86f);
            for (int i = 0; i < 5; i++) {
                float s = 0.47f + 0.075f * i, r = _body.WidthAt(s) * 0.84f;
                c.Blob(_body.On(c, s, 0f, 0f), _thick * 0.06f, r, _body.ForwardAt(s), i % 2 == 0 ? _grain : Ink.Golden, 0.4f, 0.24f, 0f, 0.85f, i * 7 + 2, 0.5f);
            }
            // The mouth is a dimple with folds around it.
            Vector3 mouth = _body.On(c, MouthAt + 0.012f, 0.62f * shift, 0.62f * lift);
            float open = 1f + 1.3f * MathF.Sin(MathF.PI * MathF.Min(_swallow, 1f));
            c.Blob(mouth, 6.5f * open, 4.2f * open, _body.ForwardAt(MouthAt), Ink.Cytoplasm, -1.3f, 0.3f, 0.5f);
            c.Blob(mouth, 7.8f * open, 5.6f * open, _body.ForwardAt(MouthAt), _skin, 0.7f, 0.3f, 1f);

            // The nuclei are like a string of beads.
            for (int i = 0; i < 9; i++) {
                float s = 0.47f + 0.037f * i, t = 0.3f * MathF.Sin(i * 1.9f + _seed), r = _thick * 0.0145f;
                c.Bead(_body.Within(c, s, t * shift, t * lift, ref r), r, _nucleus, 1.1f, 0.3f, 0f, 0.4f, i);
            }
            if (half == 0) _gut.Draw(c, _body, 0.78f);
            // It pumps out water all along its back.
            for (int i = 0; i < 7; i++) {
                float s = 0.44f + 0.063f * i, beat = (_time * 0.09f + Rng.Hash(i * 5 + (int)(_seed * 9f))) % 1f;
                float r = _thick * 0.0125f * (beat < 0.93f ? MathF.Sqrt(beat / 0.93f) : (1f - beat) / 0.07f);
                if (r < 0.5f) continue;
                Vector3 p = _body.Within(c, s, -0.72f * shift, 0.5f * MathF.Abs(lift), ref r);
                c.Bead(p, r, Ink.Water, -1.5f, 0f);
                c.Bead(p, r, Ink.Cytoplasm, 0.3f, 0.25f, 1f);
            }
            for (int i = 0; i < 5; i++) {
                float h = Rng.Hash(i * 13 + (int)(_seed * 40f)), g = Rng.Hash(i * 29 + 4), r = _thick * (0.008f + 0.011f * h);
                float t = (g - 0.5f) * 1.2f;
                c.Bead(_body.Within(c, 0.45f + 0.4f * h, t * shift, t * lift, ref r), r, i % 3 == 0 ? Ink.Lime : Ink.Golden, 1.1f, 0.6f, 0f, 0.8f, i * 7 + 1);
            }
            for (int i = 0; i < _grains.Length; i++) {
                Vector4 g = _grains[i];
                float r = g.W;
                if (r * c.Detail < 0.9f) continue;
                Vector3 p = _body.Within(c, g.X + 0.012f * MathF.Sin(_time * 0.3f + g.Z * 9f), g.Y * shift - g.Z * lift, g.Y * lift + g.Z * shift, ref r);
                c.Bead(p, r, i % 13 == 0 ? Ink.Golden : _grain, 1.8f, 0.5f, i % 3 == 0 ? 0.4f : 0f);
            }
        }

        readonly Body _body = new(84);
        readonly Gut _gut = new();
        Vector4[] _grains = new Vector4[720];
        Fission _fission = new();
        Dileptus _young;
        bool _attached;
        /// <summary>How much of its last pose is left from before it was a cell of its own.</summary>
        float _ease;
        float _full, _seed, _shown;
        float _length => _full * (_fission.Going ? MathHelper.Lerp(1f, Fission.Born / Share, _fission.Near) : _fission.Grown);
        /// <summary>The size of what's inside goes with how wide it is.</summary>
        float _thick => _full * _fission.Wide * MathHelper.Lerp(1f, Fission.Narrow, _fission.Amount);
        float _time, _timer = 3f, _look, _hunting, _go = 30f, _speed, _turn, _spin, _bend, _roll;
        /// <summary>The trunk swings from its base, and the tip follows.</summary>
        float _base, _pull, _to = 1f, _sweep, _tip, _curlTo;
        float _hit, _side = 1f, _swallow;
        int _crumbs;
        Organism _aim, _held;
        Remains _spill;
        static readonly Ink _skin = new(0.72f, 0.72f, 0.6f), _grain = new(0.74f, 0.72f, 0.56f), _nucleus = new(0.62f, 0.61f, 0.54f);
    }
}
