using System.Diagnostics;

using OpenCvSharp;

using Vision.Desktop.Localization;
using Vision.Desktop.Video;

namespace Vision.Desktop.Effects.Teleport.Styles;

public enum StrikeMode
{
    KatanaSlash,
    MeteorImpact,
    CycloneTornado,
    MidasGold,
}

public sealed class ElementalStrikeTeleportStyle(
    string id,
    string nameKey,
    string glyph,
    StrikeMode mode) : ITeleportStyle
{
    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;

    private readonly Stopwatch _clock = new();
    private readonly Glow _glow = new();

    private Mat? _tintLayer;
    private Mat? _overlay;
    private Mat? _shifted;
    private Mat? _shiftedW;
    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public string Id => id;
    public string Name => Loc.T(nameKey);
    public string Glyph => glyph;
    public double DurationSeconds => 1.25;

    public void Begin(bool appearing)
    {
        _needsMeasure = true;
        _clock.Restart();
    }

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        EnsureBuffers();
        if (_needsMeasure)
        {
            _bounds = PersonBounds.Measure(weights);
            _needsMeasure = false;
            _ready = true;
        }

        float p = frame.Progress;
        float cx = _bounds.CenterX;
        float cy = (_bounds.Top + _bounds.Bottom) * 0.5f;

        switch (mode)
        {
            case StrikeMode.KatanaSlash when p > 0.35f:
            {
                float split = (p - 0.35f) / 0.65f;
                int dx = (int)(split * 75f);
                int dy = -(int)(split * 28f);
                using var m = DistortionWarpTeleportStyle.BuildAffine(1, 0, dx, 0, 1, dy);
                Cv2.WarpAffine(person, _shifted!, m, person.Size(), InterpolationFlags.Linear, BorderTypes.Constant);
                Cv2.WarpAffine(weights, _shiftedW!, m, weights.Size(), InterpolationFlags.Linear, BorderTypes.Constant);
                using var topHalf = new Mat(_shifted!, new Rect(0, 0, W, H / 2));
                using var dstTop = new Mat(person, new Rect(0, 0, W, H / 2));
                topHalf.CopyTo(dstTop);
                using var wHalf = new Mat(_shiftedW!, new Rect(0, 0, W, H / 2));
                using var dstWTop = new Mat(weights, new Rect(0, 0, W, H / 2));
                wHalf.CopyTo(dstWTop);
                break;
            }
            case StrikeMode.CycloneTornado:
            {
                float spin = (p * p * p) * 720f;
                float scale = Math.Max(0.04f, 1f - p * 0.92f);
                using var m = Cv2.GetRotationMatrix2D(new Point2f(cx, cy - p * 120f), spin, scale);
                Cv2.WarpAffine(person, _shifted!, m, person.Size(), InterpolationFlags.Linear, BorderTypes.Constant);
                Cv2.WarpAffine(weights, _shiftedW!, m, weights.Size(), InterpolationFlags.Linear, BorderTypes.Constant);
                _shifted!.CopyTo(person);
                _shiftedW!.CopyTo(weights);
                break;
            }
            case StrikeMode.MidasGold:
            case StrikeMode.MeteorImpact:
            {
                float tint = MathF.Sin(p * MathF.PI) * 0.72f;
                Cv2.AddWeighted(person, 1f - tint, _tintLayer!, tint, 0, person);
                break;
            }
        }

        float fade = Easing.Smooth((p - 0.45f) / 0.5f);
        if (fade > 0)
            Cv2.Multiply(weights, Scalar.All(1f - fade), weights);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready || _overlay is null) return;

        float p = frame.Progress;
        float env = MathF.Sin(p * MathF.PI);
        if (env <= 0.02f) return;

        _overlay.SetTo(Scalar.All(0));
        float cx = _bounds.CenterX;
        float cy = (_bounds.Top + _bounds.Bottom) * 0.5f;

        switch (mode)
        {
            case StrikeMode.KatanaSlash:
            {
                float slash = Math.Clamp(p / 0.35f, 0f, 1f);
                int x1 = Math.Max(0, (int)(cx - 320));
                int y1 = Math.Min(H - 1, (int)(cy + 140));
                int x2 = Math.Min(W - 1, (int)(x1 + slash * 640));
                int y2 = Math.Max(0, (int)(y1 - slash * 280));
                Cv2.Line(_overlay, new Point(x1, y1), new Point(x2, y2), new Scalar(255, 240, 140), 7, LineTypes.AntiAlias);
                Cv2.Line(_overlay, new Point(x1, y1), new Point(x2, y2), Scalar.All(255), 3, LineTypes.AntiAlias);
                break;
            }
            case StrikeMode.MeteorImpact:
            {
                float drop = Math.Clamp(p / 0.5f, 0f, 1f);
                int mx = (int)(cx + (1f - drop) * 260f);
                int my = (int)(cy * drop);
                if (drop < 1f)
                {
                    Cv2.Line(_overlay, new Point(mx + 140, my - 180), new Point(mx, my), new Scalar(50, 160, 255), 14, LineTypes.AntiAlias);
                    Cv2.Circle(_overlay, new Point(mx, my), 24, new Scalar(150, 240, 255), -1, LineTypes.AntiAlias);
                }
                else
                {
                    float boom = (p - 0.5f) / 0.5f;
                    Cv2.Circle(_overlay, new Point((int)cx, (int)cy), (int)(40 + boom * 360), new Scalar(40 * (1f - boom), 165 * (1f - boom), 255 * (1f - boom)), 10, LineTypes.AntiAlias);
                }
                break;
            }
            case StrikeMode.CycloneTornado:
            {
                for (int i = 0; i < 8; i++)
                {
                    int y = (int)(_bounds.Top + i * ((_bounds.Bottom - _bounds.Top) / 8f));
                    int w = Math.Max(24, (int)(_bounds.Width * (0.3f + (7 - i) * 0.1f)));
                    Cv2.Ellipse(_overlay, new Point((int)cx, y), new Size(w, 16), 0, 0, 240, new Scalar(235 * env, 235 * env, 235 * env), 3, LineTypes.AntiAlias);
                }
                break;
            }
            case StrikeMode.MidasGold:
            {
                var gold = new Scalar(60 * env, 215 * env, 255 * env);
                Cv2.Circle(_overlay, new Point((int)cx, (int)cy), (int)(80 + p * 180), gold, 4, LineTypes.AntiAlias);
                break;
            }
        }

        Cv2.Add(output, _overlay, output);
        _glow.AddTo(output, _overlay, 16, times: 2);
    }

    private void EnsureBuffers()
    {
        _overlay ??= new Mat(H, W, MatType.CV_8UC3);
        _shifted ??= new Mat(H, W, MatType.CV_8UC3);
        _shiftedW ??= new Mat(H, W, MatType.CV_32FC1);
        _tintLayer ??= new Mat(H, W, MatType.CV_8UC3,
            mode == StrikeMode.MidasGold ? new Scalar(40, 200, 255) : new Scalar(30, 120, 255));
    }

    public void Dispose()
    {
        _tintLayer?.Dispose();
        _overlay?.Dispose();
        _shifted?.Dispose();
        _shiftedW?.Dispose();
        _glow.Dispose();
    }
}
