using System.Diagnostics;

namespace Wortoles.App.Services;

public sealed class WartalesProcessGuard : IGameProcessGuard
{
    public bool IsGameRunning
    {
        get
        {
            Process[] found = Process.GetProcessesByName("Wartales");
            foreach (Process p in found)
            {
                p.Dispose();
            }

            return found.Length > 0;
        }
    }
}