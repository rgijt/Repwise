namespace Repwise.Core.Storage;

/// <summary>A routine or day change was refused. The message is written for the user and shown as is.</summary>
public sealed class RoutineValidationException(string message) : Exception(message);
