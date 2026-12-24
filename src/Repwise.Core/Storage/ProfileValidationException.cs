namespace Repwise.Core.Storage;

/// <summary>Profile details were refused. Each message names a field and is shown as is.</summary>
public sealed class ProfileValidationException(IReadOnlyList<string> errors) : Exception(string.Join(" ", errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}
