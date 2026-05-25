using System.Text;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using PasskeysWebAuthnDotNet.Models;
using PasskeysWebAuthnDotNet.Services;

namespace PasskeysWebAuthnDotNet.Controllers;

[ApiController]
[Route("api/passkeys")]
public sealed class PasskeysController : ControllerBase
{
    private readonly IFido2 _fido2;

    private static readonly InMemoryPasskeyStore DemoStorage = new();

    public PasskeysController(IFido2 fido2)
    {
        _fido2 = fido2;
    }

    [HttpPost("register/options")]
    public IActionResult RegisterOptions([FromBody] RegisterOptionsRequest request)
    {
        try
        {
            var username = NormalizeUsername(request.Username);
            var displayName = string.IsNullOrWhiteSpace(request.DisplayName)
                ? username
                : request.DisplayName.Trim();

            var user = DemoStorage.GetOrAddUser(username, () => new Fido2User
            {
                DisplayName = displayName,
                Name = username,
                Id = Encoding.UTF8.GetBytes(username)
            });

            var existingKeys = DemoStorage
                .GetCredentialsByUser(user)
                .Select(credential => credential.Descriptor)
                .ToList();

            var authenticatorSelection = new AuthenticatorSelection
            {
                ResidentKey = ResidentKeyRequirement.Preferred,
                UserVerification = UserVerificationRequirement.Preferred
            };

            if (!string.IsNullOrWhiteSpace(request.AuthenticatorAttachment))
            {
                authenticatorSelection.AuthenticatorAttachment =
                    request.AuthenticatorAttachment.ToEnum<AuthenticatorAttachment>();
            }

            var extensions = new AuthenticationExtensionsClientInputs
            {
                CredProps = true
            };

            var options = _fido2.RequestNewCredential(new RequestNewCredentialParams
            {
                User = user,
                ExcludeCredentials = existingKeys,
                AuthenticatorSelection = authenticatorSelection,
                AttestationPreference = AttestationConveyancePreference.None,
                Extensions = extensions
            });

            HttpContext.Session.SetString("fido2.attestationOptions", options.ToJson());
            return Ok(options);
        }
        catch (Exception ex)
        {
            return BadRequest(new { status = "error", errorMessage = FormatException(ex) });
        }
    }

