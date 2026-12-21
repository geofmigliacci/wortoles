namespace Wortoles.Infrastructure.GameData;

public interface IGameVersionReader
{
    /// <summary>The version Wartales shows in its main menu ("1.0.49997"), the same in every store; null when it cannot be read from the install.</summary>
    string? Read(string gameDir);
}