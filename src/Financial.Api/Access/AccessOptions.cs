namespace Financial.Api.Access;

internal sealed class AccessOptions
{
    public const string SectionName = "Access";

    public bool? RequirePerson { get; set; }
    public string FilePath { get; set; } = string.Empty;
}
