namespace SecureAuthenticator.Core;

/// <summary>
/// Monotonic-clock clipboard expiry and ownership guard.
/// Uses explicit ownership tracking alongside Windows clipboard sequence numbers.
/// </summary>
public sealed class ClipboardGuard
{
    private readonly Func<long> _getTickMs;
    private readonly Func<uint> _getSequence;
    private readonly Action _clearClipboard;
    private readonly Action<int> _sleepMs;

    private bool _owned;
    private uint _sequence;
    private long _expiresAtTick;

    public bool IsOwned => _owned;

    public ClipboardGuard(
        Func<long> getTickMs,
        Func<uint> getSequence,
        Action clearClipboard,
        Action<int>? sleepMs = null)
    {
        _getTickMs = getTickMs;
        _getSequence = getSequence;
        _clearClipboard = clearClipboard;
        _sleepMs = sleepMs ?? Thread.Sleep;
    }

    public void RecordCopy(long ttlMs = 30_000)
    {
        _sequence = _getSequence();
        _expiresAtTick = _getTickMs() + ttlMs;
        _owned = true;
    }

    public void ClearIfExpired()
    {
        if (!_owned) return;
        if (_getTickMs() < _expiresAtTick) return;
        TryClearOnce();
    }

    /// <summary>Single non-blocking attempt on lock; expires TTL immediately so next Tick() retries on transient contention.</summary>
    public void ClearOnLock()
    {
        if (!_owned) return;
        _expiresAtTick = _getTickMs();
        TryClearOnce();
    }

    /// <summary>Synchronous bounded retry on window close; aborts immediately if another app replaced clipboard content.</summary>
    public bool ClearOnClose(int maxRetries = 3, int retryDelayMs = 50)
    {
        if (!_owned) return true;
        int attempts = Math.Max(1, maxRetries);
        for (int attempt = 0; attempt < attempts; attempt++)
        {
            if (TryClearOnce()) return true;
            if (!_owned) return true;
            if (attempt + 1 < attempts && retryDelayMs > 0) _sleepMs(retryDelayMs);
        }
        return false;
    }

    private bool TryClearOnce()
    {
        if (!_owned) return true;
        if (_getSequence() != _sequence)
        {
            _owned = false;
            return true;
        }
        try
        {
            _clearClipboard();
            _owned = false;
            return true;
        }
        catch
        {
            // Clipboard may be held by another process; retain _owned for subsequent retry.
            return false;
        }
    }
}
