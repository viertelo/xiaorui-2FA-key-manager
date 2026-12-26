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
using Windows.Storage.Pickers;
using Windows.System;

namespace SecureAuthenticator_WinUI;

public sealed partial class MainWindow : Window
{
    public ObservableCollection<EntryRow> Rows { get; } = [];
    private List<EntryRow> _all = [];
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _setup, _busy, _initialized;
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
        AppText.ApplyLanguage(_preferences.Language);
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1060, 760));
        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        if (File.Exists(iconPath)) AppWindow.SetIcon(iconPath);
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
        ApplyLocalization();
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

    private void ApplyLocalization()
    {
        Title = AppText.AppTitle;
        TitleBarName.Text = AppText.AppTitle;
        TitleBarSubtitle.Text = AppText.AppSubtitle;
        LangSysItem.Text = AppText.Pick("跟随系统", "跟隨系統", "Follow System", "システムに従う");
        LockLangLabel.Text = _preferences.Language switch
        {
            "zh-CN" => "简体中文",
            "zh-TW" => "繁體中文",
            "en-US" => "English",
            "ja-JP" => "日本語",
            _ => AppText.Pick("简体中文", "繁體中文", "English", "日本語")
        };

        Password.Header = AppText.Pick("主密码", "主密碼", "Master Password", "マスターパスワード");
        Password.PlaceholderText = AppText.Pick("输入保险库主密码", "輸入保險庫主密碼", "Enter vault master password", "マスターパスワードを入力");
        ConfirmPassword.Header = AppText.Pick("确认主密码", "確認主密碼", "Confirm Master Password", "マスターパスワード（確認）");
        ConfirmPassword.PlaceholderText = AppText.Pick("再次输入以确认（至少 12 个字符）", "再次輸入以確認（至少 12 個字元）", "Re-enter to confirm (at least 12 characters)", "確認のため再入力（12文字以上）");
        LockFooterNote.Text = AppText.Pick(
            "零云端同步、零遥测上传。主密码无法找回，请定期导出加密备份。",
            "零雲端同步、零遙測上傳。主密碼無法找回，請定期匯出加密備份。",
            "Zero cloud sync, zero telemetry. Master password cannot be recovered—export encrypted backups regularly.",
            "クラウド同期・テレメトリ送信なし。マスターパスワードは復元できないため、定期的に暗号化バックアップを作成してください。");

        WorkspaceHeading.Text = AppText.Pick("我的验证器", "我的驗證器", "My Authenticators", "認証アカウント");
        AddButtonText.Text = AppText.Pick("添加账号", "新增帳號", "Add Account", "追加");
        ImportButtonText.Text = AppText.Pick("导入", "匯入", "Import", "インポート");
        MenuImportQr.Text = AppText.Pick("从二维码图片导入", "從 QR 碼圖片匯入", "Import from QR Image", "QRコード画像からインポート");
        MenuImportFile.Text = AppText.Pick("从文件导入 (CSV / TSV / .sav)", "從檔案匯入 (CSV / TSV / .sav)", "Import from File (CSV / TSV / .sav)", "ファイルからインポート (CSV / TSV / .sav)");
        ExportButtonText.Text = AppText.Pick("备份", "備份", "Backup", "バックアップ");
        ToolTipService.SetToolTip(ExportButton, AppText.Pick("导出加密备份 (.sav)", "匯出加密備份 (.sav)", "Export encrypted backup (.sav)", "暗号化バックアップをエクスポート (.sav)"));
        ToolTipService.SetToolTip(SettingsButton, AppText.Pick("安全、语言与外观设置", "安全、語言與外觀設定", "Security, Language & Appearance", "セキュリティ・言語・外観設定"));
        ToolTipService.SetToolTip(LockButton, AppText.Pick("立即锁定保险库", "立即鎖定保險庫", "Lock Vault Now", "今すぐロック"));
        SearchBox.PlaceholderText = AppText.Pick("搜索服务名称或账号…", "搜尋服務名稱或帳號…", "Search service or account…", "サービス名またはアカウントを検索…");
        FavoriteFilterText.Text = AppText.Pick("仅置顶", "僅釘選", "Pinned", "ピン留め");
        ToolTipService.SetToolTip(FavoriteFilterButton, AppText.Pick("仅显示置顶账号", "僅顯示釘選帳號", "Show pinned accounts only", "ピン留めされたアカウントのみ表示"));
        EmptyAddButton.Content = AppText.Pick("添加第一个账号", "新增第一個帳號", "Add First Account", "最初のアカウントを追加");
        EmptyQrButton.Content = AppText.Pick("二维码图片", "QR 碼圖片", "QR Image", "QR画像");
        EmptyImportButton.Content = AppText.Pick("导入备份 / CSV", "匯入備份 / CSV", "Import Backup / CSV", "バックアップ / CSV");

        if (!_initialized)
        {
            LockHeading.Text = AppText.Pick("正在打开保险库…", "正在開啟保險庫…", "Opening Vault…", "ボールトを開いています…");
            LockHint.Text = AppText.Pick(
                "所有两步验证密钥均使用 AES-256-GCM 离线加密保存在本机。",
                "所有兩步驟驗證金鑰皆使用 AES-256-GCM 離線加密儲存在本機。",
                "All 2FA secrets are encrypted offline on this device using AES-256-GCM.",
                "すべての2段階認証シークレットは AES-256-GCM でローカルに暗号化保存されます。");
            UnlockButton.Content = AppText.Pick("解锁", "解鎖", "Unlock", "ロック解除");
        }
        else
        {
            UpdateLockPrompts(lockedByUser: LockPanel.Visibility == Visibility.Visible && !_setup);
        }

        UpdatePasswordLengthHint();
        if (App.Vault.IsUnlocked) ApplyFilter();
    }

    private void UpdateLockPrompts(bool lockedByUser = false)
    {
        LockHeading.Text = _setup
            ? AppText.Pick("创建你的保险库", "建立您的保險庫", "Create Your Vault", "ボールトを作成")
            : (lockedByUser
                ? AppText.Pick("保险库已锁定", "保險庫已鎖定", "Vault Locked", "ボールトはロック中")
                : AppText.Pick("欢迎回来", "歡迎回來", "Welcome Back", "おかえりなさい"));
        LockHint.Text = _setup
            ? AppText.Pick(
                "设置至少 12 个字符的主密码，保护你的本地账号。",
                "設定至少 12 個字元的主密碼，保護您的本機帳號。",
                "Set a master password of at least 12 characters to protect your local accounts.",
                "12文字以上のマスターパスワードを設定してアカウントを保護します。")
            : AppText.Pick(
                "输入主密码，解锁本地验证码。",
                "輸入主密碼，解鎖本機驗證碼。",
                "Enter your master password to unlock local verification codes.",
                "マスターパスワードを入力して認証コードを表示します。");
        ConfirmPassword.Visibility = _setup ? Visibility.Visible : Visibility.Collapsed;
        PasswordLengthHint.Visibility = _setup ? Visibility.Visible : Visibility.Collapsed;
        UnlockButton.Content = _setup
            ? AppText.Pick("创建保险库", "建立保險庫", "Create Vault", "ボールトを作成")
            : AppText.Pick("解锁", "解鎖", "Unlock", "ロック解除");
    }

    private void Password_Changed(object sender, RoutedEventArgs e) => UpdatePasswordLengthHint();

    private void UpdatePasswordLengthHint()
    {
        if (!_setup) { PasswordLengthHint.Visibility = Visibility.Collapsed; return; }
        int len = Password.Password.Length;
        PasswordLengthHint.Visibility = Visibility.Visible;
        PasswordLengthHint.Text = len >= 12
            ? AppText.Pick($"密码长度：{len} 字符（符合安全要求）", $"密碼長度：{len} 字元（符合安全要求）", $"Length: {len} characters (meets minimum)", $"文字数：{len} 文字（条件を満たしています）")
            : AppText.Pick($"密码长度：{len} / 12 字符", $"密碼長度：{len} / 12 字元", $"Length: {len} / 12 characters", $"文字数：{len} / 12 文字");
    }

    private async void QuickLang_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuFlyoutItem { Tag: string code }) return;
        var candidate = _preferences.Clone();
        candidate.Language = code;
        try { candidate.Save(); _preferences = candidate; }
        catch { _preferences.Language = code; }
        AppText.ApplyLanguage(_preferences.Language);
        ApplyLocalization();
        if (App.Vault.IsUnlocked) await Reload();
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
        _initialized = true;
        UpdateLockPrompts();
        UpdatePasswordLengthHint();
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
            if (session == _session) Show(AppText.Pick("密码错误或加密文件已损坏。", "密碼錯誤或加密檔案已損毀。", "Incorrect password or corrupted encrypted file.", "パスワードが間違っているか、暗号化ファイルが破損しています。"), InfoBarSeverity.Error);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or InvalidOperationException)
        {
            if (session == _session) Show(ex.Message, InfoBarSeverity.Error);
        }
        catch (Exception)
        {
            if (session == _session) Show(AppText.Pick("操作失败。请检查文件权限、可用空间和文件格式，再重试。", "操作失敗。請檢查檔案權限、可用空間與檔案格式後重試。", "Operation failed. Check file permissions, free space, and format, then try again.", "操作に失敗しました。ファイル権限・空き容量・形式を確認して再試行してください。"), InfoBarSeverity.Error);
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
                if (password != ConfirmPassword.Password) throw new ArgumentException(AppText.Pick("两次输入的密码不一致。", "兩次輸入的密碼不一致。", "Passwords do not match.", "パスワードが一致しません。"));
                await App.Vault.SetupVaultAsync(password);
            }
            else if (!await App.Vault.UnlockAsync(password))
            {
                if (session == _session) Show(AppText.Pick("密码不正确，或解锁已取消。", "密碼不正確，或解鎖已取消。", "Incorrect password or unlock cancelled.", "パスワードが正しくないか、ロック解除がキャンセルされました。"), InfoBarSeverity.Error);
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
        bool favoritesOnly = FavoriteFilterButton?.IsChecked == true;
        string query = SearchBox.Text.Trim();
        foreach (var row in _all
            .Where(r => (!favoritesOnly || r.Model.Favorite) &&
                        (r.Issuer + " " + r.Account).Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => r.Model.Favorite).ThenBy(r => r.Issuer, StringComparer.OrdinalIgnoreCase))
            Rows.Add(row);
        CountLabel.Text = favoritesOnly
            ? AppText.Pick($"显示 {Rows.Count} 个置顶账号（共 {_all.Count} 个）", $"顯示 {Rows.Count} 個釘選帳號（共 {_all.Count} 個）", $"Showing {Rows.Count} pinned of {_all.Count} accounts", $"ピン留め {Rows.Count} 件表示（全 {_all.Count} 件）")
            : AppText.Pick($"共 {_all.Count} 个本地加密账号", $"共 {_all.Count} 個本機加密帳號", $"{_all.Count} locally encrypted accounts", $"ローカル暗号化済み {_all.Count} 件");
        EmptyLabel.Text = _all.Count == 0
            ? AppText.Pick("还没有验证器账号", "尚未新增驗證器帳號", "No Authenticator Accounts Yet", "認証アカウントがありません")
            : (favoritesOnly
                ? AppText.Pick("没有置顶的账号", "沒有釘選的帳號", "No Pinned Accounts", "ピン留めされたアカウントがありません")
                : AppText.Pick("没有匹配的账号", "沒有符合的帳號", "No Matching Accounts", "一致するアカウントがありません"));
        EmptyHint.Text = _all.Count == 0
            ? AppText.Pick("点击下方按钮添加第一个 TOTP 验证器，或从二维码图片、CSV 与加密备份导入。", "點擊下方按鈕新增第一個 TOTP 驗證器，或從 QR 碼圖片、CSV 與加密備份匯入。", "Add your first TOTP authenticator below, or import from a QR image, CSV, or encrypted backup.", "下のボタンから最初の TOTP アカウントを追加するか、QR画像・CSV・暗号化バックアップからインポートしてください。")
            : AppText.Pick("尝试清除搜索关键词或切换筛选条件。", "請嘗試清除搜尋關鍵字或切換篩選條件。", "Try clearing your search text or toggling the filter.", "検索キーワードをクリアするか、フィルターを切り替えてみてください。");
        EmptyPanel.Visibility = Rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Search_Changed(object sender, TextChangedEventArgs e) { if (CountLabel != null) ApplyFilter(); }
    private void FavoriteFilter_Click(object sender, RoutedEventArgs e) { if (CountLabel != null) ApplyFilter(); }

    private async void ToggleFavorite_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: EntryRow row }) return;
        await Run(async () =>
        {
            var updated = row.Model.Copy();
            try
            {
                updated.Favorite = !updated.Favorite;
                await App.Vault.UpdateEntryAsync(updated);
                if (await Reload()) Show(updated.Favorite
                    ? AppText.Pick("已置顶账号。", "已釘選帳號。", "Account pinned.", "アカウントをピン留めしました。")
                    : AppText.Pick("已取消置顶。", "已取消釘選。", "Account unpinned.", "ピン留めを解除しました。"));
            }
            finally { updated.Secret = ""; }
        });
    }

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
        UpdateLockPrompts(lockedByUser: true);
        UpdatePasswordLengthHint();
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
            catch { LockVault(); Show(AppText.Pick("验证码数据异常，保险库已锁定。", "驗證碼資料異常，保險庫已鎖定。", "Verification code error; vault locked.", "認証コード生成エラーのためロックしました。"), InfoBarSeverity.Error); }
        }
        _clipboard.ClearIfExpired();
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (!App.Vault.IsUnlocked || sender is not FrameworkElement { Tag: EntryRow row }) return;
        try
        {
            row.Refresh(force: true);
            var package = new DataPackage(); package.SetText(row.Code.Replace(" ", ""));
            if (!Clipboard.SetContentWithOptions(package, new ClipboardContentOptions { IsAllowedInHistory = false, IsRoamable = false }))
                throw new InvalidOperationException();
            _clipboard.RecordCopy(30_000);
            Show(AppText.Pick(
                $"已复制 {row.Issuer} 验证码；30 秒后自动清除，期间复制的其它内容会保留。",
                $"已複製 {row.Issuer} 驗證碼；30 秒後自動清除，期間複製的其他內容會保留。",
                $"Copied {row.Issuer} code; auto-clears in 30s without overwriting newer clipboard content.",
                $"{row.Issuer} のコードをコピーしました（30秒後に自動消去・他のコピー内容は保持）。"));
        }
        catch { Show(AppText.Pick("暂时无法访问剪贴板，请重试。", "暫時無法存取剪貼簿，請重試。", "Unable to access clipboard; please try again.", "クリップボードにアクセスできません。再試行してください。"), InfoBarSeverity.Error); }
    }

    private async Task<ContentDialogResult> Dialog(string title, UIElement content, string? primary = null, CancellationToken cancellationToken = default)
    {
        if (!App.Vault.IsUnlocked) throw new InvalidOperationException(AppText.Pick("Vault 已锁定。", "保險庫已鎖定。", "Vault is locked.", "ボールトはロックされています。"));
        int session = _session;
        _dialog = new ContentDialog
        {
            XamlRoot = Root.XamlRoot,
            Title = title,
            Content = content,
            PrimaryButtonText = primary ?? AppText.Pick("保存", "儲存", "Save", "保存"),
            CloseButtonText = AppText.Pick("取消", "取消", "Cancel", "キャンセル"),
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
            if (session != _session || !App.Vault.IsUnlocked) throw new InvalidOperationException(AppText.Pick("操作已因锁定取消。", "操作已因鎖定取消。", "Operation cancelled due to lock.", "ロックされたため操作がキャンセルされました。"));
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
        var uri = new TextBox { Header = AppText.Pick("粘贴 otpauth URI（或填写下方字段）", "貼上 otpauth URI（或填寫下方欄位）", "Paste otpauth URI (or fill fields below)", "otpauth URI を貼り付け（または下の項目を入力）"), PlaceholderText = "otpauth://totp/...", MaxLength = 8192 };
        var issuer = new TextBox { Header = AppText.Pick("服务名称", "服務名稱", "Service / Issuer", "サービス名"), Text = model.Issuer, MaxLength = 256 };
        var account = new TextBox { Header = AppText.Pick("账号", "帳號", "Account", "アカウント"), Text = model.AccountName, MaxLength = 256 };
        var secret = new PasswordBox { Header = AppText.Pick("Base32 密钥", "Base32 金鑰", "Base32 Secret", "Base32 シークレットキー"), Password = model.Secret, MaxLength = 2048 };
        var algorithm = Choice(AppText.Pick("算法", "演算法", "Algorithm", "アルゴリズム"), "SHA1", "SHA256", "SHA512"); algorithm.SelectedItem = model.Algorithm;
        var digits = Choice(AppText.Pick("位数", "位數", "Digits", "桁数"), "6", "8"); digits.SelectedItem = model.Digits.ToString();
        var period = Choice(AppText.Pick("周期（秒）", "週期（秒）", "Period (seconds)", "更新間隔（秒）"), "30", "60"); period.SelectedItem = model.Period.ToString();
        var favorite = new CheckBox { Content = AppText.Pick("置顶账号", "釘選帳號", "Pin account", "アカウントをピン留め"), IsChecked = model.Favorite };
        var panel = new StackPanel { Spacing = 12, MinWidth = 340 };
        if (row == null && imported == null) panel.Children.Add(uri);
        foreach (var child in new UIElement[] { issuer, account, secret, algorithm, digits, period, favorite }) panel.Children.Add(child);
        try
        {
            string title = row == null
                ? AppText.Pick("添加验证器", "新增驗證器", "Add Authenticator", "認証アカウントを追加")
                : AppText.Pick("编辑验证器", "編輯驗證器", "Edit Authenticator", "認証アカウントを編集");
            if (await Dialog(title, new ScrollViewer { Content = panel, MaxHeight = 480 }, cancellationToken: cancellationToken) != ContentDialogResult.Primary) return;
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
            if (await Reload()) Show(AppText.Pick("账号已保存。", "帳號已儲存。", "Account saved.", "アカウントを保存しました。"));
        }
        finally { uri.Text = ""; secret.Password = ""; model.Secret = ""; }
    }

    private async void Add_Click(object sender, RoutedEventArgs e) => await Run(() => EditEntry());
    private async void Edit_Click(object sender, RoutedEventArgs e) { if (sender is FrameworkElement { Tag: EntryRow row }) await Run(() => EditEntry(row)); }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: EntryRow row }) return;
        await Run(async () =>
        {
            string msg = AppText.Pick(
                $"删除 {row.Issuer} / {row.Account}？请确认已保存恢复方式。",
                $"刪除 {row.Issuer} / {row.Account}？請確認已保存復原方式。",
                $"Delete {row.Issuer} / {row.Account}? Make sure you have a recovery method saved.",
                $"{row.Issuer} / {row.Account} を削除しますか？バックアップやリカバリー手段があることをご確認ください。");
            if (await Dialog(AppText.Pick("删除账号", "刪除帳號", "Delete Account", "アカウントを削除"), new TextBlock { Text = msg, TextWrapping = TextWrapping.Wrap }, AppText.Pick("删除", "刪除", "Delete", "削除")) != ContentDialogResult.Primary) return;
            await App.Vault.DeleteEntryAsync(row.Model.Id);
            if (await Reload()) Show(AppText.Pick("账号已删除。", "帳號已刪除。", "Account deleted.", "アカウントを削除しました。"));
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
        if (stream.Size > 20 * 1024 * 1024) throw new FormatException(AppText.Pick("请选择小于 20 MiB 的图片。", "請選擇小於 20 MiB 的圖片。", "Please select an image smaller than 20 MiB.", "20 MiB 未満の画像を選択してください。"));
        var decoder = await BitmapDecoder.CreateAsync(stream);
        if ((ulong)decoder.PixelWidth * decoder.PixelHeight > 25_000_000) throw new FormatException(AppText.Pick("图片尺寸过大。", "圖片尺寸過大。", "Image dimensions are too large.", "画像の解像度が大きすぎます。"));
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
                CryptographicOperations.ZeroMemory(pixels);
            }
        });
        if (decodedText == null) throw new FormatException(AppText.Pick("未识别到二维码。请选择清晰的验证器二维码图片。", "未辨識到 QR 碼。請選擇清晰的驗證器 QR 碼圖片。", "No QR code found. Please select a clear authenticator QR image.", "QRコードを認識できませんでした。鮮明な画像を選択してください。"));
        if (session != _session || !App.Vault.IsUnlocked) return;
        await EditEntry(imported: OtpAuthParser.Parse(decodedText), cancellationToken: sessionToken);
    });

    private async Task<string?> BackupPassword(bool confirm)
    {
        var password = new PasswordBox { Header = AppText.Pick("独立备份密码", "獨立備份密碼", "Backup Password", "バックアップパスワード") };
        var repeat = new PasswordBox { Header = AppText.Pick("确认备份密码", "確認備份密碼", "Confirm Backup Password", "バックアップパスワード（確認）") };
        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(new TextBlock
        {
            Text = AppText.Pick(
                "备份密码可与主密码不同。导入采用合并；存在重名或超限时整批取消。",
                "備份密碼可與主密碼不同。匯入採用合併；存在重複名稱或超出上限時整批取消。",
                "Backup password can differ from your master password. Imports merge atomically and cancel on duplicates or limit overflow.",
                "バックアップパスワードはマスターパスワードと別に設定できます。インポートは重複や上限超過時に一括キャンセルされます。"),
            TextWrapping = TextWrapping.Wrap
        });
        panel.Children.Add(password); if (confirm) panel.Children.Add(repeat);
        try
        {
            string title = confirm
                ? AppText.Pick("导出加密备份", "匯出加密備份", "Export Encrypted Backup", "暗号化バックアップをエクスポート")
                : AppText.Pick("恢复加密备份", "還原加密備份", "Restore Encrypted Backup", "暗号化バックアップを復元");
            if (await Dialog(title, panel, AppText.Pick("继续", "繼續", "Continue", "続行")) != ContentDialogResult.Primary) return null;
            if (confirm && password.Password != repeat.Password) throw new ArgumentException(AppText.Pick("两次输入的备份密码不一致。", "兩次輸入的備份密碼不一致。", "Backup passwords do not match.", "バックアップパスワードが一致しません。"));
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
        var picker = new FileSavePicker { SuggestedFileName = $"Xiaorui2FAS-{DateTime.Now:yyyy-MM-dd}" };
        picker.FileTypeChoices.Add(AppText.Pick("加密备份", "加密備份", "Encrypted Backup", "暗号化バックアップ"), new List<string> { ".sav" });
        WinRT.Interop.InitializeWithWindow.Initialize(picker, _hwnd);
        var file = await picker.PickSaveFileAsync();
        if (file == null || session != _session || !App.Vault.IsUnlocked) return;
        string temp = file.Path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { await File.WriteAllTextAsync(temp, content); File.Move(temp, file.Path, true); }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); }
            catch { /* Never mask primary export error. */ }
        }
        Show(AppText.Pick("加密备份已导出，请妥善保管备份密码。", "加密備份已匯出，請妥善保管備份密碼。", "Encrypted backup exported. Keep your backup password safe.", "暗号化バックアップをエクスポートしました。パスワードを大切に保管してください。"));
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
            string preview = AppText.Pick(
                $"将合并 {entries.Count} 个账号；跳过 {skipped} 条不含 TOTP 的密码记录。存在重名账号或超出单库 {CapacityLimits.MaximumEntries} 条容量上限时整批取消。\n\n",
                $"將合併 {entries.Count} 個帳號；略過 {skipped} 筆不含 TOTP 的密碼記錄。存在重複帳號或超出單庫 {CapacityLimits.MaximumEntries} 筆容量上限時整批取消。\n\n",
                $"Will merge {entries.Count} accounts (skipped {skipped} rows without TOTP). Cancels atomically on duplicates or exceeding {CapacityLimits.MaximumEntries} entries.\n\n",
                $"{entries.Count} 件のアカウントを統合します（TOTPなしの {skipped} 件はスキップ）。重複や上限（{CapacityLimits.MaximumEntries} 件）超過時は一括キャンセルされます。\n\n") +
                string.Join("\n", entries.Take(20).Select(e => $"{e.Issuer} / {e.AccountName} · {e.Algorithm} · {e.Digits}d · {e.Period}s")) +
                (entries.Count > 20 ? AppText.Pick("\n……仅显示前 20 个账号。", "\n……僅顯示前 20 個帳號。", "\n…showing first 20 accounts only.", "\n…最初の 20 件のみ表示しています。") : "");
            if (await Dialog(AppText.Pick("确认导入", "確認匯入", "Confirm Import", "インポートの確認"), new ScrollViewer { MaxHeight = 400, Content = new TextBlock { Text = preview, TextWrapping = TextWrapping.Wrap } }, AppText.Pick("导入", "匯入", "Import", "インポート"), sessionToken) != ContentDialogResult.Primary) return;
            await App.Vault.ImportEntriesAsync(entries);
            if (await Reload()) Show(AppText.Pick($"已导入 {entries.Count} 个账号。", $"已匯入 {entries.Count} 個帳號。", $"Imported {entries.Count} accounts.", $"{entries.Count} 件のアカウントをインポートしました。"));
        }
        finally { foreach (var entry in entries) entry.Secret = ""; }
    });

    private async void Settings_Click(object sender, RoutedEventArgs e) => await Run(async () =>
    {
        int session = _session;
        var lang = Choice(AppText.Pick("界面语言 / Language", "介面語言 / Language", "Language / 言語", "言語 / Language"),
            AppText.Pick("跟随系统", "跟隨系統", "Follow System", "システムに従う"),
            "简体中文", "繁體中文", "English", "日本語");
        string[] langCodes = ["", "zh-CN", "zh-TW", "en-US", "ja-JP"];
        lang.SelectedIndex = Math.Max(0, Array.IndexOf(langCodes, _preferences.Language));

        var theme = Choice(AppText.Pick("外观", "外觀", "Appearance", "外観テーマ"),
            AppText.Pick("跟随系统", "跟隨系統", "Follow System", "システムに従う"),
            AppText.Pick("浅色", "淺色", "Light", "ライト"),
            AppText.Pick("深色", "深色", "Dark", "ダーク"));
        theme.SelectedIndex = _preferences.Theme;

        var idle = Choice(AppText.Pick("系统无操作后锁定", "系統無操作後鎖定", "Auto-lock after inactivity", "無操作時の自動ロック"),
            AppText.Pick("1 分钟", "1 分鐘", "1 minute", "1 分"),
            AppText.Pick("5 分钟", "5 分鐘", "5 minutes", "5 分"),
            AppText.Pick("15 分钟", "15 分鐘", "15 minutes", "15 分"),
            AppText.Pick("30 分钟", "30 分鐘", "30 minutes", "30 分"),
            AppText.Pick("从不", "永不", "Never", "しない"));
        int[] minutes = [1, 5, 15, 30, 0];
        idle.SelectedIndex = Math.Max(0, Array.IndexOf(minutes, _preferences.AutoLockMinutes));

        var old = new PasswordBox { Header = AppText.Pick("当前主密码（仅修改密码时填写）", "目前主密碼（僅修改密碼時填寫）", "Current Master Password (only when changing password)", "現在のマスターパスワード（変更時のみ）") };
        var next = new PasswordBox { Header = AppText.Pick("新主密码（至少 12 个字符）", "新主密碼（至少 12 個字元）", "New Master Password (at least 12 characters)", "新しいマスターパスワード（12文字以上）") };
        var repeat = new PasswordBox { Header = AppText.Pick("确认新主密码", "確認新主密碼", "Confirm New Master Password", "新しいマスターパスワード（確認）") };
        var panel = new StackPanel { Spacing = 12, MinWidth = 370 };
        foreach (var child in new UIElement[] { lang, theme, idle, old, next, repeat,
            new TextBox { Header = AppText.Pick("当前数据库位置", "目前資料庫位置", "Vault Database Location", "データベース保存先"), Text = AppPaths.VaultPath, IsReadOnly = true, TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = AppText.Pick("账号与密钥以 AES-256-GCM 加密保存；解锁后会在内存中解密。主密码不会保存。", "帳號與金鑰以 AES-256-GCM 加密儲存；解鎖後會在記憶體中解密。主密碼不會儲存。", "Accounts and secrets are encrypted with AES-256-GCM; decrypted in memory only while unlocked. Master password is never stored.", "アカウントとキーは AES-256-GCM で暗号化され、ロック解除中のみメモリに展開されます。マスターパスワードは保存されません。"), TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = AppText.Pick("Windows 锁屏时始终锁定。验证码复制 30 秒后自动清除。", "Windows 鎖定螢幕時一律自動鎖定。驗證碼複製 30 秒後自動清除。", "Always locks on Windows lock/suspend. Copied verification codes auto-clear after 30 seconds.", "Windowsのロック・スリープ時に自動ロックされます。コピーしたコードは30秒後に自動消去されます。"), TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = AppText.Pick("当前版本：小瑞2FAS保险小工具（完全免费开源，无账号数量限制）。", "目前版本：小瑞2FAS保險小工具（完全免費開源，無帳號數量限制）。", "Edition: Xiaorui 2FAS Vault (100% free & open source, unlimited accounts).", "エディション：Xiaorui 2FAS ボールト（完全無料・オープンソース・件数制限なし）。"), TextWrapping = TextWrapping.Wrap } })
            panel.Children.Add(child);
        try
        {
            if (await Dialog(AppText.Pick("安全、语言与外观", "安全、語言與外觀", "Security, Language & Appearance", "セキュリティ・言語・外観"), new ScrollViewer { Content = panel, MaxHeight = 520 }) != ContentDialogResult.Primary) return;
            bool passwordChanged = false;
            if (next.Password.Length > 0)
            {
                if (next.Password != repeat.Password) throw new ArgumentException(AppText.Pick("新密码不一致。", "新密碼不一致。", "New passwords do not match.", "新しいパスワードが一致しません。"));
                if (!await App.Vault.ChangeMasterPasswordAsync(old.Password, next.Password)) throw new ArgumentException(AppText.Pick("当前主密码错误。", "目前主密碼錯誤。", "Current master password is incorrect.", "現在のマスターパスワードが正しくありません。"));
                old.Password = ""; next.Password = ""; repeat.Password = "";
                passwordChanged = true;
            }
            if (session != _session || !App.Vault.IsUnlocked) return;
            var candidate = _preferences.Clone();
            candidate.Language = langCodes[lang.SelectedIndex];
            candidate.Theme = theme.SelectedIndex;
            candidate.AutoLockMinutes = minutes[idle.SelectedIndex];
            try
            {
                candidate.Save();
                bool langChanged = _preferences.Language != candidate.Language;
                _preferences = candidate;
                Root.RequestedTheme = (ElementTheme)_preferences.Theme;
                AppText.ApplyLanguage(_preferences.Language);
                ApplyLocalization();
                if (langChanged) await Reload();
                Show(passwordChanged
                    ? AppText.Pick("主密码与设置已保存。", "主密碼與設定已儲存。", "Master password and settings saved.", "マスターパスワードと設定を保存しました。")
                    : AppText.Pick("设置已保存。", "設定已儲存。", "Settings saved.", "設定を保存しました。"));
            }
            catch (Exception) when (passwordChanged)
            {
                Show(AppText.Pick("主密码已更新，但外观与自动锁定设置保存失败。", "主密碼已更新，但外觀與自動鎖定設定儲存失敗。", "Master password updated, but saving preferences failed.", "マスターパスワードは更新されましたが、設定の保存に失敗しました。"), InfoBarSeverity.Warning);
            }
        }
        finally { old.Password = ""; next.Password = ""; repeat.Password = ""; }
    });
}
