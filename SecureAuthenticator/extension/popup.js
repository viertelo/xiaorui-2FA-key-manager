document.addEventListener('DOMContentLoaded', () => {
    const list = document.getElementById('code-list');
    const status = document.getElementById('status');

    function fetchCodes() {
        chrome.runtime.sendNativeMessage(
            'com.secureauthenticator.host',
            { command: 'get_codes' },
            function (response) {
                if (chrome.runtime.lastError) {
                    status.textContent = 'Error: ' + chrome.runtime.lastError.message;
                    return;
                }

                if (!response) {
                    status.textContent = 'No response from host.';
                    return;
                }

                if (response.success) {
                    status.textContent = `Vault Unlocked. Updates in ${response.remainingSeconds}s`;
                    
                    // Only update DOM if the codes changed (naively check length for now, or just re-render)
                    list.innerHTML = '';
                    response.codes.forEach(entry => {
                        const div = document.createElement('div');
                        div.className = 'entry';
                        
                        const title = document.createElement('div');
                        title.className = 'title';
                        title.textContent = `${entry.issuer} (${entry.accountName})`;
                        
                        const code = document.createElement('div');
                        code.className = 'code';
                        code.textContent = entry.code;
                        
                        div.appendChild(title);
                        div.appendChild(code);
                        list.appendChild(div);
                    });
                } else {
                    status.textContent = response.error || 'Vault is locked. Please unlock the desktop app.';
                    list.innerHTML = '';
                }
            }
        );
    }

    fetchCodes();
    setInterval(fetchCodes, 1000);
});
