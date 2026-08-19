using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SecureAuthenticator.Core.Interfaces;
using SecureAuthenticator.Core.Models;

namespace SecureAuthenticator.Vault;

public class VaultService : IVaultService
{
    private readonly string _dbPath;
    private VaultDbContext? _dbContext;
    private readonly ICryptoService _cryptoService;

    private const string CanaryKey = "VaultCanary";
    private const string CanaryPlaintext = "SECURE_AUTHENTICATOR_CANARY";
    private const string SaltKey = "MasterSalt";
    
    private byte[]? _unlockedKey;

    public bool IsUnlocked => _unlockedKey != null;
    
    public byte[]? GetEncryptionKey() => _unlockedKey;

    public VaultService(ICryptoService cryptoService)
    {
        _cryptoService = cryptoService;
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _dbPath = Path.Combine(appData, "SecureAuthenticator", "vault.db");
    }

    public async Task InitializeAsync()
    {
        var dbDir = Path.GetDirectoryName(_dbPath);
        if (dbDir != null && !Directory.Exists(dbDir))
        {
            Directory.CreateDirectory(dbDir);
        }

        var optionsBuilder = new DbContextOptionsBuilder<VaultDbContext>();
        optionsBuilder.UseSqlite($"Data Source={_dbPath}");

        _dbContext = new VaultDbContext(optionsBuilder.Options);
        await _dbContext.Database.EnsureCreatedAsync();
    }

    public async Task<bool> HasVaultAsync()
    {
        if (_dbContext == null) throw new InvalidOperationException("Vault not initialized.");
        var canary = await _dbContext.Configs.FirstOrDefaultAsync(c => c.Key == CanaryKey);
        return canary != null;
    }

    public async Task SetupVaultAsync(string masterPassword)
    {
        if (_dbContext == null) throw new InvalidOperationException("Vault not initialized.");
        if (await HasVaultAsync()) throw new InvalidOperationException("Vault already setup.");

        var (key, salt) = await _cryptoService.DeriveKeyAsync(masterPassword);
        
        var encryptedCanary = _cryptoService.Encrypt(CanaryPlaintext, key);
        var saltBase64 = Convert.ToBase64String(salt);

        _dbContext.Configs.Add(new VaultConfig { Key = CanaryKey, Value = encryptedCanary });
        _dbContext.Configs.Add(new VaultConfig { Key = SaltKey, Value = saltBase64 });
        
        await _dbContext.SaveChangesAsync();
        
        _unlockedKey = key;
    }

    public async Task<bool> UnlockAsync(string masterPassword)
    {
        if (_dbContext == null) throw new InvalidOperationException("Vault not initialized.");

        var canaryConfig = await _dbContext.Configs.FirstOrDefaultAsync(c => c.Key == CanaryKey);
        var saltConfig = await _dbContext.Configs.FirstOrDefaultAsync(c => c.Key == SaltKey);
        
        if (canaryConfig == null || saltConfig == null)
            return false;

        var salt = Convert.FromBase64String(saltConfig.Value);
        var (key, _) = await _cryptoService.DeriveKeyAsync(masterPassword, salt);

        try
        {
            var decrypted = _cryptoService.Decrypt(canaryConfig.Value, key);
            if (decrypted == CanaryPlaintext)
            {
                _unlockedKey = key;
                return true;
            }
        }
        catch
        {
            // Decryption failed
        }
        
        _cryptoService.SecureClear(key);
        return false;
    }

