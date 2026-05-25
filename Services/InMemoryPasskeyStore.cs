using Fido2NetLib;

namespace PasskeysWebAuthnDotNet.Services;

public sealed class InMemoryPasskeyStore
{
    private readonly object _lock = new();
    private readonly Dictionary<string, Fido2User> _users = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<StoredPasskeyCredential>> _credentialsByUsername = new(StringComparer.OrdinalIgnoreCase);

    public Fido2User GetOrAddUser(string username, Func<Fido2User> createUser)
    {
        lock (_lock)
        {
            if (_users.TryGetValue(username, out var existingUser))
            {
                return existingUser;
            }

            var user = createUser();
            _users[username] = user;
            _credentialsByUsername.TryAdd(username, []);
            return user;
        }
    }

    public Fido2User? GetUser(string username)
    {
        lock (_lock)
        {
            return _users.TryGetValue(username, out var user) ? user : null;
        }
    }

    public IReadOnlyList<StoredPasskeyCredential> GetCredentialsByUser(Fido2User user)
    {
        lock (_lock)
        {
            var username = user.Name ?? string.Empty;
            return _credentialsByUsername.TryGetValue(username, out var credentials)
                ? credentials.ToList()
                : [];
        }
    }

    public StoredPasskeyCredential? GetCredentialById(byte[] credentialId)
    {
        lock (_lock)
        {
            return _credentialsByUsername.Values
                .SelectMany(credentials => credentials)
                .FirstOrDefault(credential => credential.Id.SequenceEqual(credentialId));
        }
    }

    public Task<List<Fido2User>> GetUsersByCredentialIdAsync(byte[] credentialId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            var users = _credentialsByUsername
                .Where(pair => pair.Value.Any(credential => credential.Id.SequenceEqual(credentialId)))
                .Select(pair => _users[pair.Key])
                .ToList();

            return Task.FromResult(users);
        }
    }

    public Task<List<StoredPasskeyCredential>> GetCredentialsByUserHandleAsync(byte[] userHandle, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            var credentials = _credentialsByUsername.Values
                .SelectMany(items => items)
                .Where(credential => credential.UserHandle.SequenceEqual(userHandle))
                .ToList();

            return Task.FromResult(credentials);
        }
    }

    public void AddCredentialToUser(Fido2User user, StoredPasskeyCredential credential)
    {
        lock (_lock)
        {
            var username = user.Name ?? throw new InvalidOperationException("El usuario no tiene nombre.");
            if (!_users.ContainsKey(username))
            {
                _users[username] = user;
            }

            if (!_credentialsByUsername.TryGetValue(username, out var credentials))
            {
                credentials = [];
                _credentialsByUsername[username] = credentials;
            }

            credentials.RemoveAll(item => item.Id.SequenceEqual(credential.Id));
            credentials.Add(credential);
        }
    }

    public void UpdateCounter(byte[] credentialId, uint signCount)
    {
        lock (_lock)
        {
            var credential = GetCredentialById(credentialId);
            if (credential is not null)
            {
                credential.SignCount = signCount;
            }
        }
    }
}
