using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using Atmosphere.App.Services;
using Atmosphere.Core.Audio;
using Atmosphere.Core.Models;
using Atmosphere.Core.Services;
using Atmosphere.Windows.Audio;

namespace Atmosphere.App.ViewModels;

public sealed class SoundChannelViewModel : ObservableObject
{
    private readonly MixerViewModel _owner;
    private double _volume;
    private bool _isOn;

    public SoundChannelViewModel(MixerViewModel owner, string id, string label, string category, bool isUserFile)
    {
        _owner = owner;
        Id = id; Label = label; Category = category; IsUserFile = isUserFile;
        _volume = 0.5;
        ToggleCommand = new RelayCommand(() => IsOn = !IsOn);
    }

    public string Id { get; }
    public string Label { get; }
    public string Category { get; }
    public bool IsUserFile { get; }
    public ICommand ToggleCommand { get; }

    public bool IsOn
    {
        get => _isOn;
        set { if (Set(ref _isOn, value)) _owner.OnChannelChanged(this); }
    }

    public double Volume
    {
        get => _volume;
        set { if (Set(ref _volume, Math.Clamp(value, 0, 1))) { if (!_isOn && value > 0.01) { _isOn = true; OnPropertyChanged(nameof(IsOn)); } _owner.OnChannelChanged(this); } }
    }

    internal void Load(bool on, double volume)
    {
        _isOn = on; _volume = volume;
        OnPropertyChanged(nameof(IsOn)); OnPropertyChanged(nameof(Volume));
    }
}

/// <summary>Mixer de sons ambientes: um canal por som, volume geral, tocar/pausar, silenciar em chamadas.</summary>
public sealed class MixerViewModel : ObservableObject
{
    private sealed record SavedChannel(string Id, bool On, double Volume);
    private sealed record SavedState(double Master, bool Playing, List<SavedChannel> Channels);

    private readonly AudioEngine _engine;
    private readonly MicrophoneMonitor _mic;
    private readonly AppSettings _settings;
    private readonly AppPaths _paths;
    private double _master = 0.8;
    private bool _isPlaying;
    private bool _suspendSave;
    private string _micStatus = "";