    public async Task<bool> ChangeMasterPasswordAsync(string currentPassword, string newPassword)
    {
        if (_dbContext == null) throw new InvalidOperationException("Vault not initialized.");

        // Verify current password
        var canaryConfig = await _dbContext.Configs.FirstOrDefaultAsync(c => c.Key == CanaryKey);
        var saltConfig = await _dbContext.Configs.FirstOrDefaultAsync(c => c.Key == SaltKey);
        
        if (canaryConfig == null || saltConfig == null)
            return false;

        var currentSalt = Convert.FromBase64String(saltConfig.Value);
        var (currentKey, _) = await _cryptoService.DeriveKeyAsync(currentPassword, currentSalt);

        try
        {
            var decrypted = _cryptoService.Decrypt(canaryConfig.Value, currentKey);
            if (decrypted != CanaryPlaintext)
            {
                _cryptoService.SecureClear(currentKey);
                return false;
            }
        }
        catch
        {
            _cryptoService.SecureClear(currentKey);
            return false;
        }

        // Derive new key and salt
        var (newKey, newSalt) = await _cryptoService.DeriveKeyAsync(newPassword);
        
        // Re-encrypt canary
        var newEncryptedCanary = _cryptoService.Encrypt(CanaryPlaintext, newKey);
        var newSaltBase64 = Convert.ToBase64String(newSalt);

        // Re-encrypt all TOTP entries
        var entries = await _dbContext.Entries.ToListAsync();
        foreach (var entry in entries)
        {
            try
            {
                var secretPlaintext = _cryptoService.Decrypt(entry.EncryptedSecret, currentKey);
                entry.EncryptedSecret = _cryptoService.Encrypt(secretPlaintext, newKey);
            }
            catch
            {
                // If we can't decrypt an entry for some reason, we could potentially lose it.
                // But normally this shouldn't happen if the canary was successful.
                throw new InvalidOperationException($"Failed to decrypt entry {entry.Id} during password change.");
            }
        }

        // Save to DB in a transaction
        using var transaction = await _dbContext.Database.BeginTransactionAsync();
        try
        {
            canaryConfig.Value = newEncryptedCanary;
            saltConfig.Value = newSaltBase64;

            _dbContext.Configs.Update(canaryConfig);
            _dbContext.Configs.Update(saltConfig);
            _dbContext.Entries.UpdateRange(entries);

            await _dbContext.SaveChangesAsync();
            await transaction.CommitAsync();
            
            // Update current unlocked key
            if (_unlockedKey != null)
            {
                _cryptoService.SecureClear(_unlockedKey);
            }
            _unlockedKey = newKey;
            
            _cryptoService.SecureClear(currentKey);
            return true;
        }
        catch
        {
            await transaction.RollbackAsync();
            _cryptoService.SecureClear(newKey);
            _cryptoService.SecureClear(currentKey);
            throw;
        }
    }

    public void Lock()
    {
        if (_unlockedKey != null)
        {
            _cryptoService.SecureClear(_unlockedKey);
            _unlockedKey = null;
        }
    }

    public async Task<IEnumerable<AuthenticatorEntry>> GetEntriesAsync()
    {
        if (_dbContext == null) throw new InvalidOperationException("Vault not initialized.");
        return await _dbContext.Entries.ToListAsync();
    }

    public async Task<AuthenticatorEntry> GetEntryAsync(int id)
    {
        if (_dbContext == null) throw new InvalidOperationException("Vault not initialized.");
        var entry = await _dbContext.Entries.FindAsync(id);
        if (entry == null) throw new KeyNotFoundException($"Entry {id} not found.");
        return entry;
    }

    public async Task AddEntryAsync(AuthenticatorEntry entry)
    {
        if (_dbContext == null) throw new InvalidOperationException("Vault not initialized.");
        entry.CreatedAt = DateTime.UtcNow;
        entry.UpdatedAt = DateTime.UtcNow;
        _dbContext.Entries.Add(entry);
        await _dbContext.SaveChangesAsync();
    }

    public async Task UpdateEntryAsync(AuthenticatorEntry entry)
    {
        if (_dbContext == null) throw new InvalidOperationException("Vault not initialized.");
        entry.UpdatedAt = DateTime.UtcNow;
        _dbContext.Entries.Update(entry);
        await _dbContext.SaveChangesAsync();
    }

    public async Task DeleteEntryAsync(int id)
    {
        if (_dbContext == null) throw new InvalidOperationException("Vault not initialized.");
        var entry = await _dbContext.Entries.FindAsync(id);
        if (entry != null)
        {
            _dbContext.Entries.Remove(entry);
            await _dbContext.SaveChangesAsync();
        }
    }
}
