using System.Diagnostics;

using OpenCvSharp;

using Vision.Desktop.Localization;
using Vision.Desktop.Video;

namespace Vision.Desktop.Effects.Teleport.Styles;

public enum WarpMode
{
    CrtOff,
    WaterRipple,
    HeatMirage,
    RubberStretch,
    HyperspaceSpin,
    SeismicShake,
    MirrorShatter,
    GhostEcho,
}

public sealed class DistortionWarpTeleportStyle(
    string id,
    string nameKey,
    string glyph,
    WarpMode mode) : ITeleportStyle
{
    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;

    private readonly Random _random = new();
    private readonly Stopwatch _clock = new();
    private readonly Glow _glow = new();

    private Mat? _workPerson;
    private Mat? _workWeights;
    private Mat? _mapX;
    private Mat? _mapY;
    private Mat? _overlay;
    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public string Id => id;
    public string Name => Loc.T(nameKey);
    public string Glyph => glyph;
    public double DurationSeconds => mode == WarpMode.CrtOff ? 0.95 : 1.35;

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
            case WarpMode.CrtOff:
            {
                float sx = p < 0.45f ? 1f : Math.Max(0.01f, 1f - (p - 0.45f) / 0.5f);
                float sy = p < 0.45f ? Math.Max(0.015f, 1f - (p / 0.45f) * 0.985f) : 0.015f;
                ScaleAround(person, weights, cx, cy, sx, sy);
                break;
            }
            case WarpMode.WaterRipple:
            case WarpMode.HeatMirage:
            {
                float amp = MathF.Sin(p * MathF.PI) * (mode == WarpMode.WaterRipple ? 24f : 16f);
                float freq = mode == WarpMode.WaterRipple ? 0.045f : 0.08f;
                float phase = (float)_clock.Elapsed.TotalSeconds * 11f;
                unsafe
                {
                    float* px = (float*)_mapX!.DataPointer;
                    float* py = (float*)_mapY!.DataPointer;
                    for (int y = 0; y < H; y++)
                    {
                        float dx = amp * MathF.Sin(y * freq + phase);
                        float dy = mode == WarpMode.WaterRipple ? amp * 0.35f * MathF.Cos(y * 0.03f + phase) : -p * 20f;
                        int row = y * W;
                        for (int x = 0; x < W; x++)
                        {
                            px[row + x] = x + dx;
                            py[row + x] = y + dy;
                        }
                    }
                }
                Cv2.Remap(person, _workPerson!, _mapX, _mapY, InterpolationFlags.Linear, BorderTypes.Constant);
                Cv2.Remap(weights, _workWeights!, _mapX, _mapY, InterpolationFlags.Linear, BorderTypes.Constant);
                _workPerson!.CopyTo(person);
                _workWeights!.CopyTo(weights);
                break;
            }
            case WarpMode.RubberStretch:
            {
                float sy = 1f + MathF.Sin(p * MathF.PI) * 1.4f;
                float sx = Math.Max(0.04f, 1f - (p * p * p) * 0.96f);
                ScaleAround(person, weights, cx, cy - p * 180f, sx, sy);
                break;
            }
            case WarpMode.HyperspaceSpin:
            {
                float angle = (p * p * p) * 540f;
                float scale = Math.Max(0.02f, 1f - p * 0.98f);
                using var m = Cv2.GetRotationMatrix2D(new Point2f(cx, cy), angle, scale);
                Cv2.WarpAffine(person, _workPerson!, m, person.Size(), InterpolationFlags.Linear, BorderTypes.Constant);
                Cv2.WarpAffine(weights, _workWeights!, m, weights.Size(), InterpolationFlags.Linear, BorderTypes.Constant);
                _workPerson!.CopyTo(person);
                _workWeights!.CopyTo(weights);
                break;
            }
            case WarpMode.SeismicShake:
            {
                float amp = MathF.Sin(p * MathF.PI) * 32f;
                float ox = _random.Next(-(int)amp - 1, (int)amp + 2);
                float oy = _random.Next(-(int)(amp * 0.5f) - 1, (int)(amp * 0.5f) + 2);
                using var m = BuildAffine(1, 0, ox, 0, 1, oy);
                Cv2.WarpAffine(person, _workPerson!, m, person.Size(), InterpolationFlags.Linear, BorderTypes.Constant);
                Cv2.WarpAffine(weights, _workWeights!, m, weights.Size(), InterpolationFlags.Linear, BorderTypes.Constant);
                _workPerson!.CopyTo(person);
                _workWeights!.CopyTo(weights);
                break;
            }
            case WarpMode.MirrorShatter:
            {
                if (p > 0.25f)
                {
                    float split = (p - 0.25f) / 0.75f;
                    int shift = (int)(split * 95f);
                    for (int s = 0; s < 10; s++)
                    {
                        int y = s * (H / 10);
                        int h = Math.Min(H / 10, H - y);
                        int dir = s % 2 == 0 ? shift : -shift;
                        ShiftBand(person, _workPerson!, y, h, dir);
                        ShiftBand(weights, _workWeights!, y, h, dir);
                    }
                    _workPerson!.CopyTo(person);
                    _workWeights!.CopyTo(weights);
                }
                break;
            }
            case WarpMode.GhostEcho:
            {
                int spread = (int)(MathF.Sin(p * MathF.PI) * 70f);
                if (spread > 2)
                {
                    using var mL = BuildAffine(1, 0, -spread, 0, 1, 0);
                    using var mR = BuildAffine(1, 0, spread, 0, 1, 0);
                    Cv2.WarpAffine(person, _workPerson!, mL, person.Size(), InterpolationFlags.Linear, BorderTypes.Constant);
                    Cv2.AddWeighted(person, 0.55, _workPerson!, 0.45, 0, person);
                    Cv2.WarpAffine(weights, _workWeights!, mR, weights.Size(), InterpolationFlags.Linear, BorderTypes.Constant);
                    Cv2.AddWeighted(weights, 0.65, _workWeights!, 0.35, 0, weights);
                }
                break;
            }
        }

        float fadeStart = mode == WarpMode.CrtOff ? 0.75f : 0.45f;
        float fade = Easing.Smooth((p - fadeStart) / (1f - fadeStart));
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
            case WarpMode.CrtOff:
            {
                float lineW = Math.Max(4f, (1f - Math.Max(0f, (p - 0.45f) / 0.55f)) * W);
                Cv2.Line(_overlay, new Point((int)(cx - lineW * 0.5f), (int)cy), new Point((int)(cx + lineW * 0.5f), (int)cy), Scalar.All(255 * env), 4);
                Cv2.Circle(_overlay, new Point((int)cx, (int)cy), (int)(10 * env) + 2, Scalar.All(255), -1);
                break;
            }
            case WarpMode.MirrorShatter:
            {
                for (int i = 0; i < 18; i++)
                {
                    float a = i * 0.35f + p * 0.8f;
                    int x1 = (int)(cx + MathF.Cos(a) * p * 180f);
                    int y1 = (int)(cy + MathF.Sin(a) * p * 180f);
                    var pts = new[] { new Point(x1, y1), new Point(x1 + 26, y1 - 14), new Point(x1 + 10, y1 + 22) };
                    Cv2.FillConvexPoly(_overlay, pts, new Scalar(255 * env, 245 * env, 230 * env));
                }
                break;
            }
            case WarpMode.HyperspaceSpin:
            {
                for (int i = 0; i < 36; i++)
                {
                    float a = i * (MathF.PI * 2f / 36f);
                    float r1 = 40f + p * 80f;
                    float r2 = r1 + 140f * env;
                    Cv2.Line(_overlay,
                        new Point((int)(cx + MathF.Cos(a) * r1), (int)(cy + MathF.Sin(a) * r1)),
                        new Point((int)(cx + MathF.Cos(a) * r2), (int)(cy + MathF.Sin(a) * r2)),
                        new Scalar(255 * env, 220 * env, 160 * env), 2, LineTypes.AntiAlias);
                }
                break;
            }
            case WarpMode.WaterRipple:
            {
                int r = (int)(40 + p * 260);
                Cv2.Circle(_overlay, new Point((int)cx, (int)cy), r, new Scalar(255 * env, 210 * env, 120 * env), 3, LineTypes.AntiAlias);
                break;
            }
        }

        Cv2.Add(output, _overlay, output);
        _glow.AddTo(output, _overlay, 12, times: 1);
    }

    private void ScaleAround(Mat person, Mat weights, float cx, float cy, float sx, float sy)
    {
        using var m = BuildAffine(sx, 0, cx * (1.0 - sx), 0, sy, cy * (1.0 - sy));
        Cv2.WarpAffine(person, _workPerson!, m, person.Size(), InterpolationFlags.Linear, BorderTypes.Constant);
        Cv2.WarpAffine(weights, _workWeights!, m, weights.Size(), InterpolationFlags.Linear, BorderTypes.Constant);
        _workPerson!.CopyTo(person);
        _workWeights!.CopyTo(weights);
    }

    internal static Mat BuildAffine(double m00, double m01, double m02, double m10, double m11, double m12)
    {
        var m = new Mat(2, 3, MatType.CV_64FC1);
        m.Set(0, 0, m00); m.Set(0, 1, m01); m.Set(0, 2, m02);
        m.Set(1, 0, m10); m.Set(1, 1, m11); m.Set(1, 2, m12);
        return m;
    }

    private static void ShiftBand(Mat src, Mat dst, int y, int h, int dx)
    {
        using var sRow = new Mat(src, new Rect(0, y, W, h));
        using var dRow = new Mat(dst, new Rect(0, y, W, h));
        dRow.SetTo(Scalar.All(0));
        int abs = Math.Abs(dx);
        if (abs >= W) return;

        int copyW = W - abs;
        using var s = new Mat(sRow, new Rect(dx < 0 ? abs : 0, 0, copyW, h));
        using var d = new Mat(dRow, new Rect(dx > 0 ? abs : 0, 0, copyW, h));
        s.CopyTo(d);
    }

    private void EnsureBuffers()
    {
        _workPerson ??= new Mat(H, W, MatType.CV_8UC3);
        _workWeights ??= new Mat(H, W, MatType.CV_32FC1);
        _mapX ??= new Mat(H, W, MatType.CV_32FC1);
        _mapY ??= new Mat(H, W, MatType.CV_32FC1);
        _overlay ??= new Mat(H, W, MatType.CV_8UC3);
    }

    public void Dispose()
    {
        _workPerson?.Dispose();
        _workWeights?.Dispose();
        _mapX?.Dispose();
        _mapY?.Dispose();
        _overlay?.Dispose();
        _glow.Dispose();
    }
}
