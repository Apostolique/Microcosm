using System;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>Puts the first inhabitants in the drop.</summary>
    public static class Genesis {
        public static World Create(Sample sample = Sample.Pond) {
            var w = new World(sample);
            if (sample == Sample.Sea) Sea(w);
            else if (sample == Sample.Moss) Moss(w);
            else Pond(w);
            w.Plankton.Fill(w);
            Gather(w, sample == Sample.Pond ? 5 : 4);
            w.Crowd.Fill(w);
            return w;
        }
        /// <summary>Picks where it's crowded: the biggest debris, as long as it isn't too close to another patch.</summary>
        static void Gather(World w, int patches) {
            var clumps = w.Organisms.FindAll(o => o is Clump);
            clumps.Sort((a, b) => b.Radius.CompareTo(a.Radius));
            foreach (Organism o in clumps) {
                if (w.Patches.Count == patches) break;
                if (w.Patches.TrueForAll(p => World.Delta(p.Position, o.Position).Length() > 700f)) w.Patches.Add((Clump)o);
            }
            if (w.Patches.Count == 0) return;
            foreach (Organism o in w.Organisms) if (o.Homing > 0f && !o.Loner) o.Position = Crowd.Around(w, Rng.Int(w.Patches.Count), 1.4f);
            for (int i = 0; i < w.Patches.Count; i++) {
                w.Organisms.Add(new Web(w.Patches[i], 14 + Rng.Int(16)));
                if (w.Sample == Sample.Sea) continue;
                w.Organisms.Add(new Cysts(w.Patches[i], 5 + Rng.Int(8)));
                if (i % 2 == 0) w.Organisms.Add(new Cysts(w.Patches[i], 1 + Rng.Int(3)));
                if (w.Sample == Sample.Pond && i < 3) w.Organisms.Add(new Consortium(w.Patches[i]));
            }
        }
        static void Sea(World w) {
            for (int i = 0; i < 30; i++) {
                float r = 18f + 80f * Rng.Next() * Rng.Next();
                w.Organisms.Add(new Clump(Anywhere(), Rng.Range(-1f, 1f) * World.Depth * 0.85f, r));
            }
            for (int i = 0; i < 3; i++) w.Organisms.Add(new Bubble(Anywhere(), Rng.Range(4f, 24f), Rng.Range(16f, 46f)));
            for (int i = 0; i < 7; i++) w.Organisms.Add(new Seaweed(Anywhere(), Rng.Range(-20f, 16f), i % 7 < 4));
            for (int i = 0; i < 12; i++) w.Organisms.Add(new Coscinodiscus(Anywhere(), Rng.Range(-24f, 24f)));
            for (int i = 0; i < 10; i++) w.Organisms.Add(new Grammatophora(Anywhere(), Rng.Range(-24f, 24f)));
            for (int i = 0; i < 22; i++) w.Organisms.Add(new Diatom(Anywhere(), Rng.Range(-34f, 34f), false, i % 8 == 0));
            for (int i = 0; i < 8; i++) w.Organisms.Add(new Pleurosigma(Anywhere(), Rng.Range(-20f, 20f), true));
            for (int i = 0; i < 3; i++) w.Organisms.Add(new Bacillaria(Anywhere(), Rng.Range(-20f, 20f)));
            for (int i = 0; i < 5; i++) w.Organisms.Add(new Nematode(Anywhere(), Rng.Range(-18f, 18f)));
            for (int i = 0; i < 6; i++) w.Organisms.Add(new Noctiluca(Anywhere(), Rng.Range(-10f, 10f)));
            for (int i = 0; i < 16; i++) w.Organisms.Add(new Ceratium(Anywhere(), Rng.Range(-24f, 24f)));
            for (int i = 0; i < 9; i++) w.Organisms.Add(new Pyrocystis(Anywhere(), Rng.Range(-20f, 20f)));
            for (int i = 0; i < 42; i++) w.Organisms.Add(new Lingulodinium(Anywhere(), Rng.Range(-28f, 28f)));
            for (int i = 0; i < 5; i++) w.Organisms.Add(new Ostracod(Anywhere(), Rng.Range(-8f, 8f), i < 3 ? 1f : 0.4f));
        }
        static void Moss(World w) {
            for (int i = 0; i < 34; i++) {
                float r = 18f + 85f * Rng.Next() * Rng.Next();
                w.Organisms.Add(new Clump(Anywhere(), Rng.Range(-1f, 1f) * World.Depth * 0.85f, r));
            }
            for (int i = 0; i < 9; i++) w.Organisms.Add(new Bubble(Anywhere(), Rng.Range(4f, 24f), 16f + 70f * Rng.Next() * Rng.Next()));
            for (int i = 0; i < 5; i++) w.Organisms.Add(new Moss(Anywhere(), Rng.Range(-14f, 6f)));
            for (int i = 0; i < 9; i++) w.Organisms.Add(new LooseLeaf(Anywhere(), Rng.Range(-26f, 20f)));
            for (int i = 0; i < 5; i++) {
                Vector2 at = Anywhere();
                for (int k = 0; k < 5; k++) w.Organisms.Add(new Rotifer(World.Home(at + Rng.Disc() * 260f), Rng.Range(-14f, 14f), true));
            }
            for (int i = 0; i < 5; i++) w.Organisms.Add(new Tardigrade(Anywhere(), Rng.Range(-12f, 12f), true));
            w.Organisms.Add(new Tardigrade(Anywhere(), Rng.Range(-8f, 8f), true).Clutch(Rng.Range(20f, 80f)));
            for (int i = 0; i < 6; i++) w.Organisms.Add(new Nematode(Anywhere(), Rng.Range(-18f, 18f)));
            for (int i = 0; i < 4; i++) w.Organisms.Add(new Gastrotrich(Anywhere(), Rng.Range(-18f, 18f)));
            for (int i = 0; i < 11; i++) w.Organisms.Add(new Euglypha(Anywhere(), Rng.Range(-22f, 22f)));
            for (int i = 0; i < 4; i++) w.Organisms.Add(new Arcella(Anywhere(), Rng.Range(-20f, 20f), Rng.Next()));
            for (int i = 0; i < 24; i++) w.Organisms.Add(new Chlamydomonas(Anywhere(), Rng.Range(-30f, 30f)));
            for (int i = 0; i < 20; i++) w.Organisms.Add(new Diatom(Anywhere(), Rng.Range(-34f, 34f), null, i % 8 == 0));
            for (int i = 0; i < 6; i++) w.Organisms.Add(new Oscillatoria(Anywhere(), Rng.Range(-28f, 28f)));
            w.Organisms.Add(new Mycelium(Anywhere(), Rng.Range(-14f, 14f)));
        }
        static void Pond(World w) {
            for (int i = 0; i < 58; i++) {
                float r = 22f + 105f * Rng.Next() * Rng.Next();
                w.Organisms.Add(new Clump(Anywhere(), Rng.Range(-1f, 1f) * World.Depth * 0.85f, r));
            }
            for (int i = 0; i < 4; i++) w.Organisms.Add(new Bubble(Anywhere(), Rng.Range(4f, 24f), Rng.Range(16f, 46f)));

            for (int i = 0; i < 5; i++) {
                (Vector2 at, float z, float facing) = OnDebris(w);
                w.Organisms.Add(new Stentor(at, z, facing));
            }
            for (int i = 0; i < 6; i++) {
                (Vector2 at, float z, float facing) = OnDebris(w);
                w.Organisms.Add(new Vorticella(at, z, facing));
            }
            for (int i = 0; i < 2; i++) {
                (Vector2 at, float z, float facing) = OnDebris(w);
                w.Organisms.Add(new Zoothamnium(at, Math.Clamp(z, -10f, 10f), facing));
            }
            for (int i = 0; i < 2; i++) {
                (Vector2 at, float z, float facing) = OnDebris(w);
                w.Organisms.Add(new Opercularia(at, Math.Clamp(z, -10f, 10f), facing));
            }
            for (int i = 0; i < 3; i++) {
                Vector2 at = Anywhere();
                float heading = Rng.Angle();
                int threads = 1 + Rng.Int(4);
                for (int k = 0; k < threads; k++) w.Organisms.Add(new Spirogyra(World.Home(at + Rng.Disc() * 170f), Rng.Range(-26f, 26f), heading + Rng.Bell() * 0.5f));
            }
            for (int i = 0; i < 9; i++) w.Organisms.Add(new Paramecium(Anywhere(), Rng.Range(-20f, 20f), Rng.Range(0.85f, 1.15f), false, i % 4 == 1));
            for (int i = 0; i < 6; i++) w.Organisms.Add(new Paramecium(Anywhere(), Rng.Range(-20f, 20f), Rng.Range(0.85f, 1.15f), true));
            for (int i = 0; i < 3; i++) w.Organisms.Add(new Didinium(Anywhere(), Rng.Range(-14f, 14f)));
            for (int i = 0; i < 3; i++) w.Organisms.Add(new Dileptus(Anywhere(), Rng.Range(-14f, 14f)));
            for (int i = 0; i < 13; i++) w.Organisms.Add(new Euplotes(Anywhere(), Rng.Range(-14f, 14f), i % 3 == 2));
            for (int i = 0; i < 5; i++) w.Organisms.Add(new Nassula(Anywhere(), Rng.Range(-14f, 14f)));
            for (int i = 0; i < 3; i++) w.Organisms.Add(new Suctorian(Anywhere(), Rng.Range(-14f, 14f)));
            for (int i = 0; i < 4; i++) w.Organisms.Add(new Loxodes(Anywhere(), Rng.Range(-14f, 14f)));
            for (int i = 0; i < 13; i++) w.Organisms.Add(new SmallCiliate(Anywhere(), Rng.Range(-28f, 28f), i % 3 == 0));
            for (int i = 0; i < 2; i++) w.Organisms.Add(new Amoeba(Anywhere(), Rng.Range(-20f, 0f)));
            for (int i = 0; i < 4; i++) w.Organisms.Add(new Volvox(Anywhere(), Rng.Range(-12f, 12f)));
            for (int i = 0; i < 4; i++) w.Organisms.Add(new Colony(Colony.Kin.Gonium, Anywhere(), Rng.Range(-14f, 14f)));
            for (int i = 0; i < 5; i++) w.Organisms.Add(new Colony(Colony.Kin.Eudorina, Anywhere(), Rng.Range(-14f, 14f)));
            Vector2 synura = Anywhere();
            for (int i = 0; i < 7; i++) w.Organisms.Add(new Colony(Colony.Kin.Synura, i < 5 ? World.Home(synura + Rng.Disc() * 300f) : Anywhere(), Rng.Range(-20f, 20f)));
            for (int i = 0; i < 9; i++) w.Organisms.Add(new Pediastrum(Anywhere(), Rng.Range(-16f, 16f), i % 3 == 0));
            for (int i = 0; i < 12; i++) w.Organisms.Add(new Euglena(Anywhere(), Rng.Range(-24f, 24f)));
            for (int i = 0; i < 26; i++) w.Organisms.Add(new Chlamydomonas(Anywhere(), Rng.Range(-30f, 30f)));
            for (int i = 0; i < 8; i++) w.Organisms.Add(new Oscillatoria(Anywhere(), Rng.Range(-28f, 28f)));
            for (int i = 0; i < 30; i++) w.Organisms.Add(new Diatom(Anywhere(), Rng.Range(-34f, 34f), null, i % 8 == 0));
            for (int i = 0; i < 5; i++) w.Organisms.Add(new Desmid(Anywhere(), Rng.Range(-14f, 14f)));
            for (int i = 0; i < 5; i++) w.Organisms.Add(new Yeast(Anywhere(), Rng.Range(-20f, 20f), 12 + Rng.Int(80)));
            for (int i = 0; i < 2; i++) w.Organisms.Add(new Mycelium(Anywhere(), Rng.Range(-14f, 14f)));
            for (int i = 0; i < 4; i++) w.Organisms.Add(new Heliozoan(Anywhere(), Rng.Range(-18f, 18f)));
            for (int i = 0; i < 5; i++) w.Organisms.Add(new Arcella(Anywhere(), Rng.Range(-20f, 20f), Rng.Next()));
            for (int i = 0; i < 3; i++) w.Organisms.Add(new Rotifer(Anywhere(), Rng.Range(-16f, 16f)));
            for (int i = 0; i < 4; i++) w.Organisms.Add(new Nematode(Anywhere(), Rng.Range(-18f, 18f)));
            for (int i = 0; i < 3; i++) w.Organisms.Add(new Tardigrade(Anywhere(), Rng.Range(-14f, 14f)));
            w.Organisms.Add(new Tardigrade(Anywhere(), Rng.Range(-8f, 8f)).Clutch(Rng.Range(20f, 80f)));
            for (int i = 0; i < 4; i++) w.Organisms.Add(new WaterFlea(Anywhere(), Rng.Range(-8f, 8f), i == 0 ? 0.5f : 1f));
            for (int i = 0; i < 3; i++) w.Organisms.Add(new Cyclops(Anywhere(), Rng.Range(-8f, 8f), 1f, i < 2));
            for (int i = 0; i < 4; i++) w.Organisms.Add(new Cyclops(Anywhere(), Rng.Range(-14f, 14f), Rng.Range(0.05f, 0.4f)));
            for (int i = 0; i < 4; i++) w.Organisms.Add(new Gastrotrich(Anywhere(), Rng.Range(-18f, 18f)));
            for (int i = 0; i < 4; i++) w.Organisms.Add(new Lacrymaria(Anywhere(), Rng.Range(-14f, 14f)));
            for (int i = 0; i < 5; i++) w.Organisms.Add(new Pleurosigma(Anywhere(), Rng.Range(-20f, 20f), false));
            for (int i = 0; i < 6; i++) w.Organisms.Add(new Asterionella(Anywhere(), Rng.Range(-26f, 26f)));
            w.Organisms.Add(new Bacillaria(Anywhere(), Rng.Range(-20f, 20f)));
            for (int i = 0; i < 2; i++) Sprout(w, Anywhere(), 1f, w.Organisms);
            Root(w, true, w.Organisms);
            Root(w, false, w.Organisms);
        }
        /// <summary>A few always find their way in from the rest of the pond, so a species that dies out comes back.</summary>
        public static void Visit(World w) {
            Vector2 at = Anywhere();
            if (w.InView(at, 350f)) return;
            float z = Rng.Range(-24f, 24f);
            if (w.Sample == Sample.Sea) {
                if (w.CountDiatoms(false) < 12) w.Add(new Diatom(at, z, false));
                else if (w.Count<Nematode>() < 3) w.Add(new Nematode(at, z));
                else if (w.Count<Lingulodinium>() < 16) w.Add(new Lingulodinium(at, z));
                else if (w.Count<Ceratium>() < 9) w.Add(new Ceratium(at, z));
                else if (w.Count<Pyrocystis>() < 7) w.Add(new Pyrocystis(at, z));
                else if (w.Count<Ostracod>() < 3) w.Add(new Ostracod(at, z * 0.3f, 0.5f));
                else if (w.Count<Noctiluca>() < 4) w.Add(new Noctiluca(at, z * 0.4f, 0.7f));
                return;
            }
            if (w.Sample == Sample.Moss) {
                if (w.Count<Chlamydomonas>() < 12) w.Add(new Chlamydomonas(at, z));
                else if (w.Count<Rotifer>() < 16) w.Add(new Rotifer(at, z * 0.6f, true));
                else if (w.CountDiatoms(false) < 8) w.Add(new Diatom(at, z, false));
                else if (w.Count<Nematode>() < 3) w.Add(new Nematode(at, z));
                else if (w.Count<Gastrotrich>() < 3) w.Add(new Gastrotrich(at, z));
                else if (w.Count<Tardigrade>() < 4) w.Add(new Tardigrade(at, z * 0.5f, true));
                else if (w.Count<Euglypha>() < 7) w.Add(new Euglypha(at, z));
                else if (w.Count<Arcella>() < 3) w.Add(new Arcella(at, z, 0.3f));
                return;
            }
            if (w.Count<Paramecium>(p => !p.Green) < 4) w.Add(new Paramecium(at, z, 0.8f, false, Rng.Next() < 0.25f));
            else if (w.Count<Paramecium>(p => p.Green) < 3) w.Add(new Paramecium(at, z, 0.8f, true));
            else if (w.Count<Didinium>() < 2) w.Add(new Didinium(at, z * 0.6f));
            else if (w.Count<Dileptus>() < 2) w.Add(new Dileptus(at, z * 0.6f));
            else if (w.Count<Euplotes>(e => !e.Round) < 5) w.Add(new Euplotes(at, z * 0.6f));
            else if (w.Count<Euplotes>(e => e.Round) < 2) w.Add(new Euplotes(at, z * 0.6f, true));
            else if (w.Count<Oscillatoria>() < 5) w.Add(new Oscillatoria(at, z));
            else if (w.Count<Nassula>(n => !n.Infected) < 3) w.Add(new Nassula(at, z * 0.6f));
            else if (Rng.Next() < 0.2f && w.Count<Suctorian>() + w.Count<Nassula>(n => n.Infected) == 0) w.Add(new Suctorian(at, z * 0.6f));
            else if (w.Count<Loxodes>() < 3) w.Add(new Loxodes(at, z));
            else if (w.CountSmall(true) < 3) w.Add(new SmallCiliate(at, z, true));
            else if (w.CountSmall(false) < 7) w.Add(new SmallCiliate(at, z, false));
            else if (w.Count<Euglena>() < 5) w.Add(new Euglena(at, z));
            else if (w.Count<Chlamydomonas>() < 10) w.Add(new Chlamydomonas(at, z));
            else if (w.Count<Euglena>() < 6) w.Add(new Euglena(at, z));
            else if (w.CountDiatoms(false) < 8) w.Add(new Diatom(at, z, false));
            else if (w.Count<Heliozoan>() < 2) w.Add(new Heliozoan(at, z));
            else if (w.Count<Arcella>() < 3) w.Add(new Arcella(at, z, 0.3f));
            else if (w.Count<Rotifer>() < 2) w.Add(new Rotifer(at, z));
            else if (w.Count<Nematode>() < 3) w.Add(new Nematode(at, z));
            else if (w.Count<Gastrotrich>() < 3) w.Add(new Gastrotrich(at, z));
            else if (w.Count<Lacrymaria>() < 3) w.Add(new Lacrymaria(at, z * 0.6f));
            else if (w.Count<Tardigrade>() < 2) w.Add(new Tardigrade(at, z));
            else if (w.Count<WaterFlea>() < 3) w.Add(new WaterFlea(at, z * 0.3f, 0.7f));
            else if (w.Count<Cyclops>(o => !o.Larva) < 2) w.Add(new Cyclops(at, z * 0.3f, 0.7f));
            else if (w.Count<Cyclops>(o => o.Larva) < 2) w.Add(new Cyclops(at, z * 0.5f, 0.05f));
            else if (w.Count<Colony>(o => o.Kind == Colony.Kin.Gonium) < 3) w.Add(new Colony(Colony.Kin.Gonium, at, z * 0.6f));
            else if (w.Count<Colony>(o => o.Kind == Colony.Kin.Eudorina) < 4) w.Add(new Colony(Colony.Kin.Eudorina, at, z * 0.6f));
            else if (w.Count<Stentor>() < 3) Settle(w);
            else if (w.Count<Pythium>() < 1) Sprout(w, at, 0f);
        }
        /// <summary>A spot on debris for a trumpet that swims around: near, in focus, and away from the others.</summary>
        internal static (Vector2 At, float Z, float Heading) Seat(World w, Vector2 near) {
            (Vector2 At, float Z, float Heading) best = default;
            float least = float.MaxValue;
            for (int tries = 0; tries < 24; tries++) {
                (Vector2 At, float Z, float Heading) spot = OnDebris(w);
                float far = World.Delta(near, spot.At).Length() + MathF.Abs(spot.Z) * 12f;
                foreach (Organism o in w.Organisms) if (o is Stentor && World.Delta(o.Position, spot.At).Length() < 220f) far += 2000f;
                if (far >= least) continue;
                least = far;
                best = spot;
            }
            return best;
        }
        /// <summary>A young trumpet comes in from somewhere else.</summary>
        public static void Settle(World w) {
            for (int tries = 0; tries < 8; tries++) {
                (Vector2 at, float z, float facing) = OnDebris(w);
                if (w.InView(at, 500f)) continue;
                w.Add(new Stentor(at, z, facing) { Energy = 0.6f });
                return;
            }
        }

        /// <summary>A spore finds a piece of debris that's near and in focus.</summary>
        public static void Sprout(World w, Vector2 near, float grown, System.Collections.Generic.List<Organism> to = null) {
            (Vector2 At, float Z, float Heading) best = default;
            float least = float.MaxValue;
            for (int tries = 0; tries < 16; tries++) {
                (Vector2 At, float Z, float Heading) spot = OnDebris(w);
                float far = World.Delta(near, spot.At).Length() + MathF.Abs(spot.Z) * 25f;
                foreach (Organism o in w.Organisms) if (o is Pythium or Mycelium && World.Delta(o.Position, spot.At).Length() < 500f) far += 2000f;
                if (far >= least) continue;
                least = far;
                best = spot;
            }
            var p = new Pythium(best.At, Math.Clamp(best.Z, -14f, 14f), best.Heading, grown);
            if (to == null) w.Add(p);
            else to.Add(p);
        }

        /// <summary>A Hydra finds a spot, as far away as possible from the others.</summary>
        public static void Root(World w, bool green, System.Collections.Generic.List<Organism> to = null) {
            (Vector2 At, float Z, float Heading) best = default;
            float most = -1f;
            for (int tries = 0; tries < 12; tries++) {
                (Vector2 At, float Z, float Heading) spot = OnDebris(w);
                if (to == null && w.InView(spot.At, 900f)) continue;
                float room = World.Size;
                foreach (Organism o in w.Organisms) if (o is Hydra) room = MathF.Min(room, World.Delta(o.Position, spot.At).Length());
                if (room <= most) continue;
                most = room;
                best = spot;
            }
            if (most < 0f) return;
            var h = new Hydra(best.At, best.Z, best.Heading, green);
            if (to == null) w.Add(h);
            else to.Add(h);
        }

        /// <summary>A spot on the edge of a clump, with the direction that faces away from it.</summary>
        static (Vector2 At, float Z, float Heading) OnDebris(World w) {
            // The clumps come first in the list and never leave.
            int clumps = 0;
            while (clumps < w.Organisms.Count && w.Organisms[clumps] is Clump) clumps++;
            var c = (Clump)w.Organisms[Rng.Int(clumps)];
            float a = Rng.Angle();
            return (World.Home(c.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * c.Radius * 0.5f), c.Z, a);
        }
        static Vector2 Anywhere() => new Vector2(Rng.Next(), Rng.Next()) * World.Size;
    }
}
