# Synthetic interoperability fixture

xiaorui-v1.json contains only a public test seed and a fictitious example.test account.
It was generated on 2026-09-14 by the original xiaorui-2FA-key-managerv2
packages/core/src/services/BackupService.ts createEncryptedBackup implementation,
using hash-wasm Argon2id and Web Crypto AES-GCM.

Password: 测试-interop-password-2026
Entry: Interop Test / synthetic@example.test
Public test seed: JBSWY3DPEHPK3PXP
Parameters: SHA512, 8 digits, 60 seconds, favorite=true.

This is deliberately a checked-in, nonsecret cross-language test vector.
It is unrelated to the user's actual backup and must never be used as a real OTP seed.
