using System;
using System.Collections.Generic;
using SecureAuthenticator.Core.Models;

namespace SecureAuthenticator.Totp;

public static class OtpAuthParser
{
    public static AuthenticatorEntry Parse(string uriString)
    {
        var uri = new Uri(uriString);
        
        if (uri.Scheme != "otpauth")
            throw new ArgumentException("Invalid scheme, must be otpauth");
            
        if (uri.Host != "totp")
            throw new ArgumentException("Only TOTP is supported");
            
        var entry = new AuthenticatorEntry();
        
        string label = Uri.UnescapeDataString(uri.LocalPath.TrimStart('/'));
        
        var query = ParseQuery(uri.Query);
        
        if (!query.TryGetValue("secret", out string? secret) || string.IsNullOrEmpty(secret))
        {
            throw new ArgumentException("Missing secret");
        }
        
        query.TryGetValue("issuer", out string? issuer);
        issuer ??= string.Empty;
        
        if (label.Contains(':'))
        {
            var parts = label.Split(':', 2);
            if (string.IsNullOrEmpty(issuer))
            {
                issuer = parts[0].Trim();
            }
            entry.AccountName = parts[1].Trim();
        }
        else
        {
            entry.AccountName = label.Trim();
        }
        
        entry.Issuer = issuer;
        
        // EncryptedSecret temporarily holds the plaintext secret base32 here.
        // It's up to the caller to encrypt it before storing it.
        entry.EncryptedSecret = secret; 
        
        return entry;
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(query)) return dict;
        
        if (query.StartsWith("?")) query = query.Substring(1);
        
        var pairs = query.Split('&');
        foreach (var pair in pairs)
        {
            var kv = pair.Split('=', 2);
            if (kv.Length == 2)
            {
                var key = Uri.UnescapeDataString(kv[0]);
                var val = Uri.UnescapeDataString(kv[1]);
                dict[key] = val;
            }
        }
        return dict;
    }
}
