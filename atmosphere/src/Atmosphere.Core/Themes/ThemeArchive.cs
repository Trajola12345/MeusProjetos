using System.IO.Compression;
using System.Text.Json;
using Atmosphere.Core.Models;

namespace Atmosphere.Core.Themes;

/// <summary>
/// Arquivo .atmosphere = pasta do tema compactada (zip). Importação segura: limite de tamanho,
/// bloqueio de caminhos fora da pasta, validação completa antes de instalar.
/// </summary>
public static class ThemeArchive
{
    public const string Extension = ".atmosphere";
    private const long MaxTotalBytes = 300L * 1024 * 1024;
    private const int MaxEntries = 2000;

    public static void Export(ThemePackage theme, string targetFile)
    {
        if (File.Exists(targetFile)) File.Delete(targetFile);
        ZipFile.CreateFromDirectory(theme.Directory, targetFile, CompressionLevel.Optimal, includeBaseDirectory: false);
    }

    public sealed record ImportResult(bool Success, string? ThemeId, string? ThemeName, string Message, bool AlreadyExisted = false);

    /// <param name="overwrite">Substituir um tema do usuário com o mesmo id.</param>
    public static ImportResult Import(string archive, string userThemesDirectory, bool overwrite)
    {
        var temp = Path.Combine(Path.GetTempPath(), "atmosphere-import-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(temp);
            using (var zip = ZipFile.OpenRead(archive))
            {
                if (zip.Entries.Count > MaxEntries) return Fail("O arquivo tem itens demais.");
                if (zip.Entries.Sum(e => e.Length) > MaxTotalBytes) return Fail("O tema passa de 300 MB.");
                var root = Path.GetFullPath(temp) + Path.DirectorySeparatorChar;
                foreach (var e in zip.Entries)
                {
                    var dest = Path.GetFullPath(Path.Combine(temp, e.FullName));
                    if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return Fail("O arquivo contém caminhos inválidos.");
                    if (e.FullName.EndsWith('/') || e.FullName.EndsWith('\\')) { Directory.CreateDirectory(dest); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    e.ExtractToFile(dest, overwrite: true);
                }
            }

            // Aceita theme.json na raiz ou dentro de uma única pasta.
            var themeDir = temp;
            if (!File.Exists(Path.Combine(themeDir, ThemeRepository.ManifestFileName)))
            {
                var dirs = Directory.GetDirectories(temp);
                if (dirs.Length == 1 && File.Exists(Path.Combine(dirs[0], ThemeRepository.ManifestFileName))) themeDir = dirs[0];
                else return Fail("Não encontrei o theme.json dentro do arquivo.");
            }

            var (package, problems) = new ThemeRepository().Load(themeDir, isBuiltIn: false);
            if (package == null) return Fail("Tema inválido: " + string.Join(" ", problems));

            Directory.CreateDirectory(userThemesDirectory);
            var target = Path.Combine(userThemesDirectory, package.Id);
            var existed = Directory.Exists(target);
            if (existed && !overwrite)
                return new ImportResult(false, package.Id, package.Name, "Já existe um tema seu com este id.", AlreadyExisted: true);
            if (existed) Directory.Delete(target, recursive: true);
            CopyDirectory(themeDir, target);
            return new ImportResult(true, package.Id, package.Name, $"Tema \"{package.Name}\" importado.");
        }
        catch (InvalidDataException) { return Fail("O arquivo não é um tema válido (.atmosphere)."); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Fail("Erro ao ler o arquivo: " + ex.Message); }
        finally
        {
            try { Directory.Delete(temp, true); } catch { }
        }

        static ImportResult Fail(string m) => new(false, null, null, m);
    }

    public static void CopyDirectory(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), overwrite: true);
        foreach (var d in Directory.GetDirectories(from)) CopyDirectory(d, Path.Combine(to, Path.GetFileName(d)));
    }

    /// <summary>Grava um manifesto como theme.json (usado pelo editor de temas).</summary>
    public static void WriteManifest(ThemeManifest manifest, string directory)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, ThemeRepository.ManifestFileName),
            JsonSerializer.Serialize(manifest, new JsonSerializerOptions(ThemeRepository.JsonOptions)
            {
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            }));
    }
}
