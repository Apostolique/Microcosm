using System;

namespace GameProject {
    /// <summary>
    /// Picks how many pixels the pond is drawn with. When frames take too long it goes down a step, and it only stays there
    /// if that helped. A phone starts low and goes up for as long as that stays smooth. The captions and the settings always
    /// use the whole resolution.
    /// </summary>
    public sealed class Pace {
        /// <summary>The part of the resolution to draw with, from `Least` to 1.</summary>
        public float Scale { get; private set; } = 1f;

        const float Least = 0.4f, Slow = 1f / 47f, Smooth = 1f / 55f, Window = 1.5f;

        /// <summary>A phone has about as many pixels as a desktop screen, with a much smaller GPU behind them.</summary>
        public void Start(int width, int height, bool phone) {
            if (width == _width && height == _height) return;
            _width = width;
            _height = height;
            Scale = phone ? Math.Clamp(MathF.Sqrt(1.1e6f / ((float)width * height)), Least, 1f) : 1f;
            _most = 1f;
            _settled = _climbed = false;
            _before = 0f;
            Reset(3f);
        }
        public void Update(float seconds) {
            // A frame this long is a page in the background or something loading.
            if (_settled || seconds > 0.25f) return;
            _skip -= seconds;
            if (_skip > 0f) return;
            _sum += seconds;
            _frames++;
            if (_sum < Window) return;

            float frame = _sum / _frames;
            if (_climbed) {
                _climbed = false;
                if (frame > Smooth) Scale = _most = _last;
                Reset(0.5f);
                return;
            }
            if (_before > 0f && frame > _before * 0.93f) {
                // Frames wait for the screen, so one step can be too small to make a difference.
                if (_tries < 2 && Scale > Least) {
                    _tries++;
                    Scale = _most = MathF.Max(Scale * 0.8f, Least);
                    Reset(0.5f);
                    return;
                }
                // Fewer pixels didn't make it faster, so something else holds it back.
                Scale = _last;
                _settled = true;
            } else if (frame > Slow && Scale > Least) {
                _slow++;
                if (_slow == 2) {
                    _last = Scale;
                    _before = frame;
                    _tries = 0;
                    // The time goes with the area, though never all of it.
                    Scale = MathF.Max(Scale * Math.Clamp(MathF.Sqrt(Slow / frame), 0.6f, 0.85f), Least);
                    _most = Scale;
                    Reset(0.5f);
                    return;
                }
            } else {
                _slow = 0;
                _smooth = frame < Smooth && Scale < _most ? _smooth + 1 : 0;
                if (_smooth == 2) {
                    _last = Scale;
                    _climbed = true;
                    Scale = MathF.Min(Scale * 1.2f, _most);
                    _before = 0f;
                    Reset(0.5f);
                    return;
                }
            }
            _before = 0f;
            _sum = 0f;
            _frames = 0;
        }
        void Reset(float skip) {
            _skip = skip;
            _sum = 0f;
            _frames = _slow = _smooth = 0;
        }

        int _width, _height, _frames, _slow, _smooth, _tries;
        float _sum, _skip, _before, _last = 1f, _most = 1f;
        bool _settled, _climbed;
    }
}
