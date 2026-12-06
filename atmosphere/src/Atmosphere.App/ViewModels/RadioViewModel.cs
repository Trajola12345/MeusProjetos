using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using Atmosphere.App.Services;
using Atmosphere.Core.Radio;
using Atmosphere.Core.Services;
using Atmosphere.Windows.Audio;

namespace Atmosphere.App.ViewModels;

public sealed record RecentStation(string Url, string Label);

/// <summary>Rádio online: o usuário cola o endereço da rádio (MP3/AAC, .pls ou .m3u).</summary>
public sealed class RadioViewModel : ObservableObject
{
    private const int MaxRecent = 6;
    private readonly RadioPlayer _player;
    private readonly AppSettings _settings;
    private string _url;
    private double _volume;

    public RadioViewModel(RadioPlayer player, AppSettings settings)
    {
        _player = player;
        _settings = settings;
        _url = settings.Get("radio.url") ?? "";
        _volume = settings.GetDouble("radio.volume", 0.7);
        _player.Volume = (float)_volume;
        LoadRecent();

        PlayStopCommand = new RelayCommand(PlayStop);
        PlayRecentCommand = new RelayCommand(p => { if (p is RecentStation s) { Url = s.Url; Play(); } });
        RemoveRecentCommand = new RelayCommand(p => { if (p is RecentStation s) { Recent.Remove(s); SaveRecent(); } });
        _player.StateChanged += (_, _) => Application.Current?.Dispatcher.BeginInvoke(Refresh);
    }

    public ObservableCollection<RecentStation> Recent { get; } = new();
    public ICommand PlayStopCommand { get; }
    public ICommand PlayRecentCommand { get; }
    public ICommand RemoveRecentCommand { get; }

    public string Url { get => _url; set => Set(ref _url, value); }

    public double Volume
    {
        get => _volume;
        set
        {
            if (!Set(ref _volume, Math.Clamp(value, 0, 1))) return;
            _player.Volume = (float)_volume;
            _settings.SetDouble("radio.volume", _volume);
        }
    }

    public bool IsActive => _player.State is RadioState.Connecting or RadioState.Playing;
    public string ButtonLabel => IsActive ? Loc.T("Parar rádio") : Loc.T("Tocar rádio");
    public string Status => _player.State switch
    {
        RadioState.Connecting => _player.Error is { } e ? Loc.T(e) + " " + Loc.T("Tentando de novo…") : Loc.T("Conectando…"),
        RadioState.Playing => Loc.F("Tocando: {0}", _player.Current is { } u ? RadioUrl.Label(u) : ""),
        RadioState.Error => Loc.T(_player.Error ?? "Erro"),
        _ => "",
    };
    public bool IsError => _player.State == RadioState.Error;

    public bool Ducked { set => _player.Ducked = value; }

    private void PlayStop()
    {
        if (IsActive) { _player.Stop(); return; }
        Play();
    }

    private void Play()
    {
        if (!RadioUrl.TryNormalize(Url, out var uri) || uri == null)
        {
            InvalidUrl = true;
            return;
        }
        InvalidUrl = false;
        Url = uri.AbsoluteUri;
        _settings.Set("radio.url", Url);
        var existing = Recent.FirstOrDefault(r => r.Url == Url);
        if (existing != null) Recent.Remove(existing);
        Recent.Insert(0, new RecentStation(Url, RadioUrl.Label(uri)));
        while (Recent.Count > MaxRecent) Recent.RemoveAt(Recent.Count - 1);
        SaveRecent();
        _player.Play(uri);
    }

    private bool _invalid;
    public bool InvalidUrl { get => _invalid; private set => Set(ref _invalid, value); }

    public void Stop() => _player.Stop();

    private void Refresh()
    {
        foreach (var p in new[] { nameof(IsActive), nameof(ButtonLabel), nameof(Status), nameof(IsError) }) OnPropertyChanged(p);
    }

    private void LoadRecent()
    {
        try
        {
            var list = JsonSerializer.Deserialize<List<string>>(_settings.Get("radio.recent") ?? "[]") ?? new();
            foreach (var u in list.Take(MaxRecent))
                if (RadioUrl.TryNormalize(u, out var uri) && uri != null) Recent.Add(new RecentStation(uri.AbsoluteUri, RadioUrl.Label(uri)));
        }
        catch (JsonException) { }
    }

    private void SaveRecent() => _settings.Set("radio.recent", JsonSerializer.Serialize(Recent.Select(r => r.Url).ToList()));
}
