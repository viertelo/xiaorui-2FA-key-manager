# ADR-002: Strict `[JsonRequired]` Persistence DTO for Vault v2 and `.sav` v1 Backups

- **Status**: `Accepted / Implemented (v0.2.2)` (Converged after Phase 4 Goldfish Review: `GF-004`, `GF-008`)
- **Date**: 2026-12-25
- **Addresses**: `REQ-FIX-002` (`A03`), `TD-002`, `RISK-003`, `GF-004`, `GF-008`

## Context

`VaultService` and `BackupService` currently deserialize encrypted JSON directly into `AuthenticatorEntry`, whose C# property initializers default `Algorithm = "SHA1"`, `Digits = 6`, `Period = 30`. Additionally:
1. `[JsonRequired]` in `System.Text.Json` verifies property presence only, not non-null values (`"Algorithm": null` or `"Salt": null` bypasses `[JsonRequired]` and triggers `NullReferenceException`/`ArgumentNullException`).
2. `BackupService.ImportAsync` passes the outer `.sav` JSON (up to `65 MiB`) into `StrictJson.Parse(content)` which hardcodes `48 Mi` chars (`GF-004`), breaking valid 48–65 MiB backups.

## Decision

1. **Strict Persistence DTOs in `SecureAuthenticator.Core.Models` (`GF-008`)**:
   - Define `EntryRecordDto` (for Vault v2: `[JsonRequired]` on all 10 properties: `Id`, `Issuer`, `AccountName`, `Secret`, `Algorithm`, `Digits`, `Period`, `Favorite`, `CreatedAt`, `UpdatedAt`) and `BackupEntryDto` (for `.sav` v1: optional `public int Id { get; set; }`, `[JsonRequired]` on the remaining 9 properties).
   - Apply `[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]` to `EntryRecordDto`, `BackupEntryDto`, `VaultHeader`, and `BackupEnvelope`.
   - Enforce explicit non-null string checks during DTO-to-model mapping (`Issuer`, `AccountName`, `Secret`, `Algorithm`) and in `VaultHeader.Validate()` / `BackupEnvelope` (`Salt`, `WrappedKey`, `Payload`), throwing `FormatException` (never raw `NullReferenceException`/`ArgumentNullException`).
2. **Write-Path Enforcement & Secret Cleanup (`GF-008`)**:
   - All Vault v2 write paths (`Migrate`, `ChangeMasterPasswordAsync`, `Modify`) and `.sav` v1 `BackupService.ExportAsync` must serialize via `EntryRecordDto` / `BackupEntryDto` and clear `dto.Secret = ""` in `finally` blocks on both read and write paths.
   - Keep default parameter filling (`SHA1`/`6`/`30`) strictly isolated to legacy prototype DB migration (`VaultService.Migrate`) and CSV/TSV import (`CsvImportService`); `XiaoruiBackup` retains its existing legacy parser.
3. **Capacity Parity in `StrictJson.Parse` (`GF-004`)**:
   - Extend `StrictJson.Parse(string text, int maxLength = CapacityLimits.MaximumJsonCharacters)`.
   - Pass `CapacityLimits.MaximumFileBytes` when parsing the outer `.sav` `BackupEnvelope` in `BackupService.ImportAsync`, while keeping `CapacityLimits.MaximumJsonCharacters` (`48 Mi`) for the decrypted inner JSON payload.

## Consequences

- **Positive**: Missing, `null`, wrong-type, or unknown properties in v1/v2 payloads are rejected atomically with `FormatException`; valid 48–65 MiB `.sav` exports can be re-imported cleanly.
- **Compatibility**: 100% compatible with existing v0.2.0/v0.2.1 Vault v2 files and `.sav` v1 backups.
- **Trade-off**: Minor mapping boilerplate in `Core`/`Vault`/`Backup`.
