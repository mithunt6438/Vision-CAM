using System.Diagnostics;

using OpenCvSharp;

using Vision.Desktop.Localization;
using Vision.Desktop.Video;

namespace Vision.Desktop.Effects.Teleport.Styles;

public enum HudMode
{
    RadarSweep,
    DnaHelix,
    WireframeMesh,
    ThermalCloak,
    XRayPhase,
    CadBlueprint,
    NightOps,
}

public sealed class HoloHudTeleportStyle(
    string id,
    string nameKey,
    string glyph,
    HudMode mode) : ITeleportStyle
{
    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;

    private readonly Stopwatch _clock = new();
    private readonly Glow _glow = new();

    private Mat? _gray;
    private Mat? _edges;
    private Mat? _styled;
    private Mat? _overlay;
    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public string Id => id;
    public string Name => Loc.T(nameKey);
    public string Glyph => glyph;
    public double DurationSeconds => 1.5;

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
        float blend = MathF.Sin(p * MathF.PI);

        switch (mode)
        {
            case HudMode.WireframeMesh:
            case HudMode.CadBlueprint:
            {
                Cv2.CvtColor(person, _gray!, ColorConversionCodes.BGR2GRAY);
                Cv2.Canny(_gray!, _edges!, 60, 150);
                _styled!.SetTo(mode == HudMode.CadBlueprint ? new Scalar(150, 55, 10) : new Scalar(20, 18, 12));
                _styled.SetTo(mode == HudMode.CadBlueprint ? new Scalar(255, 220, 170) : new Scalar(255, 235, 60), _edges);
                Cv2.AddWeighted(person, 1f - blend * 0.9f, _styled, blend * 0.9f, 0, person);
                break;
            }
            case HudMode.ThermalCloak:
            {
                Cv2.CvtColor(person, _gray!, ColorConversionCodes.BGR2GRAY);
                Cv2.ApplyColorMap(_gray!, _styled!, ColormapTypes.Inferno);
                Cv2.AddWeighted(person, 1f - blend, _styled!, blend, 0, person);
                break;
            }
            case HudMode.XRayPhase:
            {
                Cv2.CvtColor(person, _gray!, ColorConversionCodes.BGR2GRAY);
                Cv2.BitwiseNot(_gray!, _edges!);
                Cv2.ApplyColorMap(_edges!, _styled!, ColormapTypes.Bone);
                Cv2.AddWeighted(person, 1f - blend, _styled!, blend, 0, person);
                break;
            }
            case HudMode.NightOps:
            {
                Cv2.CvtColor(person, _gray!, ColorConversionCodes.BGR2GRAY);
                Cv2.ApplyColorMap(_gray!, _styled!, ColormapTypes.DeepGreen);
                Cv2.AddWeighted(person, 1f - blend * 0.9f, _styled!, blend * 0.9f, 0, person);
                break;
            }
            default:
            {
                _styled!.SetTo(mode == HudMode.RadarSweep ? new Scalar(70, 220, 60) : new Scalar(255, 210, 70));
                Cv2.AddWeighted(person, 1f - blend * 0.35f, _styled, blend * 0.35f, 0, person);
                break;
            }
        }

        float fade = Easing.Smooth((p - 0.42f) / 0.55f);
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
        float time = (float)_clock.Elapsed.TotalSeconds;
        int cx = (int)_bounds.CenterX;
        int cy = (int)((_bounds.Top + _bounds.Bottom) * 0.5f);
        int radius = Math.Max(90, (int)(_bounds.Width * 0.65f));

        switch (mode)
        {
            case HudMode.RadarSweep:
            {
                var green = new Scalar(80 * env, 255 * env, 90 * env);
                Cv2.Circle(_overlay, new Point(cx, cy), radius, green, 2, LineTypes.AntiAlias);
                Cv2.Circle(_overlay, new Point(cx, cy), radius * 2 / 3, green, 1, LineTypes.AntiAlias);
                Cv2.Line(_overlay, new Point(cx - radius, cy), new Point(cx + radius, cy), green, 1);
                Cv2.Line(_overlay, new Point(cx, cy - radius), new Point(cx, cy + radius), green, 1);
                float a = time * 6.5f;
                Cv2.Line(_overlay, new Point(cx, cy), new Point(cx + (int)(MathF.Cos(a) * radius), cy + (int)(MathF.Sin(a) * radius)), green, 3, LineTypes.AntiAlias);
                break;
            }
            case HudMode.DnaHelix:
            {
                int top = Math.Max(20, (int)_bounds.Top - 20);
                int bot = Math.Min(H - 20, (int)_bounds.Bottom + 20);
                for (int y = top; y < bot; y += 14)
                {
                    float phase = y * 0.032f + time * 7f;
                    int dx = (int)(MathF.Sin(phase) * (_bounds.Width * 0.35f + 24));
                    var c1 = new Scalar(255 * env, 220 * env, 50 * env);
                    var c2 = new Scalar(230 * env, 70 * env, 255 * env);
                    Cv2.Line(_overlay, new Point(cx - dx, y), new Point(cx + dx, y), new Scalar(170 * env, 170 * env, 170 * env), 1);
                    Cv2.Circle(_overlay, new Point(cx - dx, y), 4, c1, -1, LineTypes.AntiAlias);
                    Cv2.Circle(_overlay, new Point(cx + dx, y), 4, c2, -1, LineTypes.AntiAlias);
                }
                break;
            }
            case HudMode.CadBlueprint:
            case HudMode.NightOps:
            {
                var col = mode == HudMode.CadBlueprint ? new Scalar(255 * env, 190 * env, 110 * env) : new Scalar(70 * env, 255 * env, 80 * env);
                for (int y = 40; y < H; y += 48)
                    Cv2.Line(_overlay, new Point(0, y), new Point(W, y), new Scalar(col.Val0 * 0.35, col.Val1 * 0.35, col.Val2 * 0.35), 1);
                Cv2.Rectangle(_overlay, new Rect(Math.Max(0, cx - radius), Math.Max(0, (int)_bounds.Top), Math.Min(W - 1, radius * 2), Math.Max(40, (int)(_bounds.Bottom - _bounds.Top))), col, 2);
                break;
            }
            default:
            {
                var col = new Scalar(255 * env, 210 * env, 80 * env);
                Cv2.Circle(_overlay, new Point(cx, cy), (int)(radius * (1.2f - p * 0.5f)), col, 2, LineTypes.AntiAlias);
                break;
            }
        }

        Cv2.Add(output, _overlay, output);
        _glow.AddTo(output, _overlay, 12, times: 1);
    }

    private void EnsureBuffers()
    {
        _gray ??= new Mat(H, W, MatType.CV_8UC1);
        _edges ??= new Mat(H, W, MatType.CV_8UC1);
        _styled ??= new Mat(H, W, MatType.CV_8UC3);
        _overlay ??= new Mat(H, W, MatType.CV_8UC3);
    }

    public void Dispose()
    {
        _gray?.Dispose();
        _edges?.Dispose();
        _styled?.Dispose();
        _overlay?.Dispose();
        _glow.Dispose();
    }
}