    public MixerViewModel(AudioEngine engine, MicrophoneMonitor mic, AppSettings settings, AppPaths paths, RadioPlayer radio)
    {
        _engine = engine;
        _mic = mic;
        _settings = settings;
        _paths = paths;
        Radio = new RadioViewModel(radio, settings);

        TogglePlayCommand = new RelayCommand(() => IsPlaying = !IsPlaying);
        StopAllCommand = new RelayCommand(StopAll);
        AddFileCommand = new RelayCommand(AddFile);
        OpenSoundsFolderCommand = new RelayCommand(() => Shell.OpenFolder(SoundsDirectory));

        _mic.Enabled = MuteOnMicrophone;
        _mic.Changed += (_, inUse) => Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            _engine.Mixer.Ducked = inUse && MuteOnMicrophone;
            Radio.Ducked = inUse && MuteOnMicrophone;
            MicStatus = inUse && MuteOnMicrophone ? Loc.T("Silenciado: microfone em uso") + (_mic.ProcessName is { } p ? $" ({p})" : "") : "";
        });

        BuildChannels();
        LoadState();
    }

    public RadioViewModel Radio { get; }

    public string SoundsDirectory => Path.Combine(_paths.DataDirectory, "Sounds");

    public ObservableCollection<SoundChannelViewModel> Channels { get; } = new();
    public IEnumerable<SoundChannelViewModel> ActiveChannels => Channels.Where(c => c.IsOn);
    public string ActiveSummary => ActiveChannels.Any() ? string.Join(" · ", ActiveChannels.Select(c => c.Label)) : Loc.T("Nenhum som ligado");

    public ICommand TogglePlayCommand { get; }
    public ICommand StopAllCommand { get; }
    public ICommand AddFileCommand { get; }
    public ICommand OpenSoundsFolderCommand { get; }

    public event EventHandler? StateChanged;

    public bool IsPlaying
    {
        get => _isPlaying;
        set
        {
            if (!Set(ref _isPlaying, value)) return;
            if (value) _engine.Play(); else _engine.Pause();
            OnPropertyChanged(nameof(PlayLabel));
            Save();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public string PlayLabel => IsPlaying ? Loc.T("Pausar sons") : Loc.T("Tocar sons");

    public double MasterVolume
    {
        get => _master;
        set { if (Set(ref _master, Math.Clamp(value, 0, 1))) { _engine.Mixer.MasterVolume = value; Save(); } }
    }

    public bool MuteOnMicrophone
    {
        get => _settings.GetBool("mixer.muteOnMic", true);
        set
        {
            _settings.SetBool("mixer.muteOnMic", value);
            _mic.Enabled = value;
            if (!value) { _engine.Mixer.Ducked = false; Radio.Ducked = false; MicStatus = ""; }
            OnPropertyChanged();
        }
    }

    public bool FollowTheme
    {
        get => _settings.GetBool("mixer.followTheme", true);
        set { _settings.SetBool("mixer.followTheme", value); OnPropertyChanged(); }
    }

    public string MicStatus { get => _micStatus; private set => Set(ref _micStatus, value); }
    public string? EngineError => _engine.LastError;

    private void BuildChannels()
    {
        Channels.Clear();
        foreach (var s in SoundCatalog.BuiltIn)
            Channels.Add(new SoundChannelViewModel(this, s.Id, Loc.T(s.Label), Loc.T(s.Category), false));
        Directory.CreateDirectory(SoundsDirectory);
        foreach (var f in Directory.EnumerateFiles(SoundsDirectory).Where(IsAudioFile).OrderBy(f => f))
            Channels.Add(new SoundChannelViewModel(this, "file:" + f, Path.GetFileNameWithoutExtension(f), Loc.T("Meus sons"), true));
    }

    private static bool IsAudioFile(string f) =>
        new[] { ".wav", ".mp3", ".wma", ".m4a", ".aac" }.Contains(Path.GetExtension(f).ToLowerInvariant());

    internal void OnChannelChanged(SoundChannelViewModel ch)
    {
        try
        {
            _engine.Mixer.SetChannel(ch.Id, () => AudioEngine.CreateSource(ch.Id), ch.IsOn ? ch.Volume : 0);
        }
        catch (Exception ex) { Log.Write("Canal de som", ex); }
        if (_suspendSave) return;
        if (ch.IsOn && !IsPlaying) IsPlaying = true; // ligar um som já começa a tocar
        OnPropertyChanged(nameof(ActiveChannels));
        OnPropertyChanged(nameof(ActiveSummary));
        Save();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Liga exatamente os sons definidos pelo tema (se "sons acompanham o ambiente" estiver ligado).</summary>
    public void ApplyTheme(ThemePackage theme)
    {
        if (!FollowTheme || theme.Manifest.Audio is not { Ambience.Count: > 0 } audio) return;
        _suspendSave = true;
        try
        {
            foreach (var c in Channels) { c.Load(false, c.Volume); OnChannelChanged(c); }
            foreach (var a in audio.Ambience)
            {
                var id = a.Sound ?? "file:" + Path.GetFullPath(Path.Combine(theme.Directory, a.File!));
                var ch = Channels.FirstOrDefault(c => string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase));
                if (ch == null)
                {
                    ch = new SoundChannelViewModel(this, id, a.Label ?? Path.GetFileNameWithoutExtension(a.File!), theme.Name, true);
                    Channels.Add(ch);
                }
                ch.Load(true, a.Volume);
                OnChannelChanged(ch);
            }
        }
        finally { _suspendSave = false; }
        IsPlaying = true;
        OnPropertyChanged(nameof(ActiveChannels));
        OnPropertyChanged(nameof(ActiveSummary));
        Save();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void StopAll()
    {
        IsPlaying = false;
    }

    public void PlayBell() => _engine.PlayOneShot(new BellSound(), Math.Max(0.4, MasterVolume));

    private void AddFile()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = Loc.T("Adicionar som"),
            Filter = Loc.T("Áudio (*.mp3;*.wav;*.wma;*.m4a)|*.mp3;*.wav;*.wma;*.m4a;*.aac"),
            Multiselect = true,
        };
        if (dlg.ShowDialog() != true) return;
        Directory.CreateDirectory(SoundsDirectory);
        foreach (var f in dlg.FileNames)
        {
            try
            {
                var target = Path.Combine(SoundsDirectory, Path.GetFileName(f));
                File.Copy(f, target, overwrite: true);
                if (Channels.All(c => c.Id != "file:" + target))
                    Channels.Add(new SoundChannelViewModel(this, "file:" + target, Path.GetFileNameWithoutExtension(target), Loc.T("Meus sons"), true));
            }
            catch (Exception ex) { Log.Write("Adicionar som", ex); }
        }
    }

    private void LoadState()
    {
        _suspendSave = true;
        try
        {
            var json = _settings.Get("mixer.state");
            var state = json != null ? JsonSerializer.Deserialize<SavedState>(json) : null;
            _master = state?.Master ?? 0.8;
            _engine.Mixer.MasterVolume = _master;
            foreach (var saved in state?.Channels ?? new())
            {
                var ch = Channels.FirstOrDefault(c => c.Id == saved.Id);
                if (ch == null && saved.Id.StartsWith("file:") && File.Exists(saved.Id[5..]))
                    Channels.Add(ch = new SoundChannelViewModel(this, saved.Id, Path.GetFileNameWithoutExtension(saved.Id[5..]), Loc.T("Do tema"), true));
                if (ch == null) continue;
                ch.Load(saved.On, saved.Volume);
                OnChannelChanged(ch);
            }
            if (state?.Playing == true && Channels.Any(c => c.IsOn))
            {
                _isPlaying = true;
                _engine.Play();
            }
        }
        catch (Exception ex) { Log.Write("Estado do mixer", ex); }
        finally { _suspendSave = false; }
    }

    private void Save()
    {
        if (_suspendSave) return;
        var state = new SavedState(_master, _isPlaying, Channels.Where(c => c.IsOn || c.Volume != 0.5).Select(c => new SavedChannel(c.Id, c.IsOn, c.Volume)).ToList());
        _settings.Set("mixer.state", JsonSerializer.Serialize(state));
    }
}
