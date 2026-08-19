using System.Threading.Tasks;

namespace SecureAuthenticator.Core.Interfaces;

public interface ILicenseClient
{
    Task<bool> IsProActiveAsync();
    Task<bool> ActivateProAsync(string licenseKey);
}
