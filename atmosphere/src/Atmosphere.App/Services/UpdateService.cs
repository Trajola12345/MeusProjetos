using System.Diagnostics;
using System.Net.Http;
using System.Security.Cryptography;
using Atmosphere.Core.Updates;

namespace Atmosphere.App.Services;

/// <summary>
/// Atualização automática a partir dos releases públicos do GitHub. Envia apenas uma requisição
/// anônima à API do GitHub (sem nenhum dado do usuário). O instalador baixado só é executado se o
/// SHA-256 bater com o publicado nas notas do release.
/// </summary>
public sealed class UpdateService
{
    public const string Repository = "Trajola12345/MeusProjetos";
    private static readonly HttpClient Http = CreateClient();

    public Version CurrentVersion { get; } = typeof(UpdateService).Assembly.GetName().Version ?? new Version(0, 0, 0);

    public async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        var json = await Http.GetStringAsync($"https://api.github.com/repos/{Repository}/releases?per_page=30", ct);
        return UpdateParser.Newest(json, CurrentVersion);
    }

    /// <summary>Baixa e confere o instalador. Retorna o caminho do arquivo verificado.</summary>
    public async Task<string> DownloadAsync(UpdateInfo info, IProgress<double>? progress, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(info.Sha256))
            throw new InvalidOperationException(Loc.T("Esta versão não publicou a soma SHA-256 do instalador; por segurança, baixe pela página do projeto."));
        if (!info.DownloadUrl.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase) &&
            !info.DownloadUrl.StartsWith("https://objects.githubusercontent.com/", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Loc.T("Endereço de download inesperado."));

        var dir = Path.Combine(Path.GetTempPath(), "AtmosphereUpdate");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"Atmosphere-Setup-{info.Version.ToString(3)}.exe");

        using (var resp = await Http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            var total = resp.Content.Headers.ContentLength ?? 0;
            await using var src = await resp.Content.ReadAsStreamAsync(ct);
            await using var dst = File.Create(file);
            var buffer = new byte[81920];
            long done = 0;
            int n;
            while ((n = await src.ReadAsync(buffer, ct)) > 0)
            {
                await dst.WriteAsync(buffer.AsMemory(0, n), ct);
                done += n;
                if (total > 0) progress?.Report((double)done / total);
            }
        }

        string hash;
        await using (var fs = File.OpenRead(file))
            hash = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct)).ToLowerInvariant();
        if (hash != info.Sha256)
        {
            try { File.Delete(file); } catch { }
            throw new InvalidOperationException(Loc.T("O arquivo baixado não confere com a assinatura SHA-256 publicada; a atualização foi cancelada."));
        }
        return file;
    }

    /// <summary>Executa o instalador em modo silencioso; ele fecha o app, atualiza e abre de novo.</summary>
    public static void RunInstaller(string file)
    {
        Process.Start(new ProcessStartInfo(file, "/S /UPDATE") { UseShellExecute = true });
    }

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("Atmosphere-Updater");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }
}
