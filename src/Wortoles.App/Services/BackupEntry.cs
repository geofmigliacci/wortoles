using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.App.Services;

/// <summary>A backup with what its header says, and whether it is the very file that is open now.</summary>
public sealed record BackupEntry(SaveBackup Backup, SaveSummary? Summary, bool SameAsOpenFile);