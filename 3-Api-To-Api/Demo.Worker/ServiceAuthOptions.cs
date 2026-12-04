namespace Demo.Worker;

public sealed class ServiceAuthOptions
{
    public const string SectionName = "ServiceAuth";

    public string TokenEndpoint { get; set; } = string.Empty;
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
}
