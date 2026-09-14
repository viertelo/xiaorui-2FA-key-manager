using SecureAuthenticator.Core.Models;
namespace SecureAuthenticator.Core.Interfaces;
public interface IVaultService
{
    Task InitializeAsync();
    Task<bool> HasVaultAsync();
    Task SetupVaultAsync(string masterPassword);
    Task<bool> UnlockAsync(string masterPassword);
    Task<bool> ChangeMasterPasswordAsync(string currentPassword, string newPassword);
    void Lock();
    bool IsUnlocked { get; }
    Task<IEnumerable<AuthenticatorEntry>> GetEntriesAsync();
    Task<AuthenticatorEntry> GetEntryAsync(int id);
    Task AddEntryAsync(AuthenticatorEntry entry);
    Task UpdateEntryAsync(AuthenticatorEntry entry);
    Task DeleteEntryAsync(int id);
    Task ImportEntriesAsync(IEnumerable<AuthenticatorEntry> entries);
}
