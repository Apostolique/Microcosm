using System;
#if !BROWSER
using System.Threading;
using Microsoft.Xna.Framework.Audio;
#endif

namespace GameProject.Audio {
    /// <summary>
    /// Plays a soundscape. On the desktop it has its own thread, so a slow frame can't make it stutter. The browser only has one
    /// thread, so it keeps a little sound ahead on every frame.
    /// </summary>
    public sealed class Speaker(Soundscape sound) : IDisposable {
#if BROWSER
        const float Ahead = 0.32f;
        /// <summary>The first seconds of a page are the busiest, so it keeps more then.</summary>
        const float AheadAtFirst = 0.7f, First = 8f;
        /// <summary>Making all of it at once would hold up the frame.</summary>
        const int MostPieces = 5;

        public void Update() {
            if (sound.Volume <= 0f && _quiet > 1f) return;
            float queued = (float)BrowserHost.SoundQueued();
            // Not allowed to play before the first touch.
            if (queued < 0f) return;
            float ahead = _played < First ? AheadAtFirst : Ahead;
            for (int i = 0; i < MostPieces && queued < ahead; i++) {
                Render(sound, _mix, _bytes);
                BrowserHost.SoundPlay(_bytes, Soundscape.Rate);
                float seconds = _mix.Length / 2f / Soundscape.Rate;
                queued += seconds;
                _played += seconds;
                // Long enough for the volume to fade out before it stops.
                _quiet = sound.Volume <= 0f ? _quiet + seconds : 0f;
            }
        }
        public void Dispose() { }

        float _quiet = 2f, _played;
#else
        const int Ahead = 6;

        public void Update() {
            if (_started || sound.Volume <= 0f) return;
            _started = true;
            try {
                _output = new DynamicSoundEffectInstance(Soundscape.Rate, AudioChannels.Stereo);
                _output.Play();
            } catch (Exception) {
                // No sound card.
                return;
            }
            _running = true;
            _thread = new Thread(Loop) { IsBackground = true, Name = "Sound" };
            _thread.Start();
        }
        void Loop() {
            while (_running) {
                while (_output.PendingBufferCount < Ahead) {
                    Render(sound, _mix, _bytes);
                    _output.SubmitBuffer(_bytes);
                }
                Thread.Sleep(4);
            }
        }
        public void Dispose() {
            _running = false;
            _thread?.Join();
            _output?.Dispose();
        }

        DynamicSoundEffectInstance _output;
        Thread _thread;
        volatile bool _running;
        bool _started;
#endif
        /// <summary>Fills a buffer with 16 bit samples.</summary>
        public static void Render(Soundscape sound, float[] mix, byte[] bytes) {
            sound.Fill(mix);
            for (int i = 0; i < mix.Length; i++) {
                short s = (short)(mix[i] * short.MaxValue);
                bytes[i * 2] = (byte)s;
                bytes[i * 2 + 1] = (byte)(s >> 8);
            }
        }

        readonly float[] _mix = new float[1024];
        readonly byte[] _bytes = new byte[2048];
    }
}
