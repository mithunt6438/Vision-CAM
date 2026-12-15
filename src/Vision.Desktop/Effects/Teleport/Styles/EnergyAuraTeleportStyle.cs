using System.Diagnostics;

using OpenCvSharp;

using Vision.Desktop.Localization;
using Vision.Desktop.Video;

namespace Vision.Desktop.Effects.Teleport.Styles;

public enum AuraMode
{
    Supernova,
    EnergyWave,
    SpiritAura,
    NeonPulse,
    EmeraldSurge,
    VoidImplosion,
}

public sealed class EnergyAuraTeleportStyle(
    string id,
    string nameKey,
    string glyph,
    AuraMode mode,
    Scalar coreColor,
    Scalar rimColor) : ITeleportStyle
{
    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int RayCount = 14;
    private const int OrbCount = 90;

    private readonly Stopwatch _clock = new();
    private readonly Glow _glow = new();
    private readonly float[] _angles = CreateAngles(OrbCount);
    private readonly float[] _radii = CreateRadii(OrbCount);
    private readonly float[] _speeds = CreateSpeeds(OrbCount);

    private Mat? _tintLayer;
    private Mat? _overlay;
    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public string Id => id;
    public string Name => Loc.T(nameKey);
    public string Glyph => glyph;
    public double DurationSeconds => mode is AuraMode.Supernova or AuraMode.VoidImplosion ? 1.3 : 1.5;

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
        float glow = MathF.Sin(p * MathF.PI) * 0.65f;
        if (glow > 0.01f)
            Cv2.AddWeighted(person, 1f - glow, _tintLayer!, glow, 0, person);

        if (mode == AuraMode.VoidImplosion)
        {
            float scale = Math.Max(0.05f, 1f - (p * p * p) * 0.92f);
            float cx = _bounds.CenterX;
            float cy = (_bounds.Top + _bounds.Bottom) * 0.5f;
            using var rot = Cv2.GetRotationMatrix2D(new Point2f(cx, cy), p * 160f, scale);
            Cv2.WarpAffine(person, person, rot, person.Size(), InterpolationFlags.Linear, BorderTypes.Constant);
            Cv2.WarpAffine(weights, weights, rot, weights.Size(), InterpolationFlags.Linear, BorderTypes.Constant);
        }

        float fade = Easing.Smooth((p - 0.35f) / 0.55f);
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
        float baseR = Math.Max(80f, _bounds.Width * 0.6f);
        float time = (float)_clock.Elapsed.TotalSeconds;

        int rings = mode == AuraMode.NeonPulse ? 5 : 3;
        for (int i = 0; i < rings; i++)
        {
            float ringPhase = mode == AuraMode.VoidImplosion
                ? Math.Max(0.05f, 1.35f - ((p * 1.4f + i * 0.25f) % 1.2f))
                : 0.25f + ((p * 1.6f + i * 0.28f) % 1.25f);
            int r = Math.Max(6, (int)(baseR * ringPhase * 1.45f));
            var c = ScaleColor(i % 2 == 0 ? coreColor : rimColor, env * 0.75f);
            Cv2.Circle(_overlay, new Point((int)cx, (int)cy), r, c, 3, LineTypes.AntiAlias);
        }

        if (mode is AuraMode.Supernova or AuraMode.EnergyWave or AuraMode.SpiritAura)
        {
            for (int i = 0; i < RayCount; i++)
            {
                float a = (float)(i * (2 * Math.PI / RayCount)) + time * 1.8f;
                float len = baseR * (0.9f + 0.85f * p);
                var p1 = new Point((int)(cx + MathF.Cos(a) * 18f), (int)(cy + MathF.Sin(a) * 18f));
                var p2 = new Point((int)(cx + MathF.Cos(a) * len), (int)(cy + MathF.Sin(a) * len));
                Cv2.Line(_overlay, p1, p2, ScaleColor(coreColor, env * 0.65f), 2, LineTypes.AntiAlias);
            }
        }

        for (int i = 0; i < OrbCount; i++)
        {
            float a = _angles[i] + time * _speeds[i] * (mode == AuraMode.SpiritAura ? 2.4f : 1.3f);
            float distFactor = mode == AuraMode.VoidImplosion ? (1f - p * 0.85f) : (0.35f + p * 1.55f);
            float dist = baseR * _radii[i] * distFactor;
            int x = (int)(cx + MathF.Cos(a) * dist);
            int y = (int)(cy + MathF.Sin(a) * dist * (mode == AuraMode.NeonPulse ? 0.55f : 0.9f));
            if (x < 0 || x >= W || y < 0 || y >= H) continue;

            var col = ScaleColor(i % 3 == 0 ? coreColor : rimColor, env);
            Cv2.Circle(_overlay, new Point(x, y), i % 4 == 0 ? 4 : 2, col, -1, LineTypes.AntiAlias);
        }

        Cv2.Add(output, _overlay, output);
        _glow.AddTo(output, _overlay, 18, times: 2);
    }

    private void EnsureBuffers()
    {
        _tintLayer ??= new Mat(H, W, MatType.CV_8UC3, coreColor);
        _overlay ??= new Mat(H, W, MatType.CV_8UC3);
    }

    private static Scalar ScaleColor(Scalar s, float k) => new(s.Val0 * k, s.Val1 * k, s.Val2 * k);

    private static float[] CreateAngles(int count)
    {
        var r = new Random(17);
        var arr = new float[count];
        for (int i = 0; i < count; i++) arr[i] = (float)(r.NextDouble() * Math.PI * 2);
        return arr;
    }

    private static float[] CreateRadii(int count)
    {
        var r = new Random(31);
        var arr = new float[count];
        for (int i = 0; i < count; i++) arr[i] = 0.25f + (float)r.NextDouble() * 1.3f;
        return arr;
    }

    private static float[] CreateSpeeds(int count)
    {
        var r = new Random(47);
        var arr = new float[count];
        for (int i = 0; i < count; i++) arr[i] = 0.6f + (float)r.NextDouble() * 1.8f;
        return arr;
    }

    public void Dispose()
    {
        _tintLayer?.Dispose();
        _overlay?.Dispose();
        _glow.Dispose();
    }
}
