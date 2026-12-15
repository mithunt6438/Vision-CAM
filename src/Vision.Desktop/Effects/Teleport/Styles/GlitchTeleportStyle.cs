using System.Diagnostics;

using OpenCvSharp;

using Vision.Desktop.Localization;
using Vision.Desktop.Video;

namespace Vision.Desktop.Effects.Teleport.Styles;

public sealed class GlitchTeleportStyle : ITeleportStyle
{
    private const double Duration = 1.1;
    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int SliceCount = 16;

    private readonly Random _random = new();
    private readonly Stopwatch _clock = new();
    private readonly Mat _shifted = new(H, W, MatType.CV_8UC3);
    private readonly Mat _overlay = new(H, W, MatType.CV_8UC3);
    private readonly Mat[] _shiftedChannels = [new(H, W, MatType.CV_8UC1), new(H, W, MatType.CV_8UC1), new(H, W, MatType.CV_8UC1)];
    private readonly Glow _glow = new();

    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public string Id => "glitch";
    public string Name => Loc.T("Style.Glitch");
    public string Glyph => "📺";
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
        float intensity = MathF.Sin(p * MathF.PI);
        int chromaShift = (int)(intensity * 26);

        if (chromaShift > 1)
        {
            Cv2.Split(person, out var channels);
            try
            {
                ShiftHorizontal(channels[0], _shiftedChannels[0], -chromaShift);
                channels[1].CopyTo(_shiftedChannels[1]);
                ShiftHorizontal(channels[2], _shiftedChannels[2], chromaShift);
                Cv2.Merge(_shiftedChannels, _shifted);
                _shifted.CopyTo(person);
            }
            finally
            {
                foreach (var ch in channels) ch.Dispose();
            }
        }

        int slices = (int)(2 + intensity * SliceCount);
        int minY = Math.Max(0, (int)(_bounds.Top - 20));
        int maxY = Math.Min(H - 8, (int)(_bounds.Bottom + 20));
        if (maxY <= minY) maxY = minY + 1;

        for (int i = 0; i < slices; i++)
        {
            int y = _random.Next(minY, maxY);
            int h = _random.Next(4, 24);
            if (y + h > H) h = H - y;
            int dx = _random.Next(-(int)(8 + intensity * 60), (int)(8 + intensity * 60));
            if (dx == 0) continue;

            using var srcRow = new Mat(person, new Rect(0, y, W, h));
            using var dstRow = new Mat(_shifted, new Rect(0, y, W, h));
            ShiftHorizontal(srcRow, dstRow, dx);
            dstRow.CopyTo(srcRow);
        }

        float fade = Easing.Smooth((p - 0.55f) / 0.45f);
        if (fade > 0)
            Cv2.Multiply(weights, Scalar.All(1f - fade), weights);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float p = frame.Progress;
        float intensity = MathF.Sin(p * MathF.PI);
        if (intensity <= 0.02f) return;

        _overlay.SetTo(Scalar.All(0));
        int bars = (int)(4 + intensity * 12);
        int minY = Math.Max(0, (int)(_bounds.Top - 20));
        int maxY = Math.Min(H - 6, (int)(_bounds.Bottom + 20));
        if (maxY <= minY) maxY = minY + 1;
        float left = _bounds.CenterX - _bounds.Width * 0.5f;
        float right = _bounds.CenterX + _bounds.Width * 0.5f;

        for (int i = 0; i < bars; i++)
        {
            int y = _random.Next(minY, maxY);
            int h = _random.Next(2, 10);
            int x1 = Math.Max(0, (int)(left - 50 + _random.Next(-40, 40)));
            int x2 = Math.Min(W, (int)(right + 50 + _random.Next(-40, 40)));
            if (x2 <= x1) continue;

            var color = (i % 2 == 0)
                ? new Scalar(255 * intensity, 230 * intensity, 40 * intensity)
                : new Scalar(220 * intensity, 40 * intensity, 255 * intensity);
            Cv2.Rectangle(_overlay, new Rect(x1, y, x2 - x1, Math.Min(h, H - y)), color, -1);
        }

        Cv2.Add(output, _overlay, output);
        _glow.AddTo(output, _overlay, 14);
    }

    private static void ShiftHorizontal(Mat src, Mat dst, int dx)
    {
        dst.Create(src.Size(), src.Type());
        dst.SetTo(Scalar.All(0));
        if (Math.Abs(dx) >= src.Cols) return;
        int w = src.Cols - Math.Abs(dx);
        var srcRect = dx >= 0 ? new Rect(0, 0, w, src.Rows) : new Rect(-dx, 0, w, src.Rows);
        var dstRect = dx >= 0 ? new Rect(dx, 0, w, src.Rows) : new Rect(0, 0, w, src.Rows);
        using var s = new Mat(src, srcRect);
        using var d = new Mat(dst, dstRect);
        s.CopyTo(d);
    }

    public void Dispose()
    {
        _shifted.Dispose();
        _overlay.Dispose();
        foreach (var ch in _shiftedChannels) ch.Dispose();
        _glow.Dispose();
    }
}
