using Fido2NetLib.Objects;

namespace PasskeysWebAuthnDotNet.Services;

public sealed class StoredPasskeyCredential
{
    public byte[] Id { get; set; } = Array.Empty<byte>();
    public byte[] PublicKey { get; set; } = Array.Empty<byte>();
    public byte[] UserHandle { get; set; } = Array.Empty<byte>();
    public uint SignCount { get; set; }

    public PublicKeyCredentialDescriptor Descriptor => new(Id);
}
