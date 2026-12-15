namespace Wortoles.Infrastructure.Tests;

/// <summary>A scratch copy of a fixture the test may freely edit and save over; its folder is deleted with it.</summary>
internal sealed partial class TempSave : IDisposable
{
    public TempSave(string fixture)
    {
        Dir = Directory.CreateTempSubdirectory().FullName;
        Path = System.IO.Path.Combine(Dir, fixture);
        File.Copy(Fixtures.Path(fixture), Path);
    }

    public string Dir { get; }

    public string Path { get; }

    public void Dispose() => Directory.Delete(Dir, true);
}