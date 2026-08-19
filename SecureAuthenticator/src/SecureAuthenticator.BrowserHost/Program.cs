using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using SecureAuthenticator.Core.Interfaces;
using SecureAuthenticator.Crypto;
using SecureAuthenticator.License;
using SecureAuthenticator.Totp;
using SecureAuthenticator.Vault;

namespace SecureAuthenticator.BrowserHost;

class Program
{
    static async Task Main(string[] args)
    {
        var services = new ServiceCollection();
        
        services.AddSingleton<ICryptoService, CryptoService>();
        services.AddSingleton<IVaultService, VaultService>();
        services.AddSingleton<ITotpGenerator, TotpGenerator>();
        services.AddSingleton<ILicenseClient, MockLicenseClient>();

        var serviceProvider = services.BuildServiceProvider();
        var vaultService = serviceProvider.GetRequiredService<IVaultService>();
        var totpGenerator = serviceProvider.GetRequiredService<ITotpGenerator>();
        var cryptoService = serviceProvider.GetRequiredService<ICryptoService>();

        await vaultService.InitializeAsync();

        using var stdin = Console.OpenStandardInput();
        using var stdout = Console.OpenStandardOutput();

        while (true)
        {
            var lengthBytes = new byte[4];
            var bytesRead = await stdin.ReadAsync(lengthBytes, 0, 4);
            if (bytesRead == 0) break; // Connection closed

            var length = BitConverter.ToInt32(lengthBytes, 0);
            var messageBytes = new byte[length];
            await stdin.ReadAsync(messageBytes, 0, length);
            
            var requestJson = Encoding.UTF8.GetString(messageBytes);
            
            var response = await ProcessMessage(requestJson, vaultService, totpGenerator, cryptoService);
            
            var responseBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(response));
            var responseLengthBytes = BitConverter.GetBytes(responseBytes.Length);
            
            await stdout.WriteAsync(responseLengthBytes, 0, 4);
            await stdout.WriteAsync(responseBytes, 0, responseBytes.Length);
            await stdout.FlushAsync();
        }
    }

    static async Task<object> ProcessMessage(string json, IVaultService vaultService, ITotpGenerator totpGenerator, ICryptoService cryptoService)
    {
        try
        {
            var request = JsonSerializer.Deserialize<NativeMessageRequest>(json);
            
            if (request?.Command == "ping")
            {
                return new { success = true, status = await vaultService.HasVaultAsync() ? "locked" : "uninitialized" };
            }

            if (request?.Command == "status")
            {
                var isLocked = vaultService.GetEncryptionKey() == null;
                return new { success = true, isLocked = isLocked };
            }

            // Commands that require unlocked vault
            var key = vaultService.GetEncryptionKey();
            if (key == null)
            {
                return new { success = false, error = "Vault is locked." };
            }

            if (request?.Command == "get_codes")
            {
                var entries = await vaultService.GetEntriesAsync();
                var result = new System.Collections.Generic.List<object>();
                
                foreach (var entry in entries)
                {
                    try
                    {
                        var secretBase32 = cryptoService.Decrypt(entry.EncryptedSecret, key);
                        var code = totpGenerator.GenerateCode(secretBase32);
                        result.Add(new { issuer = entry.Issuer, accountName = entry.AccountName, code = code });
                    }
                    catch
                    {
                        // Ignore decode errors for individual items
                    }
                }
                
                return new { success = true, codes = result, remainingSeconds = totpGenerator.GetRemainingSeconds() };
            }

            return new { success = false, error = "Unknown command." };
        }
        catch (Exception ex)
        {
            return new { success = false, error = ex.Message };
        }
    }
}

class NativeMessageRequest
{
    public string? Command { get; set; }
}
