using System.Diagnostics;

using OpenCvSharp;

using Vision.Desktop.Localization;
using Vision.Desktop.Video;

namespace Vision.Desktop.Effects.Teleport.Styles;

public sealed class HoloBeamTeleportStyle : ITeleportStyle
{
    private const double Duration = 1.9;
    private const int SparkleCount = 420;
    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;

    private static readonly Scalar CyanTint = new(255, 210, 60);
    private static readonly Scalar GoldTint = new(110, 230, 255);

    private readonly Random _random = new();
    private readonly Stopwatch _clock = new();
    private readonly Mat _tintLayer = new(H, W, MatType.CV_8UC3, CyanTint);
    private readonly Mat _overlay = new(H, W, MatType.CV_8UC3);
    private readonly Sparkle[] _sparkles = new Sparkle[SparkleCount];
    private readonly Glow _glow = new();

    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public HoloBeamTeleportStyle()
    {
        for (int i = 0; i < SparkleCount; i++)
        {
            _sparkles[i] = new Sparkle(
                (float)_random.NextDouble(),
                (float)_random.NextDouble(),
                Next(0.8f, 2.0f),
                _random.NextDouble() < 0.7,
                _random.Next(1, 4));
        }
    }

    public string Id => "holobeam";
    public string Name => Loc.T("Style.HoloBeam");
    public string Glyph => "🛸";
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

        float p = frame.Progress;
        float glowStrength = MathF.Sin(p * MathF.PI) * 0.55f;
        if (glowStrength > 0.01f)
            Cv2.AddWeighted(person, 1f - glowStrength, _tintLayer, glowStrength, 0, person);

        float dissolve = Easing.Smooth((p - 0.2f) / 0.68f);
        if (dissolve > 0)
            Cv2.Multiply(weights, Scalar.All(1f - dissolve), weights);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float p = frame.Progress;
        float envelope = Easing.Smooth(p / 0.2f) * (1f - Easing.Smooth((p - 0.78f) / 0.22f));
        if (envelope <= 0.01f) return;

        float time = (float)_clock.Elapsed.TotalSeconds;
        _overlay.SetTo(Scalar.All(0));

        // Vertical transporter column bands
        int left = Math.Max(0, (int)(_bounds.CenterX - _bounds.Width * 0.5f - 24));
        int right = Math.Min(W - 1, (int)(_bounds.CenterX + _bounds.Width * 0.5f + 24));
        int top = Math.Max(0, (int)(_bounds.Top - 30));
        int bottom = Math.Min(H - 1, (int)(_bounds.Bottom + 20));
        int width = Math.Max(40, right - left);

        for (int i = 0; i < 6; i++)
        {
            float wave = 0.5f + 0.5f * MathF.Sin(time * 8f + i * 1.1f);
            int x = left + (int)((i + 0.5f) / 6f * width);
            var lineColor = new Scalar(CyanTint.Val0 * envelope * 0.45f * wave, CyanTint.Val1 * envelope * 0.45f * wave, CyanTint.Val2 * envelope * 0.45f * wave);
            Cv2.Line(_overlay, new Point(x, top), new Point(x, bottom), lineColor, 3, LineTypes.AntiAlias);
        }

        // Rising transporter sparkles
        foreach (var sp in _sparkles)
        {
            float yPhase = (sp.Ry - time * sp.Speed) % 1f;
            if (yPhase < 0) yPhase += 1f;
            float x = left + sp.Rx * width + MathF.Sin(time * 6f + sp.Ry * 10f) * 6f;
            float y = top + yPhase * Math.Max(40, bottom - top);
            float pulse = (0.4f + 0.6f * MathF.Sin(time * 14f + sp.Rx * 20f)) * envelope;
            if (pulse <= 0.05f) continue;

            var baseCol = sp.IsCyan ? CyanTint : GoldTint;
            var col = new Scalar(baseCol.Val0 * pulse, baseCol.Val1 * pulse, baseCol.Val2 * pulse);
            Cv2.Circle(_overlay, new Point((int)x, (int)y), sp.Radius, col, -1, LineTypes.AntiAlias);
        }

        Cv2.Add(output, _overlay, output);
        _glow.AddTo(output, _overlay, 16, times: 2);
    }

    private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    public void Dispose()
    {
        _tintLayer.Dispose();
        _overlay.Dispose();
        _glow.Dispose();
    }

    private readonly record struct Sparkle(float Rx, float Ry, float Speed, bool IsCyan, int Radius);
}
