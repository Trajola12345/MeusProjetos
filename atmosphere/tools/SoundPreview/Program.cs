// Renderiza os sons do catálogo em arquivos WAV para ouvir/analisar fora do app.
// Uso: dotnet run --project tools/SoundPreview -- <pasta_saida> [segundos]
using Atmosphere.Core.Audio;

var outDir = args.Length > 0 ? args[0] : "sound-preview";
var seconds = args.Length > 1 ? int.Parse(args[1]) : 30;
Directory.CreateDirectory(outDir);

foreach (var def in SoundCatalog.BuiltIn)
{
    var src = def.Create();
    var frames = src.SampleRate * seconds;
    var buf = new float[frames * 2];
    var sw = System.Diagnostics.Stopwatch.StartNew();
    src.Read(buf, 0, buf.Length);
    var ms = sw.ElapsedMilliseconds;
    double sum = 0; float peak = 0;
    foreach (var s in buf) { sum += s * s; peak = Math.Max(peak, Math.Abs(s)); }
    var rms = Math.Sqrt(sum / buf.Length);
    Console.WriteLine($"{def.Id,-12} rms={20 * Math.Log10(rms),6:F1} dBFS  peak={peak:F2}  cpu={100.0 * ms / (seconds * 1000):F2}%");

    using var fs = File.Create(Path.Combine(outDir, def.Id + ".wav"));
    using var w = new BinaryWriter(fs);
    var dataLen = buf.Length * 2;
    w.Write("RIFF"u8); w.Write(36 + dataLen); w.Write("WAVE"u8);
    w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(src.SampleRate); w.Write(src.SampleRate * 4); w.Write((short)4); w.Write((short)16);
    w.Write("data"u8); w.Write(dataLen);
    foreach (var s in buf) w.Write((short)Math.Clamp(s * 32767f, -32768f, 32767f));
}
