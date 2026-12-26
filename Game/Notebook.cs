using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json.Serialization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GameProject {
    /// <summary>What a notebook looks like when it's saved. The pictures are kept on their own.</summary>
    public class NotebookData {
        /// <summary>What's good about the best picture of every shot.</summary>
        public Dictionary<string, Merit> Shots { get; set; } = [];
    }
    [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
    [JsonSerializable(typeof(NotebookData))]
    internal partial class NotebookContext : JsonSerializerContext { }

    [Flags]
    public enum Merit { None = 0, Found = 1, Sharp = 2, Framed = 4, Lit = 8 }

    /// <summary>A picture to get.</summary>
    /// <param name="Label">What it's called in the notebook.</param>
    /// <param name="Hint">How to get it, in two short lines at most.</param>
    /// <param name="When">What the subject has to be doing, like its `Moment` says it. Empty for a portrait.</param>
    public sealed record Shot(string Label, string Hint, params string[] When);

    /// <param name="Title">Short enough to fit under a small picture.</param>
    /// <param name="Light">What it looks best in.</param>
    /// <param name="Names">What the subjects are called. The first one is the title of the page.</param>
    public sealed record Page(string Title, Optics Light, string[] Names, params Shot[] Shots) {
        public string KeyOf(Shot shot) => $"{Names[0]}/{shot.Label}";
        /// <summary>Something that glows only shows on a dark background.</summary>
        public Optics LightOf(Shot shot) => shot.Label == "Glowing" ? Optics.Darkfield : Light;
    }

    /// <summary>A picture that was just taken.</summary>
    /// <param name="Advice">What would make it better, or null.</param>
    /// <param name="Better">Whether it goes in the notebook.</param>
    public sealed record Verdict(Page Page, Shot Shot, Merit Merit, string Advice, bool Better, Organism Subject) {
        public int Stars => Notebook.StarsFor(Merit);
    }

    /// <summary>A page for every species, with pictures of it and of what it does.</summary>
    public sealed class Notebook : IDisposable {
        /// <param name="keep">Whether it's saved. A run that only checks something starts with an empty one.</param>
        public Notebook(GraphicsDevice gd, bool keep) {
            _gd = gd;
            _keep = keep;
            if (keep) _data = Store.Load("Notebook.json", NotebookContext.Default.NotebookData, true);
            foreach ((_, Page[] pages) in Chapters) {
                foreach (Page p in pages) {
                    foreach (string name in p.Names) _pages[name] = p;
                    Most += p.Shots.Length * 3;
                }
            }
        }

        /// <summary>One for finding it, one for a sharp picture that fills the view, and one for the right light.</summary>
        public static int StarsFor(Merit m) => m == Merit.None ? 0 : 1 + (m.HasFlag(Merit.Sharp | Merit.Framed) ? 1 : 0) + (m.HasFlag(Merit.Lit) ? 1 : 0);
        public Merit MeritOf(Page page, Shot shot) => _data.Shots.GetValueOrDefault(page.KeyOf(shot));
        public int StarsOf(Page page) {
            int stars = 0;
            foreach (Shot s in page.Shots) stars += StarsFor(MeritOf(page, s));
            return stars;
        }
        public int Stars {
            get {
                int stars = 0;
                foreach ((_, Page[] pages) in Chapters) foreach (Page p in pages) stars += StarsOf(p);
                return stars;
            }
        }
        /// <summary>How many stars there are to get.</summary>
        public int Most { get; }

        /// <summary>What would make a picture better, the most important thing first.</summary>
        public static string Advice(Page page, Shot shot, Merit m) =>
            !m.HasFlag(Merit.Sharp) ? "Get it in focus" : !m.HasFlag(Merit.Framed) ? "Let it fill the view" : !m.HasFlag(Merit.Lit) ? $"Try {Hud.Name(page.LightOf(shot))}" : null;

        /// <summary>Finds what a picture is of, and how good it is. Null when there's nothing in it for the notebook.</summary>
        /// <param name="followed">What the player follows, which is most likely what they mean.</param>
        public Verdict Judge(World w, Microscope scope, Vector2 half, Organism followed) {
            Verdict best = null;
            float most = 0f;
            foreach (Organism o in w.Organisms) {
                if (o.Name == null || o.Captor != null) continue;
                Vector2 off = World.Delta(scope.Position, o.Center);
                if (MathF.Abs(off.X) > half.X * 0.9f || MathF.Abs(off.Y) > half.Y * 0.9f) continue;
                float good = Math.Clamp(o.GoodView, Microscope.MinView, Microscope.MaxView), zoom = scope.View / good, blur = MathF.Abs(o.CenterZ - scope.Focus) * scope.Cone / scope.View;
                if (zoom > 4.5f || blur > 0.12f || !Find(w, scope, o, off, out Page page, out Shot shot)) continue;

                float aside = off.Length() / scope.View;
                var merit = Merit.Found;
                if (blur < 0.025f) merit |= Merit.Sharp;
                if (zoom is > 0.55f and < 1.75f && aside < 0.24f) merit |= Merit.Framed;
                if (scope.Optics == page.LightOf(shot)) merit |= Merit.Lit;
                float score = StarsFor(merit) + 1f - aside - blur * 8f + (o == followed ? 4f : 0f) + (shot.When.Length > 0 ? 0.6f : 0f);
                if (score <= most) continue;
                most = score;
                string advice = !merit.HasFlag(Merit.Sharp) ? "Get it in focus" : zoom >= 1.75f ? "Get closer" : zoom <= 0.55f ? "Step back" : !merit.HasFlag(Merit.Framed) ? "Put it in the middle" : Advice(page, shot, merit);
                best = new Verdict(page, shot, merit, advice, StarsFor(merit) >= StarsFor(MeritOf(page, shot)), o);
            }
            return best;
        }
        bool Find(World w, Microscope scope, Organism o, Vector2 off, out Page page, out Shot shot) {
            shot = null;
            string name = o.Name, what = o.Moment(w).What;
            int comma = name.IndexOf(',');
            if (comma > 0) (name, what) = (name[..comma], what ?? name[(comma + 2)..]);
            if (!_pages.TryGetValue(name, out page)) return false;
            bool lured = scope.Spotlight && off.Length() < scope.Spot;
            foreach (Shot s in page.Shots) {
                bool fits = s.When.Length == 0 ? !Special(page, name) : Array.IndexOf(s.When, what) >= 0 || Array.IndexOf(s.When, name) >= 0 || lured && s.When[0] == Light;
                // What it's doing goes first. A portrait is always there when that one is as good as it gets.
                if (fits && (shot == null || StarsFor(MeritOf(page, shot)) == 3 || s.When.Length > 0 && StarsFor(MeritOf(page, s)) < 3)) shot = s;
            }
            return shot != null;
        }
        /// <summary>Whether a name has a shot of its own, like the larva of a Cyclops.</summary>
        static bool Special(Page page, string name) {
            foreach (Shot s in page.Shots) if (Array.IndexOf(s.When, name) >= 0) return true;
            return false;
        }

        /// <summary>Puts a picture in the notebook, in the place of the one that was there.</summary>
        /// <param name="pixels">A square of `Side` by `Side` pixels, with 4 bytes each.</param>
        public Texture2D Keep(Verdict v, byte[] pixels) {
            string key = v.Page.KeyOf(v.Shot);
            _data.Shots[key] = v.Merit;
            _pictures.GetValueOrDefault(key)?.Dispose();
            Texture2D shown = _pictures[key] = Show(pixels);
            if (!_keep) return shown;
            Store.Write(FileOf(key), Pack(pixels), true);
            Store.Save("Notebook.json", _data, NotebookContext.Default.NotebookData, true);
            return shown;
        }
        /// <summary>The picture of a shot, or null. Only one gets loaded per frame, so the others follow a bit later.</summary>
        public Texture2D Picture(Page page, Shot shot) {
            string key = page.KeyOf(shot);
            if (_pictures.TryGetValue(key, out Texture2D picture) || _loaded || !_data.Shots.ContainsKey(key)) return picture;
            _loaded = true;
            byte[] pixels = Unpack(_keep ? Store.Read(FileOf(key), true) : null);
            return _pictures[key] = pixels == null ? null : Show(pixels);
        }
        /// <summary>The first picture there is on a page.</summary>
        public Texture2D Cover(Page page) {
            foreach (Shot s in page.Shots) if (MeritOf(page, s) != Merit.None) return Picture(page, s);
            return null;
        }
        public void Update() => _loaded = false;
        /// <summary>Shows a picture that isn't good enough to keep. It's gone when the next one comes.</summary>
        public Texture2D Reject(byte[] pixels) {
            _rejected?.Dispose();
            return _rejected = Show(pixels);
        }

        Texture2D Show(byte[] pixels) {
            var t = new Texture2D(_gd, Side, Side);
            t.SetData(pixels);
            return t;
        }
        static string FileOf(string key) => $"Notebook {key.Replace('/', ' ')}.txt";

        /// <summary>Cuts a square around the subject out of a bigger picture, and makes it as small as the ones in the notebook.</summary>
        public static byte[] Cut(byte[] from, int width, int height, Vector2 center, float side) {
            side = Math.Clamp(side, Side, Math.Min(width, height));
            float left = Math.Clamp(center.X - side * 0.5f, 0f, width - side), top = Math.Clamp(center.Y - side * 0.5f, 0f, height - side), step = side / Side;
            int taps = Math.Clamp((int)MathF.Ceiling(step), 1, 8);
            var to = new byte[Side * Side * 4];
            for (int y = 0; y < Side; y++) {
                for (int x = 0; x < Side; x++) {
                    int r = 0, g = 0, b = 0;
                    for (int j = 0; j < taps; j++) {
                        int row = Math.Min((int)(top + (y + (j + 0.5f) / taps) * step), height - 1) * width;
                        for (int i = 0; i < taps; i++) {
                            int at = (row + Math.Min((int)(left + (x + (i + 0.5f) / taps) * step), width - 1)) * 4;
                            r += from[at];
                            g += from[at + 1];
                            b += from[at + 2];
                        }
                    }
                    int o = (y * Side + x) * 4, n = taps * taps;
                    to[o] = (byte)(r / n);
                    to[o + 1] = (byte)(g / n);
                    to[o + 2] = (byte)(b / n);
                    to[o + 3] = 255;
                }
            }
            return to;
        }

        // A browser only remembers a few megabytes, so the color gets stored with half as many pixels as the brightness.
        internal static string Pack(byte[] pixels) {
            const int half = Side / 2;
            var planes = new byte[Side * Side + half * half * 2];
            for (int y = 0; y < Side; y++) {
                int last = 0;
                for (int x = 0; x < Side; x++) {
                    int i = (y * Side + x) * 4, v = (pixels[i] * 77 + pixels[i + 1] * 150 + pixels[i + 2] * 29) >> 10;
                    planes[y * Side + x] = (byte)(v - last);
                    last = v;
                }
            }
            for (int plane = 0; plane < 2; plane++) {
                for (int y = 0; y < half; y++) {
                    int last = 0;
                    for (int x = 0; x < half; x++) {
                        int sum = 0;
                        for (int k = 0; k < 4; k++) {
                            int i = ((y * 2 + k / 2) * Side + x * 2 + k % 2) * 4, light = (pixels[i] * 77 + pixels[i + 1] * 150 + pixels[i + 2] * 29) >> 8;
                            sum += pixels[i + plane * 2] - light + 256;
                        }
                        int v = sum >> 5;
                        planes[Side * Side + plane * half * half + y * half + x] = (byte)(v - last);
                        last = v;
                    }
                }
            }
            using var packed = new MemoryStream();
            using (var zip = new DeflateStream(packed, CompressionLevel.Optimal, true)) zip.Write(planes);
            return Convert.ToBase64String(packed.GetBuffer(), 0, (int)packed.Length);
        }
        /// <summary>Gives null when there's nothing there, or when it can't be read.</summary>
        internal static byte[] Unpack(string text) {
            if (string.IsNullOrEmpty(text)) return null;
            const int half = Side / 2;
            var planes = new byte[Side * Side + half * half * 2];
            try {
                using var zip = new DeflateStream(new MemoryStream(Convert.FromBase64String(text)), CompressionMode.Decompress);
                zip.ReadExactly(planes);
            } catch (Exception e) when (e is FormatException or IOException or InvalidDataException) {
                return null;
            }
            for (int i = 0; i < planes.Length; i++) {
                int x = i < Side * Side ? i % Side : (i - Side * Side) % half;
                if (x > 0) planes[i] += planes[i - 1];
            }
            var pixels = new byte[Side * Side * 4];
            for (int y = 0; y < Side; y++) {
                for (int x = 0; x < Side; x++) {
                    float light = planes[y * Side + x] * 4 + 2, red = Color(0, x, y), blue = Color(1, x, y);
                    int o = (y * Side + x) * 4;
                    pixels[o] = Byte(light + red);
                    pixels[o + 1] = Byte(light - (red * 77f + blue * 29f) / 150f);
                    pixels[o + 2] = Byte(light + blue);
                    pixels[o + 3] = 255;
                }
            }
            return pixels;

            float Color(int plane, int x, int y) {
                // Halfway between the four closest ones.
                float fx = Math.Clamp((x - 0.5f) * 0.5f, 0f, half - 1.001f), fy = Math.Clamp((y - 0.5f) * 0.5f, 0f, half - 1.001f);
                int ix = (int)fx, iy = (int)fy, at = Side * Side + plane * half * half + iy * half + ix;
                fx -= ix;
                fy -= iy;
                float v = MathHelper.Lerp(MathHelper.Lerp(planes[at], planes[at + 1], fx), MathHelper.Lerp(planes[at + half], planes[at + half + 1], fx), fy);
                return v * 8f + 4f - 256f;
            }
            static byte Byte(float v) => (byte)Math.Clamp(v, 0f, 255f);
        }

        public void Dispose() {
            foreach (Texture2D t in _pictures.Values) t?.Dispose();
            _pictures.Clear();
            _rejected?.Dispose();
        }

        /// <summary>Width and height of a picture in the notebook.</summary>
        public const int Side = 144;
        const string Light = "in the spotlight";

        static Shot Portrait(string hint = "Any good look at it") => new("Portrait", hint);
        static Shot Dividing(string hint = "It divides when\nit's well fed") => new("Dividing", hint, "dividing");
        static Shot Lured(string hint = "Turn on the spotlight\nand wait for one") => new("Drawn to light", hint, Light);
        static Shot Glows() => new("Glowing", "Tap it, or wait until\nsomething bumps into it", "glowing");
        static Shot Bursts() => new("Bursting", "A starved one\ndoesn't hold together", "dying");
        static Shot Hunts() => new("Hunting", "When there's prey\nclose by", "hunting");
        static Shot Eats(string hint = "Follow one that hunts") => new("Feeding", hint, "feeding");

        /// <summary>Everything there is to find.</summary>
        public static readonly (string Name, Page[] Pages)[] Chapters = [
            ("Ciliates", [
                new("Paramecium", Optics.Dic, ["Paramecium caudatum"], Portrait(), Dividing(), Bursts()),
                new("Green Paramecium", Optics.Brightfield, ["Paramecium bursaria"], Portrait(), Dividing(), Lured()),
                new("Stentor", Optics.Brightfield, ["Stentor coeruleus"], Portrait(), Dividing(), new("On the move", "Follow the half that\nleaves after dividing", "looking for a place to settle")),
                new("Vorticella", Optics.Dic, ["Vorticella"], Portrait()),
                new("Zoothamnium", Optics.Dic, ["Zoothamnium"], Portrait(), new("Pulling back", "Tap it", "pulling back")),
                new("Opercularia", Optics.Dic, ["Opercularia"], Portrait()),
                new("Didinium", Optics.Dic, ["Didinium nasutum"], Portrait(), new("Catching", "It only hunts\nParamecium", "catching"), new("Swallowing", "Stay with one that\ncaught a Paramecium", "swallowing"), Dividing()),
                new("Dileptus", Optics.Dic, ["Dileptus"], Portrait(), new("Poisoning", "When its trunk\ntouches something", "poisoning"), new("Scooping", "When a Paramecium\nbursts next to it", "scooping up its prey"), Dividing()),
                new("Lacrymaria", Optics.Dic, ["Lacrymaria olor"], Portrait(), Hunts(), Eats(), Dividing()),
                new("Nassula", Optics.Brightfield, ["Nassula ornata"], Portrait(), Eats("It eats Oscillatoria\nlike spaghetti"), Dividing(), new("Parasites", "When a suctorian\nmultiplied inside", "full of parasites", "getting infected")),
                new("Suctorian", Optics.Dic, ["Suctorian"], Portrait()),
                new("Loxodes", Optics.Darkfield, ["Loxodes magnus"], Portrait(), Hunts(), Dividing()),
                new("Coleps", Optics.Dic, ["Coleps hirtus"], Portrait(), Eats("They gather around\ndying cells"), Dividing()),
                new("Halteria", Optics.Dic, ["Halteria"], Portrait(), Dividing()),
                new("Euplotes", Optics.Dic, ["Euplotes"], Portrait(), new("Walking", "They walk along\nthe debris", "walking on debris"), Dividing()),
                new("Aspidisca", Optics.Dic, ["Aspidisca"], Portrait(), new("Walking", "They walk along\nthe debris", "walking on debris"), Dividing()),
            ]),
            ("Algae", [
                new("Volvox", Optics.Darkfield, ["Volvox aureus"], Portrait()),
                new("Gonium", Optics.Brightfield, ["Gonium"], Portrait(), new("Releasing", "A ripe one falls apart\ninto small colonies", "releasing young colonies")),
                new("Eudorina", Optics.Brightfield, ["Eudorina"], Portrait(), new("Releasing", "A ripe one falls apart\ninto small colonies", "releasing young colonies")),
                new("Synura", Optics.Dic, ["Synura"], Portrait(), Lured()),
                new("Pediastrum", Optics.Brightfield, ["Pediastrum"], Portrait()),
                new("Chlamydomonas", Optics.Dic, ["Chlamydomonas"], Portrait(), Lured()),
                new("Euglena", Optics.Dic, ["Euglena gracilis"], Portrait(), Lured()),
                new("Chlorochromatium", Optics.Brightfield, ["Chlorochromatium and sulfur bacteria"], Portrait("On the edge of\nthe biggest debris"), Lured("Put the spotlight\nnext to them")),
                new("Spirogyra", Optics.Brightfield, ["Spirogyra"], Portrait()),
                new("Oscillatoria", Optics.Brightfield, ["Oscillatoria"], Portrait()),
                new("Micrasterias", Optics.Brightfield, ["Micrasterias"], Portrait()),
                new("Pinnularia", Optics.Dic, ["Pinnularia viridis"], Portrait()),
                new("Navicula", Optics.Dic, ["Navicula"], Portrait()),
                new("Gyrosigma", Optics.Dic, ["Gyrosigma"], Portrait()),
                new("Asterionella", Optics.Darkfield, ["Asterionella"], Portrait()),
                new("Bacillaria", Optics.Darkfield, ["Bacillaria"], Portrait()),
            ]),
            ("Animals and more", [
                new("Tardigrade", Optics.Dic, ["Tardigrade", "Young tardigrade", "Eggs of a tardigrade"], Portrait(), new("Molting", "It walks out of\nits old skin", "leaving its old skin", "laying eggs in its old skin"), new("Eggs", "They're in a skin that\na tardigrade left", "Eggs of a tardigrade"), new("Hatching", "Stay with the eggs", "hatching")),
                new("Cyclops", Optics.Darkfield, ["Cyclops", "Nauplius"], Portrait(), new("Larva", "It rows around with\nsix legs", "Nauplius"), new("Hatching", "Follow one that\ncarries eggs", "hatching"), new("Molting", "A larva that\nate enough", "molting")),
                new("Hydra", Optics.Darkfield, ["Hydra viridissima", "Hydra vulgaris"], Portrait(), new("Catching", "When a water flea\ntouches an arm", "catching"), Eats("Stay with one that\ncaught something")),
                new("Water flea", Optics.Darkfield, ["Water flea"], Portrait()),
                new("Rotifer", Optics.Dic, ["Rotifer"], Portrait(), new("Crawling", "It stretches\nlike a worm", "crawling")),
                new("Gastrotrich", Optics.Dic, ["Gastrotrich"], Portrait()),
                new("Nematode", Optics.Dic, ["Nematode"], Portrait()),
                new("Amoeba", Optics.Dic, ["Amoeba proteus"], Portrait(), Hunts(), Eats()),
                new("Arcella", Optics.Brightfield, ["Arcella"], Portrait()),
                new("Actinophrys", Optics.Dic, ["Actinophrys sol"], Portrait(), Eats("When something swims\ninto its spines")),
                new("Pythium", Optics.Brightfield, ["Pythium"], Portrait("On the debris"), new("Filling up", "The tip of a thread\nswells up", "filling a spore sac"), new("Splitting", "Stay with a full sac", "dividing into spores"), new("Spores", "Stay until it opens", "releasing spores")),
                new("Aspergillus", Optics.Brightfield, ["Aspergillus"], Portrait()),
                new("Yeast", Optics.Fluorescence, ["Saccharomyces cerevisiae"], Portrait()),
                new("Cysts", Optics.Brightfield, ["Ciliate cysts"], Portrait("On the edge of\nthe biggest debris")),
                new("Moss", Optics.Brightfield, ["Moss", "Moss leaf"], Portrait("In the moss sample")),
                new("Euglypha", Optics.Dic, ["Euglypha"], Portrait("In the moss sample")),
            ]),
            ("Seawater", [
                new("Noctiluca", Optics.Darkfield, ["Noctiluca scintillans"], Portrait("In the seawater"), Glows(), Eats("When it caught\nsomething")),
                new("Ceratium", Optics.Dic, ["Ceratium"], Portrait("In the seawater"), Glows()),
                new("Pyrocystis", Optics.Dic, ["Pyrocystis lunula"], Portrait("In the seawater"), Glows()),
                new("Lingulodinium", Optics.Dic, ["Lingulodinium"], Portrait("In the seawater"), Glows(), Lured()),
                new("Ostracod", Optics.Darkfield, ["Ostracod"], Portrait("In the seawater"), new("Closed up", "When something big\nbumps into it", "closed up")),
                new("Polysiphonia", Optics.Brightfield, ["Polysiphonia"], Portrait("In the seawater")),
                new("Ectocarpus", Optics.Brightfield, ["Ectocarpus"], Portrait("In the seawater")),
                new("Coscinodiscus", Optics.Darkfield, ["Coscinodiscus"], Portrait("In the seawater")),
                new("Grammatophora", Optics.Dic, ["Grammatophora"], Portrait("In the seawater")),
                new("Pleurosigma", Optics.Dic, ["Pleurosigma"], Portrait("In the seawater")),
            ]),
        ];
        readonly GraphicsDevice _gd;
        readonly bool _keep;
        readonly NotebookData _data = new();
        readonly Dictionary<string, Page> _pages = [];
        readonly Dictionary<string, Texture2D> _pictures = [];
        Texture2D _rejected;
        bool _loaded;
    }
}
