namespace Repwise.Core.Backup;

/// <summary>The file is not a Repwise backup this version can restore. Nothing was changed.</summary>
public sealed class BackupFormatException(string message, Exception? inner = null) : Exception(message, inner);
