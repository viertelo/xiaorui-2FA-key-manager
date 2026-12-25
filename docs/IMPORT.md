# 导入 CSV 与旧版备份

点击主界面“导入文件”，选择 .csv、.tsv、.sav 或 .json。文件上限 65 MiB。文本支持 UTF-8（可含 BOM）、带 BOM 的 UTF-16 LE/BE。

## CSV

支持逗号、分号、制表符分隔，以及引号内逗号、换行和双引号。首行必须是表头，最多 10000 条记录、128 列。

| 内容 | 可识别列名示例 |
| --- | --- |
| 服务 | issuer / service / provider / name / 服务 / 服务名称 |
| 账号 | account / account_name / username / email / login_username / 账号 / 账户 |
| Base32 密钥 | secret / secret_key / shared_secret / 密钥 |
| URI 或 Base32 TOTP | uri / otpauth / otpauth_uri / totp / login_totp |
| 算法、位数、周期 | algorithm / digits / period，或 算法 / 位数 / 周期 |
| 置顶 | favorite（true 或 1） |

表头大小写及下划线、空格、连字符差异可识别。一个含义只能保留一列，避免歧义。

最小示例（全部为虚构测试数据）：

```csv
issuer,account,secret,algorithm,digits,period
Example,user@example.test,JBSWY3DPEHPK3PXP,SHA1,6,30
```

Bitwarden CSV 的 name、login_username、login_totp 可识别；没有 TOTP 的行跳过并显示数量，登录密码字段不导入。URI 自带的服务、账号和参数优先；显式算法、位数、周期与 URI 冲突会拒绝。只包含登录密码、缺少 TOTP 密钥的 CSV 无法产生验证码。HOTP、Steam、7 位或非 30/60 秒周期目前不支持。此功能不是任意软件私有 CSV 格式的通用转换器。

CSV 作为纯数据解析，不执行公式。CSV 本身通常是明文，原文件不会因导入而被加密或删除；导入后写入保险库的数据会加密。请自行妥善保管原始导出文件。

## 旧版 Xiaorui .sav

兼容 xiaorui-2FA-key-managerv2 的 SECURE_AUTHENTICATOR_BACKUP / version 1：
Argon2id 按原文件参数派生 32 字节密钥，AES-256-GCM 的 nonce、authTag、ciphertext 独立 Base64 字段。

选择文件后在本地应用输入导出时的备份密码。无需把密码发到聊天中。旧参数只用于读取；合并入新库后使用新库的 64 MiB / 3 次 / 4 并行 Argon2id 密钥保护。新导出的备份仍为新版格式，旧软件不能反向读取。

解析限制：KDF 内存 8–256 MiB、迭代 1–10、并行 1–8、16/32 字节盐、12 字节 nonce、16 字节 tag。缺失版本、重复 JSON 字段、错误密码、篡改、非法验证码参数会拒绝。不是官方 2FAS 备份格式支持。

## 确认与合并

导入先预览服务、账号、算法、位数、周期，不显示密钥；最多预览前 20 项。确认后以单次数据库事务合并。服务与账号重名（不区分大小写）或合计超过 Free 版 10 个账号时，整批取消，现有数据不改变。锁屏会取消尚未提交的导入。

已有数据超额时仍可读取、编辑、删除、导出；激活尚未接入。
