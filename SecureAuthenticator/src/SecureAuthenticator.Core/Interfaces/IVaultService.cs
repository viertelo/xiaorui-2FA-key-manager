using System.Collections.Generic;
using System.Threading.Tasks;
using SecureAuthenticator.Core.Models;

namespace SecureAuthenticator.Core.Interfaces;

public interface IVaultService
{
    Task InitializeAsync();
    
    Task<bool> HasVaultAsync();
    
    Task SetupVaultAsync(string masterPassword);

    Task<bool> UnlockAsync(string masterPassword);
    
    void Lock();
    
    bool IsUnlocked { get; }
    
    byte[]? GetEncryptionKey();

    Task<IEnumerable<AuthenticatorEntry>> GetEntriesAsync();
    Task<AuthenticatorEntry> GetEntryAsync(int id);
    Task AddEntryAsync(AuthenticatorEntry entry);
    Task UpdateEntryAsync(AuthenticatorEntry entry);
    Task DeleteEntryAsync(int id);
}
