using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

using OpenCvSharp;

using Vision.Desktop.Localization;

namespace Vision.Desktop.Sources;

/// <summary>
/// Loops a pre-recorded video file and emits BGRA frames at the video's native frame rate.
/// </summary>
public sealed class VideoFileSource : IAsyncDisposable
{
    private readonly VideoCapture _capture;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _playback;
    private readonly string? _tempCopyPath;

    public event Action<byte[], int, int>? FrameArrived;
    public event Action<string>? Failed;

    public VideoFileSource(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException(Loc.T("VideoSource.MissingFile", Path.GetFileName(path)), path);

        var (openPath, tempCopy) = ResolveOpenCvPath(path);
        _tempCopyPath = tempCopy;

        _capture = new VideoCapture(openPath);
        if (!_capture.IsOpened())
        {
            _capture.Dispose();
            CleanupTempFile(_tempCopyPath);
            throw new InvalidDataException(Loc.T("VideoSource.OpenFailed", Path.GetFileName(path)));
        }

        _playback = Task.Run(() => Play(_cts.Token));
    }

    private static (string OpenPath, string? TempCopy) ResolveOpenCvPath(string path)
    {
        // OpenCV's C++ VideoCapture(std::string) on Windows uses ANSIACP, which mangles non-ASCII paths (e.g. OneDrive localized folders).
        if (path.All(c => c < 128))
            return (path, null);

        var sb = new StringBuilder(1024);
        uint len = GetShortPathName(path, sb, (uint)sb.Capacity);
        if (len > 0 && len < sb.Capacity)
        {
            var shortPath = sb.ToString();
            if (shortPath.All(c => c < 128) && File.Exists(shortPath))
                return (shortPath, null);
        }

        var cacheDir = Path.Combine(Path.GetTempPath(), "VisionVideoCache");
        Directory.CreateDirectory(cacheDir);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)))[..12];
        var ext = Path.GetExtension(path);
        var tempCopy = Path.Combine(cacheDir, $"{hash}{ext}");
        File.Copy(path, tempCopy, overwrite: true);
        return (tempCopy, tempCopy);
    }

    private static void CleanupTempFile(string? tempPath)
    {
        if (tempPath is null) return;
        try
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetShortPathName(string lpszLongPath, StringBuilder lpszShortPath, uint cchBuffer);

    private void Play(CancellationToken ct)
    {
        double fps = _capture.Fps is >= 1 and <= 120 ? _capture.Fps : 30;
        var interval = TimeSpan.FromSeconds(1.0 / fps);

        using var frame = new Mat();
        using var bgra = new Mat();
        byte[] buffer = [];
        int failures = 0;

        var clock = Stopwatch.StartNew();
        var due = TimeSpan.Zero;

        while (!ct.IsCancellationRequested)
        {
            if (!_capture.Read(frame) || frame.Empty())
            {
                if (++failures > 3)
                {
                    Failed?.Invoke(Loc.T("VideoSource.OpenFailed", "EOF"));
                    break;
                }

                _capture.Set(VideoCaptureProperties.PosFrames, 0);
                continue;
            }

            failures = 0;
            Cv2.CvtColor(frame, bgra, ColorConversionCodes.BGR2BGRA);

            int size = bgra.Width * bgra.Height * 4;
            if (buffer.Length != size)
                buffer = new byte[size];

            Marshal.Copy(bgra.Data, buffer, 0, size);
            FrameArrived?.Invoke(buffer, bgra.Width, bgra.Height);

            due += interval;
            var wait = due - clock.Elapsed;
            if (wait > TimeSpan.Zero)
                ct.WaitHandle.WaitOne(wait);
            else if (wait < -interval * 5)
                due = clock.Elapsed;
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        try
        {
            await _playback.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
        }
        catch (OperationCanceledException)
        {
        }

        _capture.Dispose();
        _cts.Dispose();
        CleanupTempFile(_tempCopyPath);
    }
}
