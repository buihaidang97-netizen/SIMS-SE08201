param([string]$BaseUrl = 'http://localhost:5053', [Parameter(Mandatory = $true)][string]$SnapshotDirectory)

$ErrorActionPreference = 'Stop'
$browserPath = 'C:\Program Files\Google\Chrome\Application\chrome.exe'
if (-not (Test-Path -LiteralPath $browserPath)) { throw 'Chrome is required for this local browser check.' }
$outputDirectory = Join-Path ([IO.Path]::GetTempPath()) ('sims-notifications-ui-' + [guid]::NewGuid().ToString('N'))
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
    const response = await fetch('/Login', { method: 'POST', body: new URLSearchParams({ [prefix + 'Email']: 'an@sims.edu', [prefix + 'Password']: '123456', __RequestVerificationToken: token }) });
    return response.ok && new URL(response.url).pathname === '/Dashboard';
})()
'@
    Assert-Ui $login 'Real student login in Chrome'
    Navigate "$BaseUrl/Notifications" '.notification-empty'
    Assert-Ui (Evaluate 'document.querySelector("[data-unread-count]").textContent.trim() === "0" && document.querySelector("form[action=\"/Notifications/MarkAllRead\"] button").disabled') 'Real empty inbox reports zero unread and disables mark all'
    Assert-Ui (Evaluate '!!document.querySelector("nav a.is-active[href=\"/Notifications\"]")') 'Student menu opens the notifications page'
    Capture 'notifications-empty-desktop.png'
    foreach ($width in @(320,375,414,768)) {
        Set-Viewport $width
        Assert-Ui (Evaluate 'document.documentElement.scrollWidth <= innerWidth + 1') "Empty inbox fits at $width px"
    }
    Navigate "$BaseUrl/Notifications?unreadOnly=true" '.notification-empty'
    Assert-Ui (Evaluate 'document.querySelector(".notification-tab.is-active").href.includes("unreadOnly")') 'Unread filter works on the real application'

    # These snapshots are actual MVC responses from the isolated SQL/HTTP tests.
    # The base tag loads local assets; no snapshot form is submitted to SIMS.
    $unreadPath = (Resolve-Path -LiteralPath (Join-Path $SnapshotDirectory 'notifications-unread.html')).Path
    $readPath = (Resolve-Path -LiteralPath (Join-Path $SnapshotDirectory 'notifications-read.html')).Path
    Navigate ([Uri]::new($unreadPath).AbsoluteUri) '.notification-card'
    Assert-Ui (Evaluate 'document.querySelectorAll(".notification-card.is-unread").length === 1 && !!document.querySelector(".notification-item-action")') 'SQL test snapshot shows an unread card with a read action'
    Assert-Ui (Evaluate 'document.querySelector(".notification-content h3").textContent.includes("<script>") && !document.querySelector(".notification-content h3 script")') 'Notification title is rendered as text instead of executable markup'
    Set-Viewport 1440
    Capture 'notifications-unread-desktop.png'
    foreach ($width in @(320,375,414,768)) {
        Set-Viewport $width
        $layout = Evaluate @'
(() => ({
    fits: document.documentElement.scrollWidth <= innerWidth + 1,
    targets: [...document.querySelectorAll('.notification-button')].every(button => button.getBoundingClientRect().height >= 44),
    content: document.querySelector('.notification-content').getBoundingClientRect().width >= 120
}))()
'@
        Assert-Ui ($layout.fits -and $layout.targets -and $layout.content) "Populated inbox remains readable with usable controls at $width px"
        if ($width -eq 375) { Capture 'notifications-unread-mobile.png' }
    }
    $loading = Evaluate @'
(() => {
    const form = document.querySelector('.notification-item-action');
    form.addEventListener('submit', event => event.preventDefault(), { once: true });
    form.requestSubmit();
    return form.querySelector('button').disabled;
})()
'@
    Assert-Ui $loading 'Read action shows loading and prevents duplicate submission'
    Navigate ([Uri]::new($readPath).AbsoluteUri) '.notification-card'
    Assert-Ui (Evaluate '!document.querySelector(".notification-card.is-unread") && !document.querySelector(".notification-item-action") && document.querySelector("[data-unread-count]").textContent.trim() === "0"') 'Read snapshot retains the card and removes the unread action'
    Set-Viewport 1440
    Capture 'notifications-read-desktop.png'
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
