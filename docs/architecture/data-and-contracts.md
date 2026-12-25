# Data Schemas & Interface Contracts (EGM Phase 3)

> **Governance Mode**: EGM Mode B — Phase 3  
> **Status**: Converged (Phase 5) — Ready for Phase 6 Roadmap & Phase 8 Execution

---

## 1. Vault v2 SQLite Storage Contract

Table: `SecureVault` (single row, `Id = 1`):

```sql
CREATE TABLE IF NOT EXISTS SecureVault (
    Id INTEGER PRIMARY KEY CHECK(Id=1),
    Header TEXT NOT NULL,
    Payload TEXT NOT NULL
);
```

- **`Header`** (`VaultHeader`, `[JsonRequired]` on all fields):
  - `Version = 2`, `Kdf = "Argon2id"`, `MemoryKiB = 65536`, `Iterations = 3`, `Parallelism = 4`
  - `Salt`: Base64 (32 bytes for new/rotated vaults; 16 bytes accepted for migrated legacy vaults)
  - `WrappedKey`: AES-256-GCM envelope encrypting Base64(32-byte random Vault key) using KEK
- **`Payload`**: AES-256-GCM envelope encrypting JSON array of `EntryRecordDto` using Vault key.
- **AES-GCM Envelope**: `Base64(nonce[12] || tag[16] || ciphertext)`.
- **Transaction Policy**: Every write uses `BEGIN IMMEDIATE`, `DefaultTimeout = 5`s, validates all entries & `CapacityLimits` before commit, and re-checks lock generation before `COMMIT`.

---

## 2. Strict Persistence DTO Contract (`ADR-002` / `REQ-FIX-002`)

To prevent silent default substitution when `Algorithm`, `Digits`, or `Period` are omitted in Vault v2 or `.sav` v1 payloads (`A03`), persistence serialization uses a dedicated strict DTO (`EntryRecordDto`) rather than deserializing directly into `AuthenticatorEntry`:

```csharp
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
}
```

> [!NOTE]
> **Strictness & Backward Compatibility (`GF-008`)**:
> - Both `EntryRecordDto` (Vault v2, all 10 properties `[JsonRequired]`) and `BackupEntryDto` (`.sav` v1, optional `int Id`, remaining 9 properties `[JsonRequired]`) live in `SecureAuthenticator.Core.Models` and carry `[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]` (as do `VaultHeader` and `BackupEnvelope`).
> - Explicit non-null guards throw `FormatException` on JSON `null` values for `Issuer`, `AccountName`, `Secret`, `Algorithm`, `Salt`, `WrappedKey`, and `Payload`.
> - All Vault v2 and `.sav` v1 write paths serialize via DTOs and clear `dto.Secret = ""` in `finally`.
> - Existing v0.2.0/v0.2.1 Vault v2 files and `.sav` v1 backups always emit all 10 properties and remain 100% compatible. Legacy prototype DB migration (`Configs`/`Entries`), `XiaoruiBackup`, and CSV/TSV import remain outside these strict DTOs.

---

## 3. Unified Capacity Contract (`CapacityLimits`)

Preserved from commit `65aff1c` (no breaking changes):

| Constant | Value | Scope |
| :--- | :--- | :--- |
| `MaximumEntries` | `10,000` | Max total entries per vault/backup (Free tier enforces `10` on add/import) |
| `MaximumFieldLength` | `256` chars | `Issuer`, `AccountName` |
| `MaximumSecretLength` | `2,048` chars | Base32 secret (~1,280 raw bytes) |
| `MaximumJsonCharacters` | `48 Mi` chars | Plaintext JSON payload |
| `MaximumEncryptedEnvelopeCharacters` | `64 Mi` chars | Base64 AES-GCM envelope |
| `MaximumFileBytes` | `65 MiB` | Physical `.sav` / `.csv` / `.tsv` / `.json` import & export file cap (`StrictJson.Parse` accepts `maxLength = MaximumFileBytes` for outer `.sav` envelope per `GF-004`) |

---

## 4. Browser IPC Wire Contract

- **Transport**: Chrome/Edge/Firefox Native Messaging (stdin/stdout, 4-byte little-endian length prefix) ↔ `SecureAuthenticator.BrowserHost.exe` ↔ Windows Named Pipe `SecureAuthenticator-<SHA256(DOMAIN\USER)[..24]>` (`PipeOptions.CurrentUserOnly`).
- **Frame Cap**: `BrowserProtocol.MaximumMessageBytes = 65536` (64 KiB).
- **Allowed Methods**: `ping`, `get_status`, `add_otp` (URI must start with `otpauth://totp/`, ≤ 8192 chars).
- **Error Codes**: `UNSUPPORTED_METHOD`, `INVALID_REQUEST`, `DESKTOP_UNAVAILABLE`, `VAULT_LOCKED`, `BUSY`, `CANCELLED`.
- **Extension Permissions (`extension/manifest.json`)**: `["nativeMessaging", "activeTab"]` (`"scripting"` removed per `REQ-FIX-008` / `OQ-006`).

---

## 5. Testable Seams for Phase 8 Verification

1. **`ClipboardGuard`** (in `SecureAuthenticator.Core`):
   - Constructor accepts `Func<long> getTickMs`, `Func<uint> getSequence`, `Action clearClipboard`, `Action<int> sleepMs` (synchronous, default `Thread.Sleep`).
   - Internal explicit `bool _owned` flag (avoids `0` sequence collision).
   - Methods: `RecordCopy(long ttlMs = 30_000)`, `ClearIfExpired()`, `ClearOnLock()` (single non-blocking attempt; keeps `_owned = true` on contention for `Tick()` retry), `ClearOnClose(int maxRetries = 3, int retryDelayMs = 50)` (synchronous bounded retry; stops immediately if sequence changes mid-retry).
2. **`AppPreferences`** (relocated to `SecureAuthenticator.Core/AppPreferences.cs` per `GF-003`):
   - Methods: `Load(string? pathOverride = null)`, `Save(string? pathOverride = null)`, `Clone()`.
   - Writes to unique temp file `path + "." + Guid.NewGuid().ToString("N") + ".tmp"` and atomically replaces target, with `try { File.Delete(temp); } catch { }` cleanup in `finally`.
