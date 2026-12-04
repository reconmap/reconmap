using Microsoft.AspNetCore.DataProtection;

namespace Reconmap.Api.Application.Services;

/// <summary>
/// Encrypts repository access tokens at rest with ASP.NET Data Protection, so the server can
/// hand them to a runner without any user-supplied password.
/// </summary>
public interface IRepositoryCredentialService
{
    string Protect(string token);
    string Unprotect(string protectedToken);
}

public sealed class RepositoryCredentialService(IDataProtectionProvider dataProtectionProvider) : IRepositoryCredentialService
{
    private readonly IDataProtector _protector = dataProtectionProvider.CreateProtector("repository-credentials");

    public string Protect(string token) => _protector.Protect(token);

    public string Unprotect(string protectedToken) => _protector.Unprotect(protectedToken);
}
