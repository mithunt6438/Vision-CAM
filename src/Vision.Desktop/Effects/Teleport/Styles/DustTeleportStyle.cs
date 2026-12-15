using System.Diagnostics;

using OpenCvSharp;

using Vision.Desktop.Localization;
using Vision.Desktop.Video;

namespace Vision.Desktop.Effects.Teleport.Styles;

public sealed class DustTeleportStyle : ITeleportStyle
{
    private const double Duration = 2.0;
    private const int ParticleCount = 650;
    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;

    private static readonly Scalar EmberColor = new(35, 135, 255);
    private static readonly Scalar AshColor = new(95, 95, 105);

    private readonly Random _random = new();
    private readonly Stopwatch _clock = new();
    private readonly Mat _mask = new(H, W, MatType.CV_32FC1);
    private readonly Mat _overlay = new(H, W, MatType.CV_8UC3);
    private readonly Particle[] _particles = new Particle[ParticleCount];
    private readonly Glow _glow = new();

    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public DustTeleportStyle()
    {
        for (int i = 0; i < ParticleCount; i++)
        {
            _particles[i] = new Particle(
                (float)_random.NextDouble(),
                (float)_random.NextDouble(),
                Next(70f, 220f),
                Next(-60f, 25f),
                _random.Next(1, 4),
                _random.NextDouble() < 0.45);
        }
    }

    public string Id => "dust";
    public string Name => Loc.T("Style.Dust");
    public string Glyph => "💨";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing)
    {
        _needsMeasure = true;
        _clock.Restart();
    }

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            _bounds = PersonBounds.Measure(weights);
            _needsMeasure = false;
            _ready = true;
        }

        float sweep = Easing.Smooth(frame.Progress / 0.82f);
        if (sweep <= 0f) return;

        float xSpan = Math.Max(1f, _bounds.Width);
        float ySpan = Math.Max(1f, _bounds.Height);
        float right = _bounds.CenterX + _bounds.Width * 0.5f;
        float threshold = 1.15f * sweep;

        unsafe
        {
            var ptr = (float*)_mask.DataPointer;
            for (int y = 0; y < H; y++)
            {
                float ny = Math.Clamp((y - _bounds.Top) / ySpan, 0f, 1f);
                int rowOffset = y * W;
                for (int x = 0; x < W; x++)
                {
                    float nx = Math.Clamp((right - x) / xSpan, 0f, 1f);
                    float diag = 0.65f * nx + 0.35f * ny;
                    float alpha = Math.Clamp((diag - threshold + 0.15f) / 0.15f, 0f, 1f);
                    ptr[rowOffset + x] = alpha;
                }
            }
        }

        Cv2.Multiply(weights, _mask, weights);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float p = frame.Progress;
        float fadeOut = 1f - Easing.Smooth((p - 0.72f) / 0.28f);
        if (fadeOut <= 0.01f) return;

        _overlay.SetTo(Scalar.All(0));
        float sweep = Easing.Smooth(p / 0.82f);
        float left = _bounds.CenterX - _bounds.Width * 0.5f;

        foreach (var pt in _particles)
        {
            float diag = 0.65f * (1f - pt.Rx) + 0.35f * pt.Ry;
            float age = sweep * 1.15f - diag;
            if (age <= 0f) continue;

            float life = Math.Clamp(age / 0.65f, 0f, 1f);
            float x = left + pt.Rx * _bounds.Width + age * pt.SpeedX;
            float y = _bounds.Top + pt.Ry * _bounds.Height + age * pt.SpeedY;
            if (x < 0 || x >= W || y < 0 || y >= H) continue;

            float bright = (1f - life) * fadeOut;
            var baseCol = pt.IsEmber ? EmberColor : AshColor;
            var col = new Scalar(baseCol.Val0 * bright, baseCol.Val1 * bright, baseCol.Val2 * bright);
            Cv2.Circle(_overlay, new Point((int)x, (int)y), pt.Size, col, -1, LineTypes.AntiAlias);
        }

        Cv2.Add(output, _overlay, output);
        _glow.AddTo(output, _overlay, 12);
    }

    private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    public void Dispose()
    {
        _mask.Dispose();
        _overlay.Dispose();
        _glow.Dispose();
    }

    private readonly record struct Particle(float Rx, float Ry, float SpeedX, float SpeedY, int Size, bool IsEmber);
}
