namespace Wortoles.App.Services;

/// <summary>Tells whether Wartales is running; the game overwrites its save on exit, so editing then is pointless.</summary>
public interface IGameProcessGuard
{
    bool IsGameRunning { get; }
}