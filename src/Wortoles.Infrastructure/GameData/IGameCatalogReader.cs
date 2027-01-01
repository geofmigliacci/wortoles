using Wortoles.Domain;
using Wortoles.Infrastructure.GameData.Texts;

namespace Wortoles.Infrastructure.GameData;

/// <summary>Builds the catalog from the game's data file.</summary>
public interface IGameCatalogReader
{
    /// <summary>The catalog in <paramref name="data"/> (the bytes of <c>data.cdb</c>), with its French replaced by <paramref name="texts"/>.</summary>
    GameCatalog Read(byte[] data, IGameTexts texts);
}