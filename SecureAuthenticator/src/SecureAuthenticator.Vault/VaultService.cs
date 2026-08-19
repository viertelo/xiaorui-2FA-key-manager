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
