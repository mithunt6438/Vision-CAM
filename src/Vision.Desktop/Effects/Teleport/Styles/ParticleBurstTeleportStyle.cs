using System.Diagnostics;

using OpenCvSharp;

using Vision.Desktop.Localization;
using Vision.Desktop.Video;

namespace Vision.Desktop.Effects.Teleport.Styles;

public enum BurstKind
{
    Confetti,
    Snowstorm,
    Sakura,
    Stardust,
    Bubbles,
    Fireflies,
    PhantomMist,
}

public sealed class ParticleBurstTeleportStyle : ITeleportStyle
{
    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int Count = 340;

    private readonly string _id;
    private readonly string _nameKey;
    private readonly string _glyph;
    private readonly BurstKind _kind;
    private readonly Stopwatch _clock = new();
    private readonly Glow _glow = new();
    private readonly Particle[] _particles = new Particle[Count];

    private Mat? _overlay;
    private Mat? _frostTint;
    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public ParticleBurstTeleportStyle(string id, string nameKey, string glyph, BurstKind kind)
    {
        _id = id;
        _nameKey = nameKey;
        _glyph = glyph;
        _kind = kind;

        var rng = new Random(kind.GetHashCode() + 101);
        for (int i = 0; i < Count; i++)
        {
            _particles[i] = new Particle(
                (float)rng.NextDouble(),
                (float)rng.NextDouble(),
                (float)(rng.NextDouble() * 2 - 1),
                (float)(rng.NextDouble() * 2 - 1),
                rng.Next(2, 9),
                PickColor(kind, rng));
        }
    }

    public string Id => _id;
    public string Name => Loc.T(_nameKey);
    public string Glyph => _glyph;
    public double DurationSeconds => 1.65;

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
        if (_kind is BurstKind.Snowstorm or BurstKind.PhantomMist)
        {
            float tintAmt = MathF.Sin(p * MathF.PI) * 0.55f;
            if (tintAmt > 0.01f)
                Cv2.AddWeighted(person, 1f - tintAmt, _frostTint!, tintAmt, 0, person);
        }

        float fade = Easing.Smooth((p - 0.15f) / 0.7f);
        if (fade > 0)
            Cv2.Multiply(weights, Scalar.All(1f - fade), weights);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready || _overlay is null) return;

        float p = frame.Progress;
        float env = Easing.Smooth(p / 0.18f) * (1f - Easing.Smooth((p - 0.7f) / 0.3f));
        if (env <= 0.02f) return;

        _overlay.SetTo(Scalar.All(0));
        float time = (float)_clock.Elapsed.TotalSeconds;
        float left = _bounds.CenterX - _bounds.Width * 0.5f;
        float spanH = Math.Max(120f, _bounds.Bottom - _bounds.Top);

        foreach (var pt in _particles)
        {
            float travel = p * 1.15f;
            float baseX = left + pt.Rx * _bounds.Width;
            float baseY = _bounds.Top + pt.Ry * spanH;

            float x = baseX + pt.Vx * travel * 260f + MathF.Sin(time * 5f + pt.Ry * 12f) * (_kind == BurstKind.Sakura ? 34f : 12f);
            float y = _kind switch
            {
                BurstKind.Bubbles => baseY - travel * 280f + pt.Vy * 45f,
                BurstKind.Snowstorm => baseY + travel * 220f + pt.Vy * 40f,
                BurstKind.Sakura => baseY + travel * 170f,
                _ => baseY + pt.Vy * travel * 220f,
            };

            int ix = (int)x;
            int iy = (int)y;
            if (ix < 0 || ix >= W || iy < 0 || iy >= H) continue;

            float alpha = env;
            if (_kind == BurstKind.Fireflies)
                alpha *= 0.45f + 0.55f * MathF.Sin(time * 16f + pt.Rx * 30f);

            var c = new Scalar(pt.Color.Val0 * alpha, pt.Color.Val1 * alpha, pt.Color.Val2 * alpha);
            switch (_kind)
            {
                case BurstKind.Confetti:
                    Cv2.Rectangle(_overlay, new Rect(ix, iy, pt.Size + 2, Math.Max(3, pt.Size / 2)), c, -1);
                    break;
                case BurstKind.Bubbles:
                    Cv2.Circle(_overlay, new Point(ix, iy), pt.Size + 4, c, 2, LineTypes.AntiAlias);
                    break;
                case BurstKind.PhantomMist:
                    Cv2.Circle(_overlay, new Point(ix, iy), pt.Size * 3 + 12, new Scalar(c.Val0 * 0.25f, c.Val1 * 0.25f, c.Val2 * 0.25f), -1);
                    break;
                default:
                    Cv2.Circle(_overlay, new Point(ix, iy), Math.Max(2, pt.Size / 2 + 1), c, -1, LineTypes.AntiAlias);
                    break;
            }
        }

        Cv2.Add(output, _overlay, output);
        if (_kind is BurstKind.Stardust or BurstKind.Fireflies or BurstKind.Bubbles or BurstKind.Snowstorm)
            _glow.AddTo(output, _overlay, 12, times: 1);
    }

    private void EnsureBuffers()
    {
        _overlay ??= new Mat(H, W, MatType.CV_8UC3);
        _frostTint ??= new Mat(H, W, MatType.CV_8UC3,
            _kind == BurstKind.Snowstorm ? new Scalar(255, 225, 175) : new Scalar(180, 200, 120));
    }

    private static Scalar PickColor(BurstKind kind, Random rng) => kind switch
    {
        BurstKind.Confetti => (rng.Next(5)) switch
        {
            0 => new Scalar(60, 80, 255),
            1 => new Scalar(50, 220, 255),
            2 => new Scalar(120, 240, 80),
            3 => new Scalar(255, 170, 50),
            _ => new Scalar(240, 80, 220),
        },
        BurstKind.Snowstorm => new Scalar(255, 245, 220),
        BurstKind.Sakura => rng.NextDouble() < 0.7 ? new Scalar(205, 165, 255) : new Scalar(235, 215, 255),
        BurstKind.Stardust => rng.NextDouble() < 0.65 ? new Scalar(110, 230, 255) : new Scalar(255, 200, 140),
        BurstKind.Bubbles => rng.NextDouble() < 0.5 ? new Scalar(255, 220, 140) : new Scalar(240, 170, 255),
        BurstKind.Fireflies => new Scalar(80, 255, 220),
        _ => new Scalar(210, 210, 170),
    };

    public void Dispose()
    {
        _overlay?.Dispose();
        _frostTint?.Dispose();
        _glow.Dispose();
    }

    private readonly record struct Particle(float Rx, float Ry, float Vx, float Vy, int Size, Scalar Color);
}
