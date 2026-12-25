#if !BROWSER
using System;
using System.IO;
#endif
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace GameProject {
    /// <summary>Keeps json next to the game, or in the browser's storage.</summary>
    public static class Store {
        /// <summary>Gives the defaults when there's nothing saved, or when it can't be read.</summary>
        public static T Load<T>(string name, JsonTypeInfo<T> info) where T : new() {
            try {
                string text = Read(name);
                return string.IsNullOrEmpty(text) ? new T() : JsonSerializer.Deserialize(text, info) ?? new T();
            } catch (JsonException) {
                return new T();
            }
        }
        public static void Save<T>(string name, T value, JsonTypeInfo<T> info) => Write(name, JsonSerializer.Serialize(value, info));

#if BROWSER
        static string Read(string name) => BrowserHost.Load(name);
        static void Write(string name, string text) => BrowserHost.Save(name, text);
#else
        static string PathOf(string name) => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name);
        static string Read(string name) => File.Exists(PathOf(name)) ? File.ReadAllText(PathOf(name)) : null;
        static void Write(string name, string text) => File.WriteAllText(PathOf(name), text);
#endif
    }
}
