using System;
using System.Globalization;
using Microsoft.Xna.Framework;

namespace GameProject {
    /// <summary>
    /// Command line switches for checking the game without playing it. `--shots &lt;folder&gt;` saves the views given with `--view`, then quits.
    /// A view is `species:optics:height[:focus offset]`, like `Paramecium:dic:240:4`, or `x,y` instead of a species.
    /// `--film &lt;seconds&gt;` saves that much of each view as 60 fps frames instead, following the species.
    /// `--warp &lt;seconds&gt;` simulates that much before the first frame, and `--until &lt;what&gt;` waits up to 20 minutes for the
    /// species of a view to do something, like `dividing`. `--size &lt;w&gt;x&lt;h&gt;` sets the size of the shots,
    /// `--scale &lt;0.4 to 1&gt;` draws the pond with fewer pixels, like a slow GPU gets, and `--bench` prints how long frames take. `--uncapped` turns vsync off.
    /// `--census` prints who is alive every two minutes of `--warp`, and `--tour &lt;seconds&gt;` prints what the auto tour shows, then quits.
    /// `--at &lt;x&gt;,&lt;y&gt;` opens the window there, which can be on another monitor.
    /// `--sample &lt;pond, sea, or moss&gt;` picks what's under the microscope.
    /// `--photo &lt;folder&gt;` takes the picture that the photo button takes, then quits.
    /// `--menu &lt;settings, help, or buttons&gt;` puts that on the shots, and `--phone &lt;density&gt;` lays it out for fingers.
    /// `--feed &lt;species&gt;[:distance]` puts one of those in front of the mouth of what's in view.
    /// `--listen &lt;file&gt;` saves what that sounds like.
    /// `--tap &lt;pixels&gt;` taps all over the shots, that far apart, and prints what's there.
    /// </summary>
    public sealed class DevOptions {
        public string ShotFolder, Photo;
        public string[] Views = [];
        public float Film;
        public float Warp;
        public string Until, Menu, Feed;
        public float Phone;
        public int Tap;
        public int Width = 1920, Height = 1080;
        public int Seed = 7;
        public Point? At;
        public Sample? Sample;
        public float Scale = 1f;
        public float Tour;
        public string Listen;
        public bool Census;
        public bool Bench;
        public bool Uncapped;
        public bool Hud = true;
        public bool Spotlight;
        /// <summary>Whether this run is only a check, which shouldn't touch what the player picked.</summary>
        public bool Checking => ShotFolder != null || Photo != null || Views.Length > 0 || Bench || Tour > 0f || !Hud;

        public static DevOptions FromArgs(string[] args) {
            var o = new DevOptions();
            for (int i = 0; i < args.Length; i++) {
                bool more = i + 1 < args.Length;
                if (args[i] == "--shots" && more) {
                    o.ShotFolder = args[++i];
                } else if (args[i] == "--photo" && more) {
                    o.Photo = args[++i];
                } else if (args[i] == "--view" && more) {
                    o.Views = args[++i].Split(';', StringSplitOptions.RemoveEmptyEntries);
                } else if (args[i] == "--warp" && more) {
                    o.Warp = float.Parse(args[++i], CultureInfo.InvariantCulture);
                } else if (args[i] == "--until" && more) {
                    o.Until = args[++i];
                } else if (args[i] == "--film" && more) {
                    o.Film = float.Parse(args[++i], CultureInfo.InvariantCulture);
                } else if (args[i] == "--tour" && more) {
                    o.Tour = float.Parse(args[++i], CultureInfo.InvariantCulture);
                } else if (args[i] == "--menu" && more) {
                    o.Menu = args[++i];
                } else if (args[i] == "--feed" && more) {
                    o.Feed = args[++i];
                } else if (args[i] == "--phone" && more) {
                    o.Phone = float.Parse(args[++i], CultureInfo.InvariantCulture);
                } else if (args[i] == "--tap" && more) {
                    o.Tap = int.Parse(args[++i], CultureInfo.InvariantCulture);
                } else if (args[i] == "--listen" && more) {
                    o.Listen = args[++i];
                } else if (args[i] == "--seed" && more) {
                    o.Seed = int.Parse(args[++i], CultureInfo.InvariantCulture);
                } else if (args[i] == "--sample" && more) {
                    o.Sample = Enum.Parse<Sample>(args[++i], true);
                } else if (args[i] == "--scale" && more) {
                    o.Scale = float.Parse(args[++i], CultureInfo.InvariantCulture);
                } else if (args[i] == "--size" && more) {
                    string[] wh = args[++i].Split('x');
                    o.Width = int.Parse(wh[0], CultureInfo.InvariantCulture);
                    o.Height = int.Parse(wh[1], CultureInfo.InvariantCulture);
                } else if (args[i] == "--at" && more) {
                    string[] xy = args[++i].Split(',');
                    o.At = new Point(int.Parse(xy[0], CultureInfo.InvariantCulture), int.Parse(xy[1], CultureInfo.InvariantCulture));
                } else if (args[i] == "--bench") {
                    o.Bench = true;
                } else if (args[i] == "--census") {
                    o.Census = true;
                } else if (args[i] == "--uncapped") {
                    o.Uncapped = true;
                } else if (args[i] == "--spotlight") {
                    o.Spotlight = true;
                } else if (args[i] == "--no-hud") {
                    o.Hud = false;
                }
            }
            return o;
        }
    }
}
