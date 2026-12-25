using System.Runtime.InteropServices.JavaScript;

namespace GameProject {
    /// <summary>What the game asks of the page it runs in. The functions are in `index.html`.</summary>
    public static partial class BrowserHost {
        /// <summary>A value from the page's address, like `?args=--bench`. Empty when it isn't there.</summary>
        [JSImport("globalThis.microcosmOption")]
        public static partial string Option(string name);
        /// <summary>What the browser remembers under a name. Empty when there's nothing, or when the page isn't allowed to remember.</summary>
        [JSImport("globalThis.microcosmLoad")]
        public static partial string Load(string name);
        [JSImport("globalThis.microcosmSave")]
        public static partial void Save(string name, string text);
    }
}
