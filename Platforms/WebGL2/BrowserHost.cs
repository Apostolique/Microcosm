using System;
using System.Runtime.InteropServices.JavaScript;

namespace GameProject {
    /// <summary>What the game asks of the page it runs in. The functions are in `index.html`.</summary>
    public static partial class BrowserHost {
        /// <summary>A value from the page's address, like `?args=--bench`. Empty when it isn't there.</summary>
        [JSImport("globalThis.microcosmOption")]
        public static partial string Option(string name);
        /// <summary>Physical pixels for each pixel of the page.</summary>
        [JSImport("globalThis.microcosmDensity")]
        public static partial double Density();
        /// <summary>Whether the main thing that points at the page is a finger.</summary>
        [JSImport("globalThis.microcosmCoarse")]
        public static partial bool Coarse();
        /// <summary>What the browser remembers under a name. Empty when there's nothing, or when the page isn't allowed to remember.</summary>
        [JSImport("globalThis.microcosmLoad")]
        public static partial string Load(string name);
        [JSImport("globalThis.microcosmSave")]
        public static partial void Save(string name, string text);
        /// <summary>Downloads a png made out of 4 bytes per pixel.</summary>
        [JSImport("globalThis.microcosmDownload")]
        public static partial void Download(string name, [JSMarshalAs<JSType.MemoryView>] Span<byte> pixels, int width, int height);
        /// <summary>Seconds of sound left to play, or -1 when the page isn't allowed to make any yet.</summary>
        [JSImport("globalThis.microcosmSoundQueued")]
        public static partial double SoundQueued();
        /// <summary>Plays 16 bit stereo samples after what's already queued.</summary>
        [JSImport("globalThis.microcosmSoundPlay")]
        public static partial void SoundPlay([JSMarshalAs<JSType.MemoryView>] Span<byte> samples, int rate);
    }
}
