using Wortoles.Infrastructure.Persistence;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.App.Services;

/// <summary>A save read from disk: the editable document plus its header summary.</summary>
public sealed record LoadedSave(string Path, SaveDocument Doc, SaveSummary? Summary);