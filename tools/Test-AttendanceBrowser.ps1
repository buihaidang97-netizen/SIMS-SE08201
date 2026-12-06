param([string]$BaseUrl = 'http://localhost:5053')

$ErrorActionPreference = 'Stop'
$browserPath = 'C:\Program Files\Google\Chrome\Application\chrome.exe'
if (-not (Test-Path -LiteralPath $browserPath)) { throw 'Chrome is required for this local browser check.' }
$outputDirectory = Join-Path ([IO.Path]::GetTempPath()) ('sims-attendance-ui-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $outputDirectory | Out-Null
$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$listener.Start()
$debugPort = $listener.LocalEndpoint.Port
$listener.Stop()
$socket = [Net.WebSockets.ClientWebSocket]::new()
$script:requestId = 0

function Send-Cdp([string]$Method, [hashtable]$Parameters = @{}) {
    $script:requestId++
    $id = $script:requestId
    $payload = @{ id = $id; method = $Method; params = $Parameters } | ConvertTo-Json -Depth 20 -Compress
    $bytes = [Text.Encoding]::UTF8.GetBytes($payload)
    $deadline = [Threading.CancellationTokenSource]::new([TimeSpan]::FromSeconds(25))
    try {
        $socket.SendAsync([ArraySegment[byte]]::new($bytes), [Net.WebSockets.WebSocketMessageType]::Text, $true, $deadline.Token).GetAwaiter().GetResult() | Out-Null
        while ($true) {
            $stream = [IO.MemoryStream]::new()
            try {
                do {
                    $buffer = New-Object byte[] 65536
                    $received = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $deadline.Token).GetAwaiter().GetResult()
                    if ($received.MessageType -eq [Net.WebSockets.WebSocketMessageType]::Close) { throw 'Browser closed the debugging connection.' }
                    $stream.Write($buffer, 0, $received.Count)
                } while (-not $received.EndOfMessage)
                $message = [Text.Encoding]::UTF8.GetString($stream.ToArray()) | ConvertFrom-Json
                if ($message.id -eq $id) {
                    if ($message.error) { throw ($message.error | ConvertTo-Json -Compress) }
                    return $message.result
                }
            }
            finally { $stream.Dispose() }
        }
    }
    finally { $deadline.Dispose() }
}

function Evaluate([string]$Expression) {
    $result = Send-Cdp 'Runtime.evaluate' @{ expression = $Expression; awaitPromise = $true; returnByValue = $true }
    if ($result.exceptionDetails) { throw ($result.exceptionDetails | ConvertTo-Json -Depth 8 -Compress) }
    return $result.result.value
}

