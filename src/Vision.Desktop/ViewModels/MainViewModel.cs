using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Localization;
using Vision.Desktop.Networking;
using Vision.Desktop.Services;
using Vision.Desktop.Settings;
using Vision.Desktop.Sources;
using Vision.Desktop.Video;
using Vision.Desktop.VirtualCam;
using Vision.Protocol;

namespace Vision.Desktop.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly FrameReceiver _receiver = new(Ports.Frames);
    private readonly DiscoveryResponder _discovery = new(Ports.Frames);
    private readonly FramePipeline _pipeline = new();
    private readonly Dispatcher _dispatcher = Application.Current.Dispatcher;
    private readonly DispatcherTimer _statsTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    private readonly WriteableBitmap _previewBitmap = new(OutputFormat.Width, OutputFormat.Height, 96, 96, PixelFormats.Bgr24, null);
    private readonly byte[] _previewBuffer = new byte[OutputFormat.BufferSize];
    private readonly byte[] _blankFrame = new byte[OutputFormat.BufferSize];

    private SoftcamCamera? _virtualCamera;
    private int _previewPending;
    private int _frameCount;
    private long _byteCount;
    private readonly AppSettings _settings = AppSettings.Load();
    private readonly IFilePickerService _filePicker = new FilePickerService();
    private readonly SemaphoreSlim _switchLock = new(1, 1);
    private LocalCamera? _camera;
    private VideoFileSource? _videoSource;
    private volatile VideoSourceItem _source = VideoSourceItem.Phone;
    private string _phoneStatus = string.Empty;
    private volatile bool _outputEnabled;
    private volatile bool _phoneConnected;
    private volatile bool _cameraRunning;
    private volatile bool _videoSourceRunning;
    private Func<string> _virtualCameraText = () => string.Empty;

    private static string VideoDialogFilter =>
        $"{Loc.T("VideoSource.Filter")}|*.mp4;*.mov;*.avi;*.mkv;*.webm";

    public SourcesViewModel Sources { get; }

    public BackgroundsViewModel Backgrounds { get; }

    public TeleportStylesViewModel TeleportStyles { get; }

    public UpdatesViewModel Updates { get; }

    public MainViewModel()
    {
        Preview = _previewBitmap;
        Status = Loc.T("App.Starting");
        Stats = string.Empty;
        VirtualCameraStatus = string.Empty;

        Sources = new SourcesViewModel(_settings);
        Sources.StatusChanged += s => _dispatcher.BeginInvoke(() => Status = s);
        Sources.SourceChanged += item => _ = SwitchSourceAsync(item);

        Backgrounds = new BackgroundsViewModel(_pipeline, _settings, _filePicker);
        Backgrounds.StatusChanged += s => _dispatcher.BeginInvoke(() => Status = s);

        TeleportStyles = new TeleportStylesViewModel(_pipeline.Teleport, _settings);
        Updates = new UpdatesViewModel(_settings);
        Backgrounds.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(BackgroundsViewModel.IsActive))
            {
                TeleportCommand.NotifyCanExecuteChanged();
                OnPropertyChanged(nameof(TeleportHint));
            }
        };

        _pipeline.StageFailed += message => _dispatcher.BeginInvoke(() =>
        {
            Backgrounds.Reset();
            Status = message;
        });
        _receiver.FrameReceived += OnFrameReceived;
        _receiver.Connected += () =>
        {
            _phoneConnected = true;
            NotifySourceState();
        };
        _receiver.Disconnected += () =>
        {
            _phoneConnected = false;
            NotifySourceState();
            if (_source.IsPhone)
                ClearOutput();
        };
        _receiver.StatusChanged += s => _dispatcher.BeginInvoke(() =>
        {
            _phoneStatus = s;
            if (_source.IsPhone)
                Status = s;
        });
        _pipeline.FrameReady += OnFrameComposed;
        _statsTimer.Tick += (_, _) =>
        {
            UpdateStats();
            UpdateVirtualCameraUsage();
        };
        Loc.LanguageChanged += OnLanguageChanged;
    }

    [ObservableProperty]
    public partial ImageSource Preview { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; }

    [ObservableProperty]
    public partial string Stats { get; set; }

    [ObservableProperty]
    public partial string VirtualCameraStatus { get; set; }

    [ObservableProperty]
    public partial bool IsVirtualCameraActive { get; set; }

    [ObservableProperty]
    public partial bool IsVirtualCameraInUse { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSourceConnected))]
    public partial bool IsPreRecordedActive { get; set; }

    public string? PreRecordedFileName =>
        string.IsNullOrEmpty(_settings.PreRecordedVideoPath) ? null : Path.GetFileName(_settings.PreRecordedVideoPath);

    public string PreRecordedTooltip => PreRecordedFileName is { } name
        ? $"{Loc.T("Ui.PreRecordedHint")} ({name})"
        : Loc.T("Ui.PreRecordedHint");

    public string? ActivePanel
    {
        get;
        set
        {
            if (!SetProperty(ref field, value)) return;

            OnPropertyChanged(nameof(IsPanelOpen));
            OnPropertyChanged(nameof(IsBackgroundsPanel));
            OnPropertyChanged(nameof(IsTeleportPanel));
            OnPropertyChanged(nameof(IsHelpPanel));
            OnPropertyChanged(nameof(IsSettingsPanel));
        }
    }

    public bool IsPanelOpen => ActivePanel is not null;
    public bool IsBackgroundsPanel => ActivePanel == "Backgrounds";
    public bool IsTeleportPanel => ActivePanel == "Teleport";
    public bool IsHelpPanel => ActivePanel == "Help";
    public bool IsSettingsPanel => ActivePanel == "Settings";

    public string TeleportHint => CanTeleport()
        ? Loc.T("Teleport.HintReady")
        : Loc.T("Teleport.HintNeedsBackground");

    public bool MirrorCameras
    {
        get => _settings.MirrorCameras;
        set
        {
            if (_settings.MirrorCameras == value) return;
            _settings.MirrorCameras = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public bool MirrorPhone
    {
        get => _settings.MirrorPhone;
        set
        {
            if (_settings.MirrorPhone == value) return;
            _settings.MirrorPhone = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public bool StartWithWindows
    {
        get => StartupService.IsEnabled;
        set
        {
            try
            {
                StartupService.SetEnabled(value);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
            {
                Status = Loc.T("Startup.Failed", ex.Message);
            }
            OnPropertyChanged();
        }
    }

    public bool StartMinimized
    {
        get => _settings.StartMinimized;
        set
        {
            if (_settings.StartMinimized == value) return;
            _settings.StartMinimized = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public bool RememberSession
    {
        get => _settings.RememberSession;
        set
        {
            if (_settings.RememberSession == value) return;
            _settings.RememberSession = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<LocalizedText> MattingDevices { get; } =
    [
        new(() => Loc.T("Matting.Gpu")),
        new(() => Loc.T("Matting.Cpu")),
    ];

    private static readonly string?[] LanguageCodes = [null, .. Loc.Languages.Select(l => l.Code)];

    public IReadOnlyList<LocalizedText> Languages { get; } =
    [
        new(() => Loc.T("Language.Auto")),
        .. Loc.Languages.Select(l => new LocalizedText(() => l.NativeName)),
    ];

    public int LanguageIndex
    {
        get => Math.Max(0, Array.IndexOf(LanguageCodes, _settings.Language));
        set
        {
            if (value < 0 || value >= LanguageCodes.Length || LanguageCodes[value] == _settings.Language) return;
            _settings.Language = LanguageCodes[value];
            _settings.Save();
            OnPropertyChanged();
            Loc.SetLanguage(_settings.Language);
        }
    }

    public int MattingDeviceIndex
    {
        get => _settings.UseGpu ? 0 : 1;
        set
        {
            if (value < 0) return;
            bool useGpu = value == 0;
            if (_settings.UseGpu == useGpu) return;
            _settings.UseGpu = useGpu;
            _settings.Save();
            OnPropertyChanged();
            _ = Backgrounds.ReloadModelAsync();
        }
    }

    public string AppVersion { get; } = "Vision CAM " + (Assembly.GetEntryAssembly()?
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? string.Empty)
        + " · by MITHUN6438";

    public void Start()
    {
        if (!_settings.RememberSession)
        {
            _settings.LastBackground = null;
            _settings.LastSource = null;
        }

        StartVirtualCamera();
        _receiver.Start();
        _discovery.Start();
        _statsTimer.Start();
        Backgrounds.Load();
        TeleportStyles.Load();
        _ = Sources.LoadAsync();
        UpdateService.CleanUp();
    }

    [RelayCommand]
    private void RotateRight() => _pipeline.RotateClockwise();

    [RelayCommand]
    private void RotateLeft() => _pipeline.RotateCounterClockwise();

    [RelayCommand]
    private void Mirror() => _pipeline.ToggleMirror();

    [RelayCommand]
    private void ResetImage()
    {
        _pipeline.ResetRotation();
        _pipeline.SetMirror(DefaultMirror(_source));
    }

    [RelayCommand]
    private void TogglePanel(string panel) => ActivePanel = ActivePanel == panel ? null : panel;

    [RelayCommand]
    private void OpenSupport() =>
        Process.Start(new ProcessStartInfo("https://vision-coffee-pay.vercel.app") { UseShellExecute = true });

    private bool DefaultMirror(VideoSourceItem source) => source.IsPhone ? _settings.MirrorPhone : _settings.MirrorCameras;

    private void StartVirtualCamera()
    {
        try
        {
            _virtualCamera = new SoftcamCamera();
            _virtualCameraText = () => Loc.T(IsVirtualCameraInUse ? "VirtualCam.InUse" : "VirtualCam.Active");
            IsVirtualCameraActive = true;
        }
        catch (DllNotFoundException)
        {
            _virtualCameraText = () => Loc.T("VirtualCam.Missing");
        }
        catch (InvalidOperationException ex)
        {
            _virtualCameraText = () => Loc.T("VirtualCam.Error", ex.Message);
        }
        VirtualCameraStatus = _virtualCameraText();
    }

    private void OnLanguageChanged()
    {
        VirtualCameraStatus = _virtualCameraText();
        OnPropertyChanged(nameof(TeleportHint));

        if (IsPreRecordedActive && _videoSourceRunning)
            Status = Loc.T("VideoSource.Active", PreRecordedFileName ?? string.Empty);
        else if (_source.IsPhone)
            Status = string.IsNullOrEmpty(_phoneStatus) ? Loc.T("Phone.Waiting") : _phoneStatus;
        else if (_camera is not null)
            Status = Loc.T("Camera.Active", _source.Name);

        OnPropertyChanged(nameof(PreRecordedTooltip));
    }

    [RelayCommand(CanExecute = nameof(CanTeleport))]
    private void Teleport() => _pipeline.Teleport.Toggle();

    private bool CanTeleport() => Backgrounds.IsActive;

    // TODO [DO ROZWOJU] Teleportacja bez własnego tła (niewidzialność) – wyłączona; teleport działa tylko z własnym tłem.
    // [RelayCommand]
    // private async Task TeleportAsync()
    // {
    //     if (!await Backgrounds.EnsureTeleportReadyAsync()) return;
    //
    //     // TODO [DO ROZWOJU] Zapamiętywanie tła (niewidzialność bez własnego tła) – funkcja wyłączona, do dokończenia w przyszłości.
    //     // if (Backgrounds.SelectedItem is not { IsNone: false } && !Backgrounds.HasCleanPlate)
    //     //     Status = "Wskazówka: najpierw „Zapamiętaj tło” (Z) – wtedy znikniesz bez śladu";
    //
    //     _pipeline.Teleport.Toggle();
    // }
    [RelayCommand]
    private async Task TogglePreRecordedAsync()
    {
        if (IsPreRecordedActive)
        {
            await SwitchSourceAsync(_source);
            return;
        }

        var path = _settings.PreRecordedVideoPath;
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            path = PickAndSavePreRecordedPath();
            if (path is null) return;
        }

        await SwitchToPreRecordedAsync(path);
    }

    [RelayCommand]
    private async Task PickPreRecordedVideoAsync()
    {
        var path = PickAndSavePreRecordedPath();
        if (path is null) return;

        await SwitchToPreRecordedAsync(path);
    }

    private string? PickAndSavePreRecordedPath()
    {
        var path = _filePicker.PickFile(Loc.T("VideoSource.PickTitle"), VideoDialogFilter);
        if (path is null) return null;

        _settings.PreRecordedVideoPath = path;
        _settings.Save();
        OnPropertyChanged(nameof(PreRecordedFileName));
        OnPropertyChanged(nameof(PreRecordedTooltip));
        return path;
    }

    private async Task SwitchToPreRecordedAsync(string path)
    {
        await _switchLock.WaitAsync();
        try
        {
            await StopCameraAsync();
            await StopVideoSourceAsync();
            IsPreRecordedActive = true;
            NotifySourceState();
            ClearOutput();
            _pipeline.ResetRotation();
            _pipeline.SetMirror(false);

            var video = await Task.Run(() => new VideoFileSource(path));
            video.FrameArrived += OnRawFrame;
            video.Failed += message =>
            {
                _videoSourceRunning = false;
                ClearOutput();
                _dispatcher.BeginInvoke(() =>
                {
                    IsPreRecordedActive = false;
                    Status = message;
                });
            };

            _videoSource = video;
            _videoSourceRunning = true;
            NotifySourceState();
            Status = Loc.T("VideoSource.Active", Path.GetFileName(path));
        }
        catch (Exception ex)
        {
            IsPreRecordedActive = false;
            _videoSourceRunning = false;
            NotifySourceState();
            Status = ex.Message;
        }
        finally
        {
            _switchLock.Release();
        }
    }

    private async Task SwitchSourceAsync(VideoSourceItem item)
    {
        await _switchLock.WaitAsync();
        try
        {
            _source = item;
            await StopVideoSourceAsync();
            await StopCameraAsync();
            IsPreRecordedActive = false;
            NotifySourceState();
            ClearOutput();
            _pipeline.ResetRotation();
            _pipeline.SetMirror(DefaultMirror(item));

            if (item.IsPhone)
            {
                Status = string.IsNullOrEmpty(_phoneStatus) ? Loc.T("Phone.Waiting") : _phoneStatus;
                return;
            }

            Status = Loc.T("Camera.Starting", item.Name);
            var camera = new LocalCamera();
            camera.FrameArrived += OnRawFrame;
            camera.Failed += message =>
            {
                _cameraRunning = false;
                NotifySourceState();
                ClearOutput();
                _dispatcher.BeginInvoke(() => Status = Loc.T("Camera.Stopped", message));
            };

            try
            {
                await camera.StartAsync(item.Id);
                _camera = camera;
                _cameraRunning = true;
                NotifySourceState();
                Status = Loc.T("Camera.Active", item.Name);
            }
            catch (Exception ex)
            {
                camera.FrameArrived -= OnRawFrame;
                await camera.DisposeAsync();
                Status = Loc.T("Camera.StartFailed", ex.Message);
            }
        }
        finally
        {
            _switchLock.Release();
        }
    }

    private async Task StopCameraAsync()
    {
        if (_camera is null) return;

        _cameraRunning = false;
        _camera.FrameArrived -= OnRawFrame;
        await _camera.DisposeAsync();
        _camera = null;
    }

    private async Task StopVideoSourceAsync()
    {
        if (_videoSource is null) return;

        _videoSourceRunning = false;
        _videoSource.FrameArrived -= OnRawFrame;
        await _videoSource.DisposeAsync();
        _videoSource = null;
    }

    private void OnRawFrame(byte[] bgra, int width, int height)
    {
        _outputEnabled = true;
        Interlocked.Increment(ref _frameCount);
        _pipeline.SubmitRaw(bgra, width, height);
    }

    private void OnFrameReceived(byte[] jpeg, int deviceRotation)
    {
        if (!_source.IsPhone || IsPreRecordedActive) return;

        _outputEnabled = true;
        Interlocked.Increment(ref _frameCount);
        Interlocked.Add(ref _byteCount, jpeg.Length);
        _pipeline.Submit(jpeg, deviceRotation);
    }

    private void OnFrameComposed(byte[] frame)
    {
        if (!_outputEnabled) return;

        _virtualCamera?.Send(frame);

        if (Interlocked.Exchange(ref _previewPending, 1) == 1) return;

        Buffer.BlockCopy(frame, 0, _previewBuffer, 0, OutputFormat.BufferSize);
        _dispatcher.BeginInvoke(() =>
        {
            if (_outputEnabled)
            {
                _previewBitmap.WritePixels(
                    new Int32Rect(0, 0, OutputFormat.Width, OutputFormat.Height),
                    _previewBuffer, OutputFormat.Stride, 0);
            }
            Interlocked.Exchange(ref _previewPending, 0);
        });
    }

    public bool IsSourceConnected => IsPreRecordedActive
        ? _videoSourceRunning
        : (_source.IsPhone ? _phoneConnected : _cameraRunning);

    private void NotifySourceState() =>
        _dispatcher.BeginInvoke(() => OnPropertyChanged(nameof(IsSourceConnected)));

    private void ClearOutput()
    {
        _outputEnabled = false;
        _virtualCamera?.Send(_blankFrame);
        _dispatcher.BeginInvoke(() => _previewBitmap.WritePixels(
            new Int32Rect(0, 0, OutputFormat.Width, OutputFormat.Height),
            _blankFrame, OutputFormat.Stride, 0));
    }

    private void UpdateVirtualCameraUsage()
    {
        if (_virtualCamera is null) return;

        bool inUse;
        try
        {
            inUse = _virtualCamera.IsConnected;
        }
        catch (EntryPointNotFoundException)
        {
            return;
        }

        if (inUse == IsVirtualCameraInUse) return;
        IsVirtualCameraInUse = inUse;
        VirtualCameraStatus = _virtualCameraText();
    }

    private void UpdateStats()
    {
        var frames = Interlocked.Exchange(ref _frameCount, 0);
        var bytes = Interlocked.Exchange(ref _byteCount, 0); 
        var bandwidth = _source.IsPhone && !IsPreRecordedActive ? $" · {bytes * 8 / 1_000_000.0:F1} Mb/s" : string.Empty;
        Stats = Loc.T("Stats.Format", frames, bandwidth, _pipeline.ProcessingMs, _pipeline.MattingMs);
    }

    public void Dispose()
    {
        _statsTimer.Stop();
        Loc.LanguageChanged -= OnLanguageChanged;
        if (_videoSource is { } video)
        {
            video.FrameArrived -= OnRawFrame;
            Task.Run(() => video.DisposeAsync().AsTask()).Wait(TimeSpan.FromSeconds(2));
        }
        if (_camera is { } camera)
        {
            camera.FrameArrived -= OnRawFrame;
            Task.Run(() => camera.DisposeAsync().AsTask()).Wait(TimeSpan.FromSeconds(2));
        }
        _receiver.Dispose();
        _discovery.Dispose();
        _virtualCamera?.Dispose();
        Backgrounds.Dispose();
        _pipeline.Dispose();
        Updates.InstallOnExit();
        Updates.Dispose();
    }
}