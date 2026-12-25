const api = globalThis.browser ?? chrome;
const status = document.getElementById('status');
const field = document.getElementById('uri');
const messages = { VAULT_LOCKED: '请先解锁桌面应用。', DESKTOP_UNAVAILABLE: '桌面应用未运行，或本地主机未注册。', BUSY: '桌面应用正忙，请完成当前操作后重试。', CANCELLED: '已取消添加。', INVALID_REQUEST: 'URI 无效或无法添加。' };
document.getElementById('send').addEventListener('click', async () => {
  try {
    const uri = field.value.trim();
    if (!uri.startsWith('otpauth://totp/') || uri.length > 8192) throw new Error('请填写有效的 TOTP URI。');
    status.textContent = '请在桌面应用中确认添加…';
    const reply = await api.runtime.sendNativeMessage('com.secureauthenticator.host', { id: crypto.randomUUID(), method: 'add_otp', uri });
    status.textContent = reply.success ? '账号已添加。' : (messages[reply.error] ?? '未能添加账号，请查看桌面提示。');
    if (reply.success) field.value = '';
  } catch (e) { status.textContent = e.message || '连接失败，请检查本地主机安装。'; }
});
document.getElementById('scan').addEventListener('click', async () => {
  try {
    // User-triggered active-tab screenshot stays in popup memory. Only the decoded URI is sent to the local host.
    const [tab] = await api.tabs.query({ active: true, currentWindow: true });
    const screenshot = await api.tabs.captureVisibleTab(tab.windowId, { format: 'png' });
    const image = new Image(); image.src = screenshot; await image.decode();
    const canvas = document.createElement('canvas'); canvas.width = image.width; canvas.height = image.height;
    const context = canvas.getContext('2d', { willReadFrequently: true });
    context.drawImage(image, 0, 0);
    const pixels = context.getImageData(0, 0, canvas.width, canvas.height);
    let result;
    try {
      result = jsQR(pixels.data, pixels.width, pixels.height, { inversionAttempts: 'attemptBoth' });
    } finally {
      pixels.data.fill(0); context.clearRect(0, 0, canvas.width, canvas.height); canvas.width = 0; canvas.height = 0; image.src = '';
    }
    if (!result?.data.startsWith('otpauth://totp/')) {
      status.textContent = '未找到 TOTP 二维码。请让目标二维码完整显示在页面中，或使用桌面图片导入。'; return;
    }
    field.value = result.data; status.textContent = '已识别二维码。请检查目标账号，点击发送，并在桌面端确认。';
  } catch { status.textContent = '当前页面不允许截图，或扫描失败。请使用桌面图片导入。'; }
});