function Assert-Ui([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
    Write-Output "PASS: $Message"
}

function Navigate([string]$Url, [string]$Selector) {
    Send-Cdp 'Page.navigate' @{ url = $Url } | Out-Null
    for ($attempt = 0; $attempt -lt 100; $attempt++) {
        $ready = Evaluate ('location.href === ' + ($Url | ConvertTo-Json -Compress) + ' && document.readyState === "complete" && !!document.querySelector(' + ($Selector | ConvertTo-Json -Compress) + ')')
        if ($ready) { return }
        Start-Sleep -Milliseconds 100
    }
    throw "Page did not render $Selector"
}

function Capture([string]$Name) {
    $capture = Send-Cdp 'Page.captureScreenshot' @{ format = 'png'; captureBeyondViewport = $true }
    $path = Join-Path $outputDirectory $Name
    [IO.File]::WriteAllBytes($path, [Convert]::FromBase64String($capture.data))
    Write-Output "SCREENSHOT: $path"
}

function Set-Viewport([int]$Width) {
    Send-Cdp 'Emulation.setDeviceMetricsOverride' @{ width = $Width; height = 1000; deviceScaleFactor = 1; mobile = $false } | Out-Null
    Start-Sleep -Milliseconds 120
}

$browser = Start-Process -FilePath $browserPath -ArgumentList @('--headless=new', '--disable-gpu', '--no-first-run', '--no-default-browser-check', "--remote-debugging-port=$debugPort", "--user-data-dir=$outputDirectory\profile", '--window-size=1440,1000', 'about:blank') -WindowStyle Hidden -PassThru
try {
    $target = $null
    for ($attempt = 0; $attempt -lt 100; $attempt++) {
        try {
            $targets = Invoke-RestMethod -Uri "http://127.0.0.1:$debugPort/json/list" -TimeoutSec 1
            $target = $targets | Where-Object { $_.type -eq 'page' } | Select-Object -First 1
            if ($target) { break }
        }
        catch { Start-Sleep -Milliseconds 100 }
    }
    if (-not $target) { throw 'Chrome debugging endpoint did not start.' }
    $socket.ConnectAsync([Uri]$target.webSocketDebuggerUrl, [Threading.CancellationToken]::None).GetAwaiter().GetResult() | Out-Null
    Send-Cdp 'Page.enable' | Out-Null
    Send-Cdp 'Emulation.setEmulatedMedia' @{ features = @(@{ name = 'prefers-reduced-motion'; value = 'reduce' }) } | Out-Null
    Set-Viewport 1440
    Navigate "$BaseUrl/Login" 'form'
    $login = Evaluate @'
(async () => {
    const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
    const prefix = document.querySelector('input[name="Login.Email"]') ? 'Login.' : '';
    const response = await fetch('/Login', { method: 'POST', body: new URLSearchParams({ [prefix + 'Email']: 'teacher@sims.edu', [prefix + 'Password']: '123456', __RequestVerificationToken: token }) });
    return response.ok && new URL(response.url).pathname === '/Dashboard';
})()
'@
    Assert-Ui $login 'Real teacher login in Chrome'
    Navigate "$BaseUrl/Attendance" '.attendance-session-card'
    Assert-Ui (Evaluate 'document.querySelectorAll(".attendance-session-card").length > 0 && !document.querySelector("#attendance-form")') 'Overview renders session cards separately from the sheet'
    Capture 'sessions-desktop.png'
    foreach ($width in @(320, 375, 414, 768)) {
        Set-Viewport $width
        Assert-Ui (Evaluate 'document.documentElement.scrollWidth <= innerWidth + 1') "Overview has no horizontal overflow at $width px"
    }
    Set-Viewport 1440
    $sheetUrl = Evaluate 'document.querySelector(".attendance-session-link").href'
    Navigate $sheetUrl '#attendance-form'
    Assert-Ui (Evaluate 'document.querySelectorAll(".attendance-status-group").length > 0 && !document.querySelector("select[name$=\".Status\"]")') 'Real sheet uses native radio choices'
    Capture 'sheet-desktop.png'

    # Three sample students exercise bulk selection without changing the real database.
    Navigate "$BaseUrl/AttendancePreview?classRoomId=10&classSessionId=101" '#attendance-form'
    Evaluate 'document.querySelector(".attendance-status").focus(); true' | Out-Null
    Send-Cdp 'Input.dispatchKeyEvent' @{ type = 'keyDown'; key = 'ArrowRight'; code = 'ArrowRight'; windowsVirtualKeyCode = 39 } | Out-Null
    Send-Cdp 'Input.dispatchKeyEvent' @{ type = 'keyUp'; key = 'ArrowRight'; code = 'ArrowRight'; windowsVirtualKeyCode = 39 } | Out-Null
    Assert-Ui (Evaluate 'document.querySelector(".attendance-status-group .attendance-status:checked").value === "L" && document.activeElement.value === "L"') 'Keyboard arrows select a status and keep focus in its group'
    $interaction = Evaluate @'
(() => {
    const groups = [...document.querySelectorAll('.attendance-status-group')];
    const note = document.querySelector('.attendance-note');
    note.value = 'Keep this note while changing status';
    note.dispatchEvent(new Event('input', { bubbles: true }));
    document.querySelector('[data-mark-all]').click();
    const bulk = groups.every(group => group.querySelector('input[value="P"]').checked);
    groups[1].querySelector('input[value="L"]').click();
    groups[2].querySelector('input[value="A"]').click();
    const totals = ['P', 'L', 'A'].every(value => document.querySelector('[data-total="' + value + '"]').textContent === '1');
    const checked = new FormData(document.querySelector('#attendance-form'));
    return { bulk, totals, noteKept: note.value === 'Keep this note while changing status', dirty: !document.querySelector('.attendance-unsaved').hidden, oneValuePerRow: [0,1,2].every(index => checked.getAll('Students[' + index + '].Status').length === 1) };
})()
'@
    Assert-Ui $interaction.bulk 'Mark all present selects every student'
    Assert-Ui $interaction.totals 'Individual choices update P/L/A totals'
    Assert-Ui $interaction.noteKept 'Changing status keeps the typed note'
    Assert-Ui $interaction.dirty 'Unsaved changes are visible'
    Assert-Ui $interaction.oneValuePerRow 'Form submits exactly one status per student'
    $stay = Evaluate @'
(() => {
    window.confirm = () => false;
    const link = document.querySelector('[data-attendance-navigation]');
    return !link.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }));
})()
'@
    Assert-Ui $stay 'Canceling navigation preserves unsaved edits'
    foreach ($width in @(320, 375, 414, 768)) {
        Set-Viewport $width
        $layout = Evaluate @'
(() => ({ fits: document.documentElement.scrollWidth <= innerWidth + 1, targets: [...document.querySelectorAll('.attendance-choice .attendance-pill')].every(element => element.getBoundingClientRect().height >= 44), notes: [...document.querySelectorAll('.attendance-note')].every(element => { const rect = element.getBoundingClientRect(); return rect.width > 100 && rect.right <= innerWidth + 1; }) }))()
'@
        Assert-Ui ($layout.fits -and $layout.targets -and $layout.notes) "Sheet fits and controls remain usable at $width px"
        if ($width -eq 375) { Capture 'sheet-mobile.png' }
    }
    Set-Viewport 1440
    Evaluate 'window.confirm = () => true; document.querySelector("#attendance-form").requestSubmit(); true' | Out-Null
    for ($attempt = 0; $attempt -lt 100; $attempt++) {
        if (Evaluate '!!document.querySelector("#attendance-form[data-validated=\"true\"]")') { break }
        Start-Sleep -Milliseconds 100
    }
    Assert-Ui (Evaluate '!!document.querySelector("#attendance-form[data-validated=\"true\"]") && document.querySelector(".attendance-note").value === "Keep this note while changing status"') 'Preview POST retains notes and choices with server validation'
    Capture 'preview-desktop.png'
    Evaluate 'document.querySelector("[data-attendance-navigation]").click(); true' | Out-Null
    for ($attempt = 0; $attempt -lt 100; $attempt++) {
        if (Evaluate '!!document.querySelector(".attendance-session-card") && !document.querySelector("#attendance-form")') { break }
        Start-Sleep -Milliseconds 100
    }
    Assert-Ui (Evaluate '!!document.querySelector(".attendance-session-card") && !document.querySelector("#attendance-form")') 'Back link returns to the filtered session list'
    Write-Output "ARTIFACTS: $outputDirectory"
}
finally {
    try {
        if ($socket.State -eq [Net.WebSockets.WebSocketState]::Open) { Send-Cdp 'Browser.close' | Out-Null }
    }
    catch { Write-Verbose 'Browser connection closed during cleanup.' }
    $socket.Dispose()
    if (-not $browser.HasExited) { $browser.WaitForExit(5000) | Out-Null }
    if (-not $browser.HasExited) { Stop-Process -Id $browser.Id -Force }
}
