namespace SecureAuthenticator.Core;

/// <summary>
/// 统一定义系统容量预算与各层契约上限，消除读取与写入、物理文件与逻辑载荷之间的不对称。
/// </summary>
public static class CapacityLimits
{
    /// <summary>单库与单备份最大支持的条目总数（Free 限制由 UI / 服务层独立约束）。</summary>
    public const int MaximumEntries = 10000;

    /// <summary>Issuer 与 AccountName 字段的最大字符数。</summary>
    public const int MaximumFieldLength = 256;

    /// <summary>Base32 编码密钥的最大字符数（等价约 1280 字节原始密钥）。</summary>
    public const int MaximumSecretLength = 2048;

    /// <summary>
    /// 明文 JSON 文本长度上限（48 Mi 字符/字节）。
    /// 测算：10000 条满配记录（中文字段 UTF-8 膨胀及 2048 字符密钥）最坏约 37.5 MB，48 MiB 提供充足余量。
    /// </summary>
    public const int MaximumJsonCharacters = 48 * 1024 * 1024;

    /// <summary>
    /// AES-GCM Base64 密文信封长度上限（64 Mi 字符）。
    /// 测算：(48 MiB 明文 + 28 字节 AES-GCM Nonce/Tag) * 4 / 3 约等于 64 Mi 字符。
    /// </summary>
    public const int MaximumEncryptedEnvelopeCharacters = 64 * 1024 * 1024;

    /// <summary>
    /// 物理导入文件流与导出备份文件的最大字节数（65 MiB 字节）。
    /// 测算：64 Mi 字符的 Base64 载荷加上 BackupEnvelope 的 JSON 包装元数据（小于 4 KB）。
    /// 保证所有成功导出的备份文件均可从 ImportFile 入口正常读入。
    /// </summary>
    public const int MaximumFileBytes = 65 * 1024 * 1024;
}
