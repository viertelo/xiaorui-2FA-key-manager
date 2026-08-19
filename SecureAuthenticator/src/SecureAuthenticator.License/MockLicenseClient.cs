using System.Threading.Tasks;
using SecureAuthenticator.Core.Interfaces;

namespace SecureAuthenticator.License;

public class MockLicenseClient : ILicenseClient
{
    private bool _isPro = false;
    
    public Task<bool> IsProActiveAsync()
    {
        // For testing, default to free tier (false)
        return Task.FromResult(_isPro);
    }

    public Task<bool> ActivateProAsync(string licenseKey)
    {
        if (licenseKey == "PRO-TEST-KEY")
        {
            _isPro = true;
            return Task.FromResult(true);
        }
        return Task.FromResult(false);
    }
}
