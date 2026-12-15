namespace Wortoles.Domain.Chests;

/// <summary>A weapon oil as stored in the save. <see cref="Duration"/> is the enum name (every oil seen in real saves is <c>Persistent</c>).</summary>
public sealed record ItemOil(string Id, string Duration = "Persistent");