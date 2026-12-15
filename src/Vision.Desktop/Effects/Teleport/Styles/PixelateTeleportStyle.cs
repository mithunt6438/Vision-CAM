using OpenCvSharp;

using Vision.Desktop.Localization;
using Vision.Desktop.Video;

namespace Vision.Desktop.Effects.Teleport.Styles;

public sealed class PixelateTeleportStyle : ITeleportStyle
{
    private const double Duration = 1.4;
    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int VoxelCount = 120;

    private static readonly Scalar NeonCyan = new(255, 220, 40);

    private readonly Random _random = new();
    private readonly Mat _tiny = new();
    private readonly Mat _pixelated = new();
    private readonly Mat _overlay = new(H, W, MatType.CV_8UC3);
    private readonly Voxel[] _voxels = new Voxel[VoxelCount];
    private readonly Glow _glow = new();

    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public PixelateTeleportStyle()
    {
        for (int i = 0; i < VoxelCount; i++)
        {
            _voxels[i] = new Voxel(
                (float)_random.NextDouble(),
                (float)_random.NextDouble(),
                (float)(_random.NextDouble() * 2 - 1) * 180f,
                (float)(_random.NextDouble() * 2 - 1) * 140f,
                _random.Next(8, 22));
        }
    }

    public string Id => "pixelate";
    public string Name => Loc.T("Style.Pixelate");
    public string Glyph => "👾";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing)
    {
        _needsMeasure = true;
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
        int blockSize = Math.Clamp((int)(2 + Easing.Smooth(p / 0.7f) * 54), 2, 64);

        int smallW = Math.Max(1, W / blockSize);
        int smallH = Math.Max(1, H / blockSize);

        Cv2.Resize(person, _tiny, new Size(smallW, smallH), 0, 0, InterpolationFlags.Area);
        Cv2.Resize(_tiny, _pixelated, new Size(W, H), 0, 0, InterpolationFlags.Nearest);
        _pixelated.CopyTo(person);

        Cv2.Resize(weights, _tiny, new Size(smallW, smallH), 0, 0, InterpolationFlags.Area);
        Cv2.Resize(_tiny, _pixelated, new Size(W, H), 0, 0, InterpolationFlags.Nearest);
        _pixelated.CopyTo(weights);

        float fade = Easing.Smooth((p - 0.55f) / 0.45f);
        if (fade > 0)
            Cv2.Multiply(weights, Scalar.All(1f - fade), weights);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float p = frame.Progress;
        float burst = Easing.Smooth((p - 0.25f) / 0.55f);
        float alpha = (1f - Easing.Smooth((p - 0.65f) / 0.35f)) * Easing.Smooth(p / 0.2f);
        if (alpha <= 0.01f) return;

        _overlay.SetTo(Scalar.All(0));
        var col = new Scalar(NeonCyan.Val0 * alpha, NeonCyan.Val1 * alpha, NeonCyan.Val2 * alpha);
        float left = _bounds.CenterX - _bounds.Width * 0.5f;

        foreach (var v in _voxels)
        {
            int x = (int)(left + v.Rx * _bounds.Width + burst * v.Vx);
            int y = (int)(_bounds.Top + v.Ry * _bounds.Height + burst * v.Vy);
            int size = Math.Max(2, (int)(v.Size * (1f - 0.5f * burst)));
            if (x < 0 || y < 0 || x + size >= W || y + size >= H) continue;
            Cv2.Rectangle(_overlay, new Rect(x, y, size, size), col, 2);
        }

        Cv2.Add(output, _overlay, output);
        _glow.AddTo(output, _overlay, 12);
    }

    public void Dispose()
    {
        _tiny.Dispose();
        _pixelated.Dispose();
        _overlay.Dispose();
        _glow.Dispose();
    }

    private readonly record struct Voxel(float Rx, float Ry, float Vx, float Vy, int Size);
}
