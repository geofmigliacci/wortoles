using Wortoles.Domain;

namespace Wortoles.Infrastructure.GameData;

/// <summary>The installed game's files.</summary>
public interface IGameData
{
    /// <summary>Reads the catalog from the game's <c>res.pak</c>, once; later calls get the same one. Null when the game isn't found.</summary>
    Task<GameCatalog?> LoadAsync();

    /// <summary>Bytes of a picture or a model, from <c>assets.pak</c> then <c>res.pak</c>; null when missing or before <see cref="LoadAsync"/>.</summary>
    byte[]? ReadAtlas(string file);
}