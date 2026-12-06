namespace Atmosphere.Core.Audio;

public sealed record SoundDefinition(string Id, string Label, string Category, Func<ISoundSource> Create);

/// <summary>Sons incluídos no Atmosphere. Temas referenciam estes ids em audio.ambience[].sound.</summary>
public static class SoundCatalog
{
    public static readonly IReadOnlyList<SoundDefinition> BuiltIn = new List<SoundDefinition>
    {
        new("rain", "Chuva", "Água", () => new RainSound(11)),
        new("rain-roof", "Chuva no telhado", "Água", () => new RainSound(12, 1f, onRoof: true)),
        new("storm", "Tempestade", "Água", () => new StormSound(13)),
        new("sea", "Mar", "Água", () => new SeaSound(14)),
        new("stream", "Riacho", "Água", () => new StreamSound(15)),
        new("wind", "Vento", "Natureza", () => new WindSound(16)),
        new("forest", "Floresta", "Natureza", () => new ForestSound(17)),
        new("fire", "Lareira", "Casa", () => new FireSound(18)),
        new("ship", "Nave espacial", "Ficção", () => new ShipHumSound(19)),
        new("brown-noise", "Ruído marrom", "Foco", () => new BrownNoiseSound(20)),
        new("cafe", "Café movimentado", "Lugares", () => new CafeSound(21)),
        new("train", "Trem nos trilhos", "Lugares", () => new TrainSound(22)),
        new("city", "Cidade ao longe", "Lugares", () => new CitySound(23)),
        new("bubbles", "Debaixo d'água", "Água", () => new BubblesSound(24)),
        new("lofi", "Lo-fi para estudar", "Música", () => new LofiSound(25)),
    };

    public static SoundDefinition? Find(string id) =>
        BuiltIn.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
}
