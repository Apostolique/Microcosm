using System.Text.Json.Serialization;

namespace GameProject {
    public class Settings {
        public int X { get; set; } = 160;
        public int Y { get; set; } = 90;
        public int Width { get; set; } = 1600;
        public int Height { get; set; } = 900;
        public bool IsFixedTimeStep { get; set; } = false;
        public bool IsVSync { get; set; } = true;
        public bool IsFullscreen { get; set; } = false;
        public bool IsBorderless { get; set; } = false;
        /// <summary>From 0 to 1. A web page that starts making noise on its own is annoying, so it's off there.</summary>
#if BROWSER
        public float Volume { get; set; } = 0f;
#else
        public float Volume { get; set; } = 0.6f;
#endif
        public Sample Sample { get; set; } = Sample.Pond;
        public bool AutoTour { get; set; } = true;
        public bool Captions { get; set; } = true;
        public bool Eyepiece { get; set; } = false;
    }

    [JsonSourceGenerationOptions(
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        WriteIndented = true)]
    [JsonSerializable(typeof(Settings))]
    internal partial class SettingsContext : JsonSerializerContext { }
}
