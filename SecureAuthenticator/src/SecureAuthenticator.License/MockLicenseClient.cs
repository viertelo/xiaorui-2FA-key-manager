using SecureAuthenticator.Core.Interfaces;
namespace SecureAuthenticator.License;
// Compatibility shim for the archived prototype. Production builds provide Free only.
[Obsolete("Activation is not connected. Do not use test license keys.")]
public sealed class MockLicenseClient : ILicenseClient
{
    public Task<bool> IsProActiveAsync() => Task.FromResult(false);
    public Task<bool> ActivateProAsync(string licenseKey) => Task.FromResult(false);
}
