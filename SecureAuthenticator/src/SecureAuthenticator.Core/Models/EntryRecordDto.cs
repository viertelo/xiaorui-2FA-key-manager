using System.Text.Json.Serialization;

namespace SecureAuthenticator.Core.Models;

/// <summary>Strict Vault v2 persistence DTO. Rejects missing, null, or unmapped properties.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class EntryRecordDto
{
    [JsonRequired] public int Id { get; set; }
    [JsonRequired] public string Issuer { get; set; } = "";
    [JsonRequired] public string AccountName { get; set; } = "";
    [JsonRequired] public string Secret { get; set; } = "";
    [JsonRequired] public string Algorithm { get; set; } = "";
    [JsonRequired] public int Digits { get; set; }
    [JsonRequired] public int Period { get; set; }
    [JsonRequired] public bool Favorite { get; set; }
    [JsonRequired] public DateTime CreatedAt { get; set; }
    [JsonRequired] public DateTime UpdatedAt { get; set; }

    public static EntryRecordDto FromModel(AuthenticatorEntry entry) => new()
    {
        Id = entry.Id,
        Issuer = entry.Issuer,
        AccountName = entry.AccountName,
        Secret = entry.Secret,
        Algorithm = entry.Algorithm,
        Digits = entry.Digits,
        Period = entry.Period,
        Favorite = entry.Favorite,
        CreatedAt = entry.CreatedAt,
        UpdatedAt = entry.UpdatedAt
    };

    public AuthenticatorEntry ToModel()
    {
        if (Issuer is null || AccountName is null || Secret is null || Algorithm is null)
            throw new FormatException("账号数据包含空字段。");
        return new AuthenticatorEntry
        {
            Id = Id,
            Issuer = Issuer,
            AccountName = AccountName,
            Secret = Secret,
            Algorithm = Algorithm,
            Digits = Digits,
            Period = Period,
            Favorite = Favorite,
            CreatedAt = CreatedAt,
            UpdatedAt = UpdatedAt
        };
    }

    public void ClearSecret() => Secret = "";
}

/// <summary>Strict .sav v1 backup DTO. Id is optional (reassigned on merge); all other fields are required and non-null.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class BackupEntryDto
{
    public int Id { get; set; }
    [JsonRequired] public string Issuer { get; set; } = "";
    [JsonRequired] public string AccountName { get; set; } = "";
    [JsonRequired] public string Secret { get; set; } = "";
    [JsonRequired] public string Algorithm { get; set; } = "";
    [JsonRequired] public int Digits { get; set; }
    [JsonRequired] public int Period { get; set; }
    [JsonRequired] public bool Favorite { get; set; }
    [JsonRequired] public DateTime CreatedAt { get; set; }
    [JsonRequired] public DateTime UpdatedAt { get; set; }

    public static BackupEntryDto FromModel(AuthenticatorEntry entry) => new()
    {
        Id = entry.Id,
        Issuer = entry.Issuer,
        AccountName = entry.AccountName,
        Secret = entry.Secret,
        Algorithm = entry.Algorithm,
        Digits = entry.Digits,
        Period = entry.Period,
        Favorite = entry.Favorite,
        CreatedAt = entry.CreatedAt,
        UpdatedAt = entry.UpdatedAt
    };

    public AuthenticatorEntry ToModel()
    {
        if (Issuer is null || AccountName is null || Secret is null || Algorithm is null)
            throw new FormatException("备份账号包含空字段。");
        return new AuthenticatorEntry
        {
            Id = Id,
            Issuer = Issuer,
            AccountName = AccountName,
            Secret = Secret,
            Algorithm = Algorithm,
            Digits = Digits,
            Period = Period,
            Favorite = Favorite,
            CreatedAt = CreatedAt,
            UpdatedAt = UpdatedAt
        };
    }

    public void ClearSecret() => Secret = "";
}
