using System.Collections.ObjectModel;
using System.Security.Cryptography;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using SecureAuthenticator.Backup;
using SecureAuthenticator.Core;
using SecureAuthenticator.Core.Models;
using SecureAuthenticator.Totp;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.System;

namespace SecureAuthenticator_WinUI;

public sealed partial class MainWindow : Window
{
    public ObservableCollection<EntryRow> Rows { get; } = [];
    private List<EntryRow> _all = [];
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _setup, _busy;
    private int _session;
    private CancellationTokenSource _sessionCts = new();
    private long _statusExpiresAt;
    private ContentDialog? _dialog;
    private readonly IntPtr _hwnd;
    private readonly NativeSecurity _security;
    private readonly BrowserBridge _bridge;
    private readonly ClipboardGuard _clipboard;
    private AppPreferences _preferences = AppPreferences.Load();

    public MainWindow()
    {
        InitializeComponent();
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1000, 780));
        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        _clipboard = new ClipboardGuard(() => Environment.TickCount64, () => NativeSecurity.ClipboardSequence, Clipboard.Clear);
        // Zero Vault key synchronously in WndProc; dispatch WinRT/UI cleanup safely to DispatcherQueue.
        _security = new NativeSecurity(_hwnd, () =>
        {
            App.Vault.Lock();
            DispatcherQueue.TryEnqueue(LockVault);
        });
        _bridge = new BrowserBridge(HandleBrowser);
        Root.RequestedTheme = (ElementTheme)_preferences.Theme;
        Root.Loaded += async (_, _) => await Run(Initialize);
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        Closed += (_, _) =>
        {
            _timer.Stop();
            LockVault();
            _clipboard.ClearOnClose(3, 50);
            _security.Dispose();
            _bridge.Dispose();
            _sessionCts.Dispose();
        };
    }

    private Task<BrowserResponse> HandleBrowser(BrowserRequest request, CancellationToken cancellationToken)
    {
        var done = new TaskCompletionSource<BrowserResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!DispatcherQueue.TryEnqueue(async () =>
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (request.Method is "ping" or "get_status")
                { done.TrySetResult(new(request.Id, true, App.Vault.IsUnlocked ? "unlocked" : "locked")); return; }
                if (!App.Vault.IsUnlocked) { done.TrySetResult(new(request.Id, false, Error: "VAULT_LOCKED")); return; }
                if (_busy) { done.TrySetResult(new(request.Id, false, Error: "BUSY")); return; }
                if (request.Method != "add_otp" || request.Uri == null) { done.TrySetResult(new(request.Id, false, Error: "UNSUPPORTED_METHOD")); return; }
                int before = _all.Count;
                var model = OtpAuthParser.Parse(request.Uri);
                Activate();
                try { await Run(() => EditEntry(imported: model, cancellationToken: cancellationToken)); }
                finally { model.Secret = ""; }
                done.TrySetResult(new(request.Id, _all.Count > before, Error: _all.Count > before ? null : "CANCELLED"));
            }
            catch { done.TrySetResult(new(request.Id, false, Error: "INVALID_REQUEST")); }
        })) done.TrySetResult(new(request.Id, false, Error: "DESKTOP_UNAVAILABLE"));
        return done.Task;
    }

    private async Task Initialize()
    {
        await App.Vault.InitializeAsync();
        _setup = !await App.Vault.HasVaultAsync();
        LockHeading.Text = _setup ? "创建你的保险库" : "欢迎回来";
        LockHint.Text = _setup ? "设置至少 12 个字符的主密码，保护你的账号。" : "输入主密码，解锁本地验证码。";
        ConfirmPassword.Visibility = _setup ? Visibility.Visible : Visibility.Collapsed;
        UnlockButton.Content = _setup ? "创建保险库" : "解锁";
        UnlockButton.IsEnabled = true;
        Password.Focus(FocusState.Programmatic);
    }

    private async Task Run(Func<Task> action)
    {
        if (_busy) return;
        int session = _session;
        _busy = true; BusyRing.IsActive = true; UnlockButton.IsEnabled = false; VaultPanel.IsHitTestVisible = false;
        try { await action(); }
        catch (OperationCanceledException) { /* Suppress cancellation caused by lock or window close. */ }
        catch (CryptographicException)
        {
            if (session == _session) Show("密码错误或加密文件已损坏。", InfoBarSeverity.Error);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or InvalidOperationException)
        {
            if (session == _session) Show(ex.Message, InfoBarSeverity.Error);
        }
        catch (Exception)
        {
            if (session == _session) Show("操作失败。请检查文件权限、可用空间和文件格式，再重试。", InfoBarSeverity.Error);
        }
        finally
        {
            _busy = false; BusyRing.IsActive = false; UnlockButton.IsEnabled = true; VaultPanel.IsHitTestVisible = true;
        }
    }

    private void Show(string message, InfoBarSeverity severity = InfoBarSeverity.Success)
    {
        StatusBar.Message = message;
        StatusBar.Severity = severity;
        StatusBar.IsOpen = true;
        _statusExpiresAt = Environment.TickCount64 + (severity == InfoBarSeverity.Success ? 4000 : 8000);
    }

    private async void Unlock_Click(object sender, RoutedEventArgs e) => await Run(async () =>
    {
        int session = _session;
        string password = Password.Password;
        try
        {
            if (_setup)
            {
                if (password != ConfirmPassword.Password) throw new ArgumentException("两次输入的密码不一致。");
                await App.Vault.SetupVaultAsync(password);
            }
            else if (!await App.Vault.UnlockAsync(password))
            {
                if (session == _session) Show("密码不正确，或解锁已取消。", InfoBarSeverity.Error);
                return;
            }
            if (session != _session) { App.Vault.Lock(); return; }
            _setup = false;
            LockPanel.Visibility = Visibility.Collapsed; VaultPanel.Visibility = Visibility.Visible; LockButton.Visibility = Visibility.Visible;
            StatusBar.IsOpen = false; SearchBox.Text = "";
            await Reload();
        }
        finally { Password.Password = ""; ConfirmPassword.Password = ""; }
    });

    private void Password_KeyDown(object sender, KeyRoutedEventArgs e)
    { if (e.Key == VirtualKey.Enter && !_busy) Unlock_Click(sender, e); }

    private async Task<bool> Reload()
    {
        int session = _session;
        var entries = (await App.Vault.GetEntriesAsync()).ToList();
        if (session != _session || !App.Vault.IsUnlocked)
        {
            foreach (var entry in entries) entry.Secret = "";
            return false;
        }
        ClearRows();
        foreach (var entry in entries) _all.Add(new EntryRow(entry));
        ApplyFilter();
        return true;
    }

    private void ClearRows() { foreach (var row in _all) row.Clear(); _all.Clear(); Rows.Clear(); }

    private void ApplyFilter()
    {
        Rows.Clear();
        foreach (var row in _all.Where(r => (r.Issuer + " " + r.Account).Contains(SearchBox.Text.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => r.Model.Favorite).ThenBy(r => r.Issuer))
            Rows.Add(row);
        CountLabel.Text = $"{_all.Count} / 10 · Free";
        EmptyLabel.Text = _all.Count == 0 ? "还没有账号。添加第一个验证器，或恢复加密备份。" : "没有匹配的账号。";
        EmptyLabel.Visibility = Rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Search_Changed(object sender, TextChangedEventArgs e) { if (CountLabel != null) ApplyFilter(); }
    private void Lock_Click(object sender, RoutedEventArgs e) => LockVault();

    private void LockVault()
    {
        _session++;
        var oldCts = _sessionCts;
        _sessionCts = new CancellationTokenSource();
        try { oldCts.Cancel(); }
        catch (ObjectDisposedException) { }
        finally { oldCts.Dispose(); }

        StatusBar.IsOpen = false;
        _dialog?.Hide();
        App.Vault.Lock();
        ClearRows();
        Password.Password = ""; ConfirmPassword.Password = "";
        VaultPanel.Visibility = Visibility.Collapsed; LockPanel.Visibility = Visibility.Visible; LockButton.Visibility = Visibility.Collapsed;
        LockHeading.Text = _setup ? "创建你的保险库" : "保险库已锁定";
        UnlockButton.Content = _setup ? "创建保险库" : "解锁";
        ConfirmPassword.Visibility = _setup ? Visibility.Visible : Visibility.Collapsed;
        _clipboard.ClearOnLock();
    }

    private void Tick()
    {
        if (StatusBar.IsOpen && Environment.TickCount64 >= _statusExpiresAt) StatusBar.IsOpen = false;
        if (App.Vault.IsUnlocked && _preferences.AutoLockMinutes > 0 &&
            NativeSecurity.IdleMilliseconds >= _preferences.AutoLockMinutes * 60000L) LockVault();
        if (App.Vault.IsUnlocked)
        {
            try { foreach (var row in _all) row.Refresh(); }
            catch { LockVault(); Show("验证码数据异常，保险库已锁定。", InfoBarSeverity.Error); }
        }
        _clipboard.ClearIfExpired();
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (!App.Vault.IsUnlocked || sender is not Button { Tag: EntryRow row }) return;
        try
        {
            row.Refresh(force: true);
            var package = new DataPackage(); package.SetText(row.Code.Replace(" ", ""));
            if (!Clipboard.SetContentWithOptions(package, new ClipboardContentOptions { IsAllowedInHistory = false, IsRoamable = false }))
                throw new InvalidOperationException();
            _clipboard.RecordCopy(30_000);
            Show("验证码已复制；30 秒后清除，期间复制的其它内容会保留。");
        }
        catch { Show("暂时无法访问剪贴板，请重试。", InfoBarSeverity.Error); }
    }

    private async Task<ContentDialogResult> Dialog(string title, UIElement content, string primary = "保存", CancellationToken cancellationToken = default)
    {
        if (!App.Vault.IsUnlocked) throw new InvalidOperationException("Vault 已锁定。");
        int session = _session;
        _dialog = new ContentDialog
        {
            XamlRoot = Root.XamlRoot,
            Title = title,
            Content = content,
            PrimaryButtonText = primary,
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
            RequestedTheme = Root.RequestedTheme
        };
        var currentDialog = _dialog;
        using var cancellation = cancellationToken.Register(() => DispatcherQueue.TryEnqueue(() => currentDialog.Hide()));
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await currentDialog.ShowAsync();
            cancellationToken.ThrowIfCancellationRequested();
            if (session != _session || !App.Vault.IsUnlocked) throw new InvalidOperationException("操作已因锁定取消。");
            return result;
        }
        finally { _dialog = null; }
    }

    private static ComboBox Choice(string header, params string[] values)
    {
        var box = new ComboBox { Header = header, HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (string value in values) box.Items.Add(value);
        box.SelectedIndex = 0; return box;
    }

    private async Task EditEntry(EntryRow? row = null, AuthenticatorEntry? imported = null, CancellationToken cancellationToken = default)
    {
        var model = row?.Model.Copy() ?? imported ?? new AuthenticatorEntry();
        var uri = new TextBox { Header = "粘贴 otpauth URI（或填写下方字段）", PlaceholderText = "otpauth://totp/...", MaxLength = 8192 };
        var issuer = new TextBox { Header = "服务名称", Text = model.Issuer, MaxLength = 256 };
        var account = new TextBox { Header = "账号", Text = model.AccountName, MaxLength = 256 };
        var secret = new PasswordBox { Header = "Base32 密钥", Password = model.Secret, MaxLength = 2048 };
        var algorithm = Choice("算法", "SHA1", "SHA256", "SHA512"); algorithm.SelectedItem = model.Algorithm;
        var digits = Choice("位数", "6", "8"); digits.SelectedItem = model.Digits.ToString();
        var period = Choice("周期（秒）", "30", "60"); period.SelectedItem = model.Period.ToString();
        var favorite = new CheckBox { Content = "置顶账号", IsChecked = model.Favorite };
        var panel = new StackPanel { Spacing = 12, MinWidth = 330 };
        if (row == null && imported == null) panel.Children.Add(uri);
        foreach (var child in new UIElement[] { issuer, account, secret, algorithm, digits, period, favorite }) panel.Children.Add(child);
        try
        {
            if (await Dialog(row == null ? "添加验证器" : "编辑验证器", new ScrollViewer { Content = panel, MaxHeight = 480 }, cancellationToken: cancellationToken) != ContentDialogResult.Primary) return;
            cancellationToken.ThrowIfCancellationRequested();
            if (!string.IsNullOrWhiteSpace(uri.Text)) model = OtpAuthParser.Parse(uri.Text);
            else
            {
                model.Issuer = issuer.Text; model.AccountName = account.Text; model.Secret = secret.Password;
                model.Algorithm = (string)algorithm.SelectedItem; model.Digits = int.Parse((string)digits.SelectedItem); model.Period = int.Parse((string)period.SelectedItem);
            }
            model.Favorite = favorite.IsChecked == true;
            OtpAuthParser.Validate(model);
            if (row == null) await App.Vault.AddEntryAsync(model); else await App.Vault.UpdateEntryAsync(model);
            if (await Reload()) Show("账号已保存。");
        }
        finally { uri.Text = ""; secret.Password = ""; model.Secret = ""; }
    }

    private async void Add_Click(object sender, RoutedEventArgs e) => await Run(() => EditEntry());
    private async void Edit_Click(object sender, RoutedEventArgs e) { if (sender is Button { Tag: EntryRow row }) await Run(() => EditEntry(row)); }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: EntryRow row }) return;
        await Run(async () =>
        {
            if (await Dialog("删除账号", new TextBlock { Text = $"删除 {row.Issuer} / {row.Account}？请确认已保存恢复方式。", TextWrapping = TextWrapping.Wrap }, "删除") != ContentDialogResult.Primary) return;
            await App.Vault.DeleteEntryAsync(row.Model.Id); if (await Reload()) Show("账号已删除。");
        });
    }

    private FileOpenPicker OpenPicker(params string[] extensions)
    {
        var picker = new FileOpenPicker(); WinRT.Interop.InitializeWithWindow.Initialize(picker, _hwnd);
        foreach (var extension in extensions) picker.FileTypeFilter.Add(extension);
        return picker;
    }

    private async void Qr_Click(object sender, RoutedEventArgs e) => await Run(async () =>
    {
        int session = _session;
        var sessionToken = _sessionCts.Token;
        var file = await OpenPicker(".png", ".jpg", ".jpeg", ".bmp").PickSingleFileAsync();
        if (file == null || session != _session) return;
        using var stream = await file.OpenReadAsync();
        if (stream.Size > 20 * 1024 * 1024) throw new FormatException("请选择小于 20 MiB 的图片。");
        var decoder = await BitmapDecoder.CreateAsync(stream);
        if ((ulong)decoder.PixelWidth * decoder.PixelHeight > 25_000_000) throw new FormatException("图片尺寸过大。");
        var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, new BitmapTransform(),
            ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);
        var pixels = data.DetachPixelData();
        int width = (int)decoder.OrientedPixelWidth;
        int height = (int)decoder.OrientedPixelHeight;
        string? decodedText = await Task.Run(() =>
        {
            try
            {
                sessionToken.ThrowIfCancellationRequested();
                var reader = new ZXing.BarcodeReaderGeneric { AutoRotate = true, Options = new ZXing.Common.DecodingOptions { TryHarder = true, PossibleFormats = [ZXing.BarcodeFormat.QR_CODE] } };
                return reader.Decode(pixels, width, height, ZXing.RGBLuminanceSource.BitmapFormat.BGRA32)?.Text;
            }
            finally
            {
                // Zero pixel buffer inside the worker's own finally; Task.Run omits sessionToken so pre-start cancel never skips finally.
                CryptographicOperations.ZeroMemory(pixels);
            }
        });
        if (decodedText == null) throw new FormatException("未识别到二维码。请选择清晰的验证器二维码图片。");
        if (session != _session || !App.Vault.IsUnlocked) return;
        await EditEntry(imported: OtpAuthParser.Parse(decodedText), cancellationToken: sessionToken);
    });

    private async Task<string?> BackupPassword(bool confirm)
    {
        var password = new PasswordBox { Header = "独立备份密码" };
        var repeat = new PasswordBox { Header = "确认备份密码" };
        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(new TextBlock { Text = "备份密码可与主密码不同。导入采用合并；重名或超限时整批取消。", TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(password); if (confirm) panel.Children.Add(repeat);
        try
        {
            if (await Dialog(confirm ? "导出加密备份" : "恢复加密备份", panel, "继续") != ContentDialogResult.Primary) return null;
            if (confirm && password.Password != repeat.Password) throw new ArgumentException("两次输入的备份密码不一致。");
            return password.Password;
        }
        finally { password.Password = ""; repeat.Password = ""; }
    }

    private async void Export_Click(object sender, RoutedEventArgs e) => await Run(async () =>
    {
        int session = _session;
        string? password = await BackupPassword(true); if (password == null) return;
        var entries = (await App.Vault.GetEntriesAsync()).ToList();
        string content;
        try { content = await App.Backup.ExportAsync(entries, password); }
        finally { foreach (var entry in entries) entry.Secret = ""; password = null; }
        if (session != _session || !App.Vault.IsUnlocked) return;
        var picker = new FileSavePicker { SuggestedFileName = $"SecureAuthenticator-{DateTime.Now:yyyy-MM-dd}" };
        picker.FileTypeChoices.Add("加密备份", new List<string> { ".sav" });
        WinRT.Interop.InitializeWithWindow.Initialize(picker, _hwnd);
        var file = await picker.PickSaveFileAsync();
        if (file == null || session != _session || !App.Vault.IsUnlocked) return;
        // Replace only after a complete encrypted file has been written successfully.
        string temp = file.Path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { await File.WriteAllTextAsync(temp, content); File.Move(temp, file.Path, true); }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); }
            catch { /* Never mask primary export error. */ }
        }
        Show("加密备份已导出，请妥善保管备份密码。");
    });

    private async void Import_Click(object sender, RoutedEventArgs e) => await Run(async () =>
    {
        int session = _session;
        var sessionToken = _sessionCts.Token;
        var file = await OpenPicker(".csv", ".tsv", ".sav", ".json").PickSingleFileAsync();
        if (file == null || session != _session) return;
        using var stream = await file.OpenStreamForReadAsync();
        string content = await ImportFile.ReadAsync(stream, sessionToken);
        if (session != _session || !App.Vault.IsUnlocked) return;
        IReadOnlyList<AuthenticatorEntry> entries;
        int skipped = 0;
        if (file.FileType.Equals(".csv", StringComparison.OrdinalIgnoreCase) || file.FileType.Equals(".tsv", StringComparison.OrdinalIgnoreCase))
        {
            var result = await Task.Run(() => CsvImportService.Parse(content, sessionToken), sessionToken);
            entries = result.Entries; skipped = result.SkippedRows;
        }
        else
        {
            string? password = await BackupPassword(false); if (password == null) return;
            try { entries = await App.Backup.ImportAsync(content, password); }
            finally { password = null; }
        }
        content = "";
        try
        {
            if (session != _session || !App.Vault.IsUnlocked) return;
            string preview = $"将合并 {entries.Count} 个账号；跳过 {skipped} 条不含 TOTP 的密码记录。重名或超过 Free 版 10 个账号上限时整批取消。\n\n" +
                string.Join("\n", entries.Take(20).Select(e => $"{e.Issuer} / {e.AccountName} · {e.Algorithm} · {e.Digits} 位 · {e.Period} 秒")) +
                (entries.Count > 20 ? "\n……仅显示前 20 个账号。" : "");
            if (await Dialog("确认导入", new ScrollViewer { MaxHeight = 400, Content = new TextBlock { Text = preview, TextWrapping = TextWrapping.Wrap } }, "导入", sessionToken) != ContentDialogResult.Primary) return;
            await App.Vault.ImportEntriesAsync(entries); if (await Reload()) Show($"已导入 {entries.Count} 个账号。");
        }
        finally { foreach (var entry in entries) entry.Secret = ""; }
    });

    private async void Settings_Click(object sender, RoutedEventArgs e) => await Run(async () =>
    {
        int session = _session;
        var theme = Choice("外观", "跟随系统", "浅色", "深色"); theme.SelectedIndex = _preferences.Theme;
        var idle = Choice("系统无操作后锁定", "1 分钟", "5 分钟", "15 分钟", "30 分钟", "从不");
        int[] minutes = [1, 5, 15, 30, 0]; idle.SelectedIndex = Array.IndexOf(minutes, _preferences.AutoLockMinutes);
        var old = new PasswordBox { Header = "当前主密码（仅修改密码时填写）" };
        var next = new PasswordBox { Header = "新主密码（至少 12 个字符）" };
        var repeat = new PasswordBox { Header = "确认新主密码" };
        var panel = new StackPanel { Spacing = 12, MinWidth = 340 };
        foreach (var child in new UIElement[] { theme, idle, old, next, repeat,
            new TextBox { Header = "当前数据库位置", Text = AppPaths.VaultPath, IsReadOnly = true, TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = "账号与密钥以 AES-256-GCM 加密保存；解锁后会在内存中解密。主密码不会保存。", TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = "Windows 锁屏时始终锁定。选择“从不”会让闲置时的保险库保持解锁。验证码复制 30 秒后自动清除。", TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = "当前版本：Free（10 个账号）。激活尚未接入。", TextWrapping = TextWrapping.Wrap } }) panel.Children.Add(child);
        try
        {
            if (await Dialog("安全与外观", new ScrollViewer { Content = panel, MaxHeight = 480 }) != ContentDialogResult.Primary) return;
            bool passwordChanged = false;
            if (next.Password.Length > 0)
            {
                if (next.Password != repeat.Password) throw new ArgumentException("新密码不一致。");
                if (!await App.Vault.ChangeMasterPasswordAsync(old.Password, next.Password)) throw new ArgumentException("当前主密码错误。");
                old.Password = ""; next.Password = ""; repeat.Password = "";
                passwordChanged = true;
            }
            if (session != _session || !App.Vault.IsUnlocked) return;
            var candidate = _preferences.Clone();
            candidate.Theme = theme.SelectedIndex;
            candidate.AutoLockMinutes = minutes[idle.SelectedIndex];
            try
            {
                candidate.Save();
                _preferences = candidate;
                Root.RequestedTheme = (ElementTheme)_preferences.Theme;
                Show(passwordChanged ? "主密码与设置已保存。" : "设置已保存。");
            }
            catch (Exception) when (passwordChanged)
            {
                Show("主密码已更新，但外观与自动锁定设置保存失败。", InfoBarSeverity.Warning);
            }
        }
        finally { old.Password = ""; next.Password = ""; repeat.Password = ""; }
    });
}
