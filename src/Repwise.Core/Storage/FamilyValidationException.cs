namespace Repwise.Core.Storage;

/// <summary>An exercise family or its variations were refused. The message is written for the user and shown as is.</summary>
public sealed class FamilyValidationException(string message) : Exception(message);