    [HttpPost("register/verify")]
    public async Task<IActionResult> RegisterVerify(
        [FromBody] AuthenticatorAttestationRawResponse attestationResponse,
        CancellationToken cancellationToken)
    {
        try
        {
            var jsonOptions = HttpContext.Session.GetString("fido2.attestationOptions");
            if (string.IsNullOrWhiteSpace(jsonOptions))
            {
                return BadRequest(new
                {
                    status = "error",
                    errorMessage = "No existen opciones de registro en sesión. Primero solicita /register/options."
                });
            }

            var options = CredentialCreateOptions.FromJson(jsonOptions);

            IsCredentialIdUniqueToUserAsyncDelegate callback = static async (args, ct) =>
            {
                var users = await DemoStorage.GetUsersByCredentialIdAsync(args.CredentialId, ct);
                return users.Count == 0;
            };

            var credential = await _fido2.MakeNewCredentialAsync(new MakeNewCredentialParams
            {
                AttestationResponse = attestationResponse,
                OriginalOptions = options,
                IsCredentialIdUniqueToUserCallback = callback
            }, cancellationToken: cancellationToken);

            DemoStorage.AddCredentialToUser(options.User, new StoredPasskeyCredential
            {
                Id = credential.Id,
                PublicKey = credential.PublicKey,
                UserHandle = credential.User.Id,
                SignCount = credential.SignCount
            });

            return Ok(new
            {
                status = "ok",
                message = "Passkey registrada correctamente.",
                username = options.User.Name,
                credentialId = Base64UrlTextEncoder.Encode(credential.Id)
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new { status = "error", errorMessage = FormatException(ex) });
        }
    }

    [HttpPost("login/options")]
    public IActionResult LoginOptions([FromBody] LoginOptionsRequest request)
    {
        try
        {
            var username = NormalizeUsername(request.Username);
            var user = DemoStorage.GetUser(username);
            HttpContext.Session.SetString("fido2.loginUsername", username);

            if (user is null)
            {
                return BadRequest(new
                {
                    status = "error",
                    errorMessage = "Usuario no registrado. Primero registra una passkey."
                });
            }

            var existingCredentials = DemoStorage
                .GetCredentialsByUser(user)
                .Select(credential => credential.Descriptor)
                .ToList();

            if (existingCredentials.Count == 0)
            {
                return BadRequest(new
                {
                    status = "error",
                    errorMessage = "El usuario existe, pero no tiene passkeys registradas."
                });
            }

            var options = _fido2.GetAssertionOptions(new GetAssertionOptionsParams
            {
                AllowedCredentials = existingCredentials,
                UserVerification = UserVerificationRequirement.Preferred,
                Extensions = new AuthenticationExtensionsClientInputs
                {
                    UserVerificationMethod = true
                }
            });

            HttpContext.Session.SetString("fido2.assertionOptions", options.ToJson());
            return Ok(options);
        }
        catch (Exception ex)
        {
            return BadRequest(new { status = "error", errorMessage = FormatException(ex) });
        }
    }

    [HttpPost("login/verify")]
    public async Task<IActionResult> LoginVerify(
        [FromBody] AuthenticatorAssertionRawResponse assertionResponse,
        CancellationToken cancellationToken)
    {
        try
        {
            var jsonOptions = HttpContext.Session.GetString("fido2.assertionOptions");
            if (string.IsNullOrWhiteSpace(jsonOptions))
            {
                return BadRequest(new
                {
                    status = "error",
                    errorMessage = "No existen opciones de login en sesión. Primero solicita /login/options."
                });
            }

            var options = AssertionOptions.FromJson(jsonOptions);
            var credential = DemoStorage.GetCredentialById(assertionResponse.RawId);

            if (credential is null)
            {
                return BadRequest(new
                {
                    status = "error",
                    errorMessage = "Credencial desconocida."
                });
            }

            IsUserHandleOwnerOfCredentialIdAsync callback = static async (args, ct) =>
            {
                var storedCredentials = await DemoStorage.GetCredentialsByUserHandleAsync(args.UserHandle, ct);
                return storedCredentials.Exists(c => c.Descriptor.Id.SequenceEqual(args.CredentialId));
            };

            var result = await _fido2.MakeAssertionAsync(new MakeAssertionParams
            {
                AssertionResponse = assertionResponse,
                OriginalOptions = options,
                StoredPublicKey = credential.PublicKey,
                StoredSignatureCounter = credential.SignCount,
                IsUserHandleOwnerOfCredentialIdCallback = callback
            }, cancellationToken: cancellationToken);

            DemoStorage.UpdateCounter(result.CredentialId, result.SignCount);

            var username = HttpContext.Session.GetString("fido2.loginUsername") ?? "usuario";
            HttpContext.Session.SetString("auth.username", username);

            return Ok(new
            {
                status = "ok",
                message = "Inicio de sesión correcto con passkey.",
                username,
                credentialId = Base64UrlTextEncoder.Encode(result.CredentialId),
                signCount = result.SignCount
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new { status = "error", errorMessage = FormatException(ex) });
        }
    }


    [HttpGet("session")]
    public IActionResult SessionInfo()
    {
        var username = HttpContext.Session.GetString("auth.username");
        if (string.IsNullOrWhiteSpace(username))
        {
            return Ok(new { authenticated = false });
        }

        return Ok(new
        {
            authenticated = true,
            username
        });
    }

    [HttpGet("logout")]
    public IActionResult Logout()
    {
        HttpContext.Session.Remove("auth.username");
        HttpContext.Session.Remove("fido2.loginUsername");
        HttpContext.Session.Remove("fido2.attestationOptions");
        HttpContext.Session.Remove("fido2.assertionOptions");

        return Ok(new
        {
            status = "ok",
            message = "Sesión cerrada correctamente."
        });
    }

    private static string NormalizeUsername(string username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            throw new ArgumentException("El usuario es obligatorio.");
        }

        return username.Trim().ToLowerInvariant();
    }

    private static string FormatException(Exception ex)
    {
        return ex.InnerException is null
            ? ex.Message
            : $"{ex.Message} ({ex.InnerException.Message})";
    }
}
