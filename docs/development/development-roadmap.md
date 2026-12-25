# Development Roadmap (EGM Phase 6)

> **Governance Mode**: EGM Mode B — Phase 6  
> **Strategy**: Collect all fixes into one clean, ordered execution plan (`M0` → verify → `M1` → verify) in Phase 8.

---

## Execution Dependency Graph

```mermaid
flowchart LR
    T000["TASK-000: .NET SDK Toolchain Gate (OQ-001)"]

    subgraph M0["Milestone M0: Core Reliability & Data Integrity"]
        T001["TASK-001: Core DTOs, StrictJson, AppPreferences, ClipboardGuard"]
        T002["TASK-002: BackupService DTO/65MiB & CsvImportService Cancel"]
        T003["TASK-003: VaultService Worker, CopyKey/TrySetKey, Lock & DTO"]
        T004["TASK-004: WinUI MainWindow, NativeSecurity, BrowserBridge, EntryRow"]
        T005["TASK-005: M0 Automated Regression & Fault-Injection Tests"]
    end

    GateM0{"M0 Verification & Approval Gate"}

    subgraph M1["Milestone M1: Supply Chain, Packaging & Hygiene"]
        T006["TASK-006: Version 0.2.2, NuGetAudit, Extension Manifest/Lock"]
        T007["TASK-007: Installer Fix, Offline Docs & Link Validator"]
        T008["TASK-008: Build.ps1 -RequireNode & CI Hardening (build.yml)"]
        T009["TASK-009: Dead Template, Log & Empty Dir Cleanup"]
    end

    GateM1{"M1 Verification & QA Handoff (Phase 9)"}

    T000 --> T001
    T001 --> T002
    T001 --> T003
    T002 --> T004
    T003 --> T004
    T004 --> T005
    T005 --> GateM0

    GateM0 --> T006
    T006 --> T007
    T006 --> T008
    T007 --> T009
    T008 --> T009
    T009 --> GateM1
```

---

## Execution Sequencing Notes

1. **`TASK-000`** must succeed before any Phase 8 code edits are verified.
2. Within **`M0`**, `TASK-001` establishes all shared `Core` contracts (`EntryRecordDto`, `BackupEntryDto`, `StrictJson`, `AppPreferences`, `ClipboardGuard`), allowing `TASK-002` (`Backup`) and `TASK-003` (`Vault`) to build cleanly without circular dependencies, followed by `TASK-004` (`WinUI`) and `TASK-005` (`Tests`).
3. Within **`M1`**, `TASK-006` sets the single version source (`0.2.2`) and `NuGetAudit` rules first, enabling `TASK-007` (packaging scripts + `installer.iss` + docs) and `TASK-008` (`Build.ps1` + CI) to validate against `0.2.2`, followed by `TASK-009` (repo hygiene cleanup) and full verification.
4. All **`TASK-OPT-*`** items remain outside the main path and will not be scheduled into Phase 8.
