#if !BROWSER
using System;
using System.IO;
#endif
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace GameProject {
    /// <summary>
    /// Keeps text next to the game, or in the browser's storage. What the player made goes in a folder that's still there when they get
    /// a new version.
    /// </summary>
    public static class Store {
        /// <summary>Gives the defaults when there's nothing saved, or when it can't be read.</summary>
        public static T Load<T>(string name, JsonTypeInfo<T> info, bool made = false) where T : new() {
            try {
                string text = Read(name, made);
                return string.IsNullOrEmpty(text) ? new T() : JsonSerializer.Deserialize(text, info) ?? new T();
            } catch (JsonException) {
                return new T();
            }
        }
        public static void Save<T>(string name, T value, JsonTypeInfo<T> info, bool made = false) => Write(name, JsonSerializer.Serialize(value, info), made);

#if BROWSER
        public static string Read(string name, bool made = false) => BrowserHost.Load(name);
        public static void Write(string name, string text, bool made = false) => BrowserHost.Save(name, text);
#else
        static string PathOf(string name, bool made) {
            string home = made ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) : "";
            return home.Length > 0 ? Path.Combine(home, "Microcosm", name) : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name);
        }
        public static string Read(string name, bool made = false) => File.Exists(PathOf(name, made)) ? File.ReadAllText(PathOf(name, made)) : null;
        public static void Write(string name, string text, bool made = false) {
            string path = PathOf(name, made);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            // Moving it in place at the end leaves the old one alone when something goes wrong halfway.
            File.WriteAllText(path + ".new", text);
            File.Move(path + ".new", path, true);
        }
#endif
    }
}
