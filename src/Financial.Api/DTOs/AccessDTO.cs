namespace Financial.Api.DTOs;

public sealed class AccessDTO
{
    public required string? Email { get; init; }
    public required string Role { get; init; }
    public required bool CanSave { get; init; }
    public required string? ReadOnlyReason { get; init; }
}
