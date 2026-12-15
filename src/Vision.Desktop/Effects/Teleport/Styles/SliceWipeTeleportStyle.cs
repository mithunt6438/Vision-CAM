using OpenCvSharp;

using Vision.Desktop.Localization;
using Vision.Desktop.Video;

namespace Vision.Desktop.Effects.Teleport.Styles;

public enum WipeMode
{
    LaserScan,
    PrismSplit,
    CurtainDrop,
    ApertureIris,
    VenetianBlinds,
    ComicHalftone,
}

public sealed class SliceWipeTeleportStyle(
    string id,
    string nameKey,
    string glyph,
    WipeMode mode,
    Scalar edgeColor) : ITeleportStyle
{
    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;

    private readonly Glow _glow = new();

    private Mat? _mask;
    private Mat? _overlay;
    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public string Id => id;
    public string Name => Loc.T(nameKey);
    public string Glyph => glyph;
    public double DurationSeconds => 1.15;

    public void Begin(bool appearing) => _needsMeasure = true;

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        EnsureBuffers();
        if (_needsMeasure)
        {
            _bounds = PersonBounds.Measure(weights);
            _needsMeasure = false;
            _ready = true;
        }

        float p = Easing.Smooth(frame.Progress);
        _mask!.SetTo(Scalar.All(1.0));

        switch (mode)
        {
            case WipeMode.LaserScan:
            {
                int cutY = Math.Clamp((int)(p * H), 0, H);
                if (cutY > 0)
                    using (var r = new Mat(_mask, new Rect(0, 0, W, cutY)))
                        r.SetTo(Scalar.All(0.0));
                break;
            }
            case WipeMode.PrismSplit:
            {
                int cutX = Math.Clamp((int)(p * (W + H * 0.45f)), 0, W + H);
                var poly = new[]
                {
                    new Point(0, 0),
                    new Point(cutX, 0),
                    new Point(cutX - (int)(H * 0.45f), H),
                    new Point(0, H),
                };
                Cv2.FillConvexPoly(_mask, poly, Scalar.All(0.0));
                break;
            }
            case WipeMode.CurtainDrop:
            {
                int gap = Math.Clamp((int)(p * (W * 0.5f + 10)), 0, W / 2);
                if (gap > 0)
                    using (var mid = new Mat(_mask, new Rect(W / 2 - gap, 0, gap * 2, H)))
                        mid.SetTo(Scalar.All(0.0));
                break;
            }
            case WipeMode.ApertureIris:
            {
                int maxR = (int)(Math.Max(_bounds.Width, _bounds.Bottom - _bounds.Top) * 0.85f + 40);
                int r = Math.Max(0, (int)((1f - p) * maxR));
                _mask.SetTo(Scalar.All(0.0));
                if (r > 1)
                    Cv2.Circle(_mask, new Point((int)_bounds.CenterX, (int)((_bounds.Top + _bounds.Bottom) * 0.5f)), r, Scalar.All(1.0), -1);
                break;
            }
            case WipeMode.VenetianBlinds:
            {
                const int slats = 12;
                int slatH = H / slats;
                int hiddenH = Math.Clamp((int)(p * slatH), 0, slatH);
                if (hiddenH > 0)
                {
                    for (int s = 0; s < slats; s++)
                    {
                        int y = s * slatH;
                        using var band = new Mat(_mask, new Rect(0, y, W, Math.Min(hiddenH, H - y)));
                        band.SetTo(Scalar.All(0.0));
                    }
                }
                break;
            }
            case WipeMode.ComicHalftone:
            {
                int cell = 36;
                int dotR = (int)(p * cell * 0.78f);
                if (dotR > 0)
                {
                    for (int y = cell / 2; y < H; y += cell)
                        for (int x = cell / 2; x < W; x += cell)
                            Cv2.Circle(_mask, new Point(x, y), dotR, Scalar.All(0.0), -1);
                }
                break;
            }
        }

        Cv2.Multiply(weights, _mask, weights);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready || _overlay is null) return;

        float p = Easing.Smooth(frame.Progress);
        float env = MathF.Sin(frame.Progress * MathF.PI);
        if (env <= 0.02f) return;

        _overlay.SetTo(Scalar.All(0));
        var col = new Scalar(edgeColor.Val0 * env, edgeColor.Val1 * env, edgeColor.Val2 * env);

        switch (mode)
        {
            case WipeMode.LaserScan:
            {
                int y = Math.Clamp((int)(p * H), 1, H - 2);
                Cv2.Line(_overlay, new Point(0, y), new Point(W - 1, y), col, 5, LineTypes.AntiAlias);
                break;
            }
            case WipeMode.PrismSplit:
            {
                int cutX = (int)(p * (W + H * 0.45f));
                Cv2.Line(_overlay, new Point(cutX, 0), new Point(cutX - (int)(H * 0.45f), H), col, 5, LineTypes.AntiAlias);
                Cv2.Line(_overlay, new Point(cutX - 10, 0), new Point(cutX - (int)(H * 0.45f) - 10, H), new Scalar(255 * env, 220 * env, 60 * env), 3, LineTypes.AntiAlias);
                break;
            }
            case WipeMode.CurtainDrop:
            {
                int gap = Math.Clamp((int)(p * (W * 0.5f + 10)), 0, W / 2);
                Cv2.Line(_overlay, new Point(W / 2 - gap, 0), new Point(W / 2 - gap, H), col, 4);
                Cv2.Line(_overlay, new Point(W / 2 + gap, 0), new Point(W / 2 + gap, H), col, 4);
                break;
            }
            case WipeMode.ApertureIris:
            {
                int maxR = (int)(Math.Max(_bounds.Width, _bounds.Bottom - _bounds.Top) * 0.85f + 40);
                int r = Math.Max(4, (int)((1f - p) * maxR));
                Cv2.Circle(_overlay, new Point((int)_bounds.CenterX, (int)((_bounds.Top + _bounds.Bottom) * 0.5f)), r, col, 5, LineTypes.AntiAlias);
                break;
            }
            case WipeMode.VenetianBlinds:
            {
                const int slats = 12;
                int slatH = H / slats;
                int yOff = Math.Clamp((int)(p * slatH), 0, slatH);
                for (int s = 0; s < slats; s++)
                {
                    int y = Math.Clamp(s * slatH + yOff, 0, H - 1);
                    Cv2.Line(_overlay, new Point(0, y), new Point(W - 1, y), col, 2);
                }
                break;
            }
            case WipeMode.ComicHalftone:
            {
                int cx = (int)_bounds.CenterX;
                int cy = (int)((_bounds.Top + _bounds.Bottom) * 0.5f);
                Cv2.Circle(_overlay, new Point(cx, cy), Math.Max(10, (int)(p * 260)), col, 4, LineTypes.AntiAlias);
                break;
            }
        }

        Cv2.Add(output, _overlay, output);
        _glow.AddTo(output, _overlay, 14, times: 1);
    }

    private void EnsureBuffers()
    {
        _mask ??= new Mat(H, W, MatType.CV_32FC1);
        _overlay ??= new Mat(H, W, MatType.CV_8UC3);
    }

    public void Dispose()
    {
        _mask?.Dispose();
        _overlay?.Dispose();
        _glow.Dispose();
    }
}
