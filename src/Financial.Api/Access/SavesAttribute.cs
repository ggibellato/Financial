namespace Financial.Api.Access;

[AttributeUsage(AttributeTargets.Method)]
internal sealed class SavesAttribute(bool saves) : Attribute
{
    public bool Saves { get; } = saves;
}
