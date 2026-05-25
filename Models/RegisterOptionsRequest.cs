namespace PasskeysWebAuthnDotNet.Models;

public sealed class RegisterOptionsRequest
{
    public string Username { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public string? AuthenticatorAttachment { get; set; }
}
