# Audit evidence — 2026-09-15

Baseline: 116d9eb6ce7e18b36aaacbd99723383a23f06a7e.

This directory contains synthetic audit probes, not production fixes.
No real database, backup, account, or password is accepted as input.
The probe creates an exact unique temporary directory and removes it when finished.

## Reproduce

From the repository root, with .NET 10 SDK:

```powershell
dotnet build audit/2026-09-15/Probe/Probe.csproj -c Release
dotnet audit/2026-09-15/Probe/bin/Release/net10.0/Probe.dll
```

The probe writes results.json beside its executable.
The recorded result from this audit is probe-results.json.

Expected observations on the baseline:
- A01 export: 2000 valid synthetic entries produce a file larger than the 4 MiB UI limit.
- A03 payload: omitted OTP parameters are silently defaulted to SHA1 / 6 / 30.
- A01 migration: 6000 legacy rows migrate, old rows are cleared, then payload reads fail the size limit.
- A02 busy database: DeleteEntryAsync blocks before returning its Task (~2 seconds with this fixture).

These observations are **findings**, not desired behavior. After remediation, convert them into assertions for the intended safe behavior.

The original regression suite was run separately and passed all 109 checks (regression.txt).
The browser jsQR fixture test also passed.
The main Release solution build passed with zero warnings/errors.
NuGet audit (including transitive dependencies) and extension npm audit both completed without reported vulnerabilities on 2026-09-15.
Audits query advisory databases; they do not establish the absence of unknown vulnerabilities.

Commands used:

```powershell
dotnet build SecureAuthenticator/SecureAuthenticator.slnx -c Release -v minimal
dotnet list SecureAuthenticator/SecureAuthenticator.slnx package --vulnerable --include-transitive --format json
dotnet SecureAuthenticator/tests/SecureAuthenticator.Tests/bin/Release/net10.0/SecureAuthenticator.Tests.dll --qr-fixture SecureAuthenticator/artifacts/audit-qr-fixture.json
node SecureAuthenticator/tests/Verify-Qr.cjs SecureAuthenticator/artifacts/audit-qr-fixture.json
# From SecureAuthenticator/extension:
npm audit --omit=dev --json --ignore-scripts
```

No application source files, personal data, registry settings, or OS clock settings were modified for this audit.
