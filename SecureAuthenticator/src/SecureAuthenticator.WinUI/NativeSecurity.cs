using System.Runtime.InteropServices;
namespace SecureAuthenticator_WinUI;
internal sealed class NativeSecurity : IDisposable
{
    private readonly IntPtr _hwnd;
    private readonly SubclassProc _callback;
    public NativeSecurity(IntPtr hwnd, Action onLock)
    {
        _hwnd = hwnd;
        _callback = (h, msg, w, l, id, data) =>
        {
            if (msg == 0x02B1 && w == 7 || msg == 0x0218 && w == 4) onLock(); // WTS_SESSION_LOCK / PBT_APMSUSPEND
            return DefSubclassProc(h, msg, w, l);
        };
        if (!SetWindowSubclass(hwnd, _callback, 1, 0))
            throw new InvalidOperationException("无法注册 Windows 锁屏通知。");
        if (!WTSRegisterSessionNotification(hwnd, 0))
        {
            RemoveWindowSubclass(hwnd, _callback, 1);
            throw new InvalidOperationException("无法注册 Windows 锁屏通知。");
        }
    }
    public static uint ClipboardSequence => GetClipboardSequenceNumber();
    public static uint IdleMilliseconds
    {
        get
        {
            var info = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
            return GetLastInputInfo(ref info) ? unchecked((uint)Environment.TickCount - info.Time) : uint.MaxValue;
        }
    }
    public void Dispose() { WTSUnRegisterSessionNotification(_hwnd); RemoveWindowSubclass(_hwnd, _callback, 1); }
    [StructLayout(LayoutKind.Sequential)] private struct LastInputInfo { public uint Size; public uint Time; }
    private delegate IntPtr SubclassProc(IntPtr hwnd, uint msg, nuint wparam, nint lparam, nuint id, nuint data);
    [DllImport("comctl32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetWindowSubclass(IntPtr h, SubclassProc p, nuint id, nuint data);
    [DllImport("comctl32.dll")] private static extern IntPtr DefSubclassProc(IntPtr h, uint m, nuint w, nint l);
    [DllImport("comctl32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool RemoveWindowSubclass(IntPtr h, SubclassProc p, nuint id);
    [DllImport("wtsapi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool WTSRegisterSessionNotification(IntPtr h, uint flags);
    [DllImport("wtsapi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool WTSUnRegisterSessionNotification(IntPtr h);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetLastInputInfo(ref LastInputInfo info);
    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
}
