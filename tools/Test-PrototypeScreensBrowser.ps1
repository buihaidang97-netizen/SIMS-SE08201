param([string]$BaseUrl = 'http://localhost:5053', [Parameter(Mandatory = $true)][string]$SnapshotDirectory)

$ErrorActionPreference = 'Stop'
$browserPath = 'C:\Program Files\Google\Chrome\Application\chrome.exe'
if (-not (Test-Path -LiteralPath $browserPath)) { throw 'Chrome is required for this local browser check.' }
$outputDirectory = Join-Path ([IO.Path]::GetTempPath()) ('sims-seven-screens-ui-' + [guid]::NewGuid().ToString('N'))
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
        } catch { Start-Sleep -Milliseconds 100 }
    }
    if (-not $target) { throw 'Chrome debugging endpoint did not start.' }
    $socket.ConnectAsync([Uri]$target.webSocketDebuggerUrl, [Threading.CancellationToken]::None).GetAwaiter().GetResult() | Out-Null
    Send-Cdp 'Page.enable' | Out-Null
    Send-Cdp 'Emulation.setEmulatedMedia' @{ features = @(@{ name = 'prefers-reduced-motion'; value = 'reduce' }) } | Out-Null
    foreach ($account in @(
        @{Email='an@sims.edu'; Paths=@('/Student/Attendance','/Student/Schedule','/Notifications')},
        @{Email='teacher@sims.edu'; Paths=@('/Attendance','/Teacher/Notifications')},
        @{Email='admin@sims.edu'; Paths=@('/Admin/Notifications')}
    )) {
        Navigate "$BaseUrl/Login" 'form'
        $loginScript = @'
(async () => {
 const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
 const prefix = document.querySelector('input[name="Login.Email"]') ? 'Login.' : '';
 const response = await fetch('/Login', { method: 'POST', body: new URLSearchParams({ [prefix + 'Email']: EMAIL_VALUE, [prefix + 'Password']: '123456', __RequestVerificationToken: token }) });
 return response.ok && new URL(response.url).pathname === '/Dashboard';
})()
'@
        Assert-Ui (Evaluate ($loginScript.Replace('EMAIL_VALUE',($account.Email | ConvertTo-Json -Compress)))) ("Real login: " + $account.Email)
        foreach ($path in $account.Paths) {
            Navigate "$BaseUrl$path" 'main'
            Assert-Ui (Evaluate '!document.querySelector("main").textContent.includes("\u0111ang ph\u00e1t tri\u1ec3n")') ("Live page works: " + $path)
            if ($path -eq '/Attendance') {
                $sheetUrl = Evaluate '[...document.querySelectorAll("main a")].find(link => link.href.includes("classSessionId")).href'
                Navigate $sheetUrl '#attendance-form'
                Assert-Ui (Evaluate '!!document.querySelector("textarea")') 'Live teacher attendance sheet has notes'
            }
        }
        Evaluate '(async () => { await fetch("/Login/Logout", {method:"POST"}); return true; })()' | Out-Null
    }
    # These are MVC responses from isolated SQL/HTTP tests. Load assets only; never submit snapshot forms.
    $screens = @(
        @{Name='student-attendance';Selector='.learning-table'},
        @{Name='student-schedule';Selector='.timetable'},
        @{Name='teacher-attendance';Selector='.attendance-session-card'},
        @{Name='teacher-attendance-sheet';Selector='#attendance-form'},
        @{Name='teacher-notifications';Selector='[data-announcement-form]'},
        @{Name='admin-notifications';Selector='[data-announcement-form]'},
        @{Name='student-notifications';Selector='.notification-card'}
    )
    foreach ($screen in $screens) {
        $snapshotPath = (Resolve-Path -LiteralPath (Join-Path $SnapshotDirectory ($screen.Name + '.html'))).Path
        Navigate ([Uri]::new($snapshotPath).AbsoluteUri) $screen.Selector
        Set-Viewport 1440
        Capture ($screen.Name + '-desktop.png')
        foreach ($width in @(320,375,414,768)) {
            Set-Viewport $width
            $layout = Evaluate @'
(() => ({
 fits: document.documentElement.scrollWidth <= innerWidth + 1,
 targets: [...document.querySelectorAll('main .learning-button,main .announcement-delete,main .notification-button,main .attendance-button')].filter(el=>el.getClientRects().length).every(el=>el.getBoundingClientRect().height>=43.5)
}))()
'@
            Assert-Ui ($layout.fits -and $layout.targets) ($screen.Name + " fits with touch controls at $width px")
            if ($width -eq 375) { Capture ($screen.Name + '-mobile.png') }
        }
        if ($screen.Name -eq 'student-schedule') {
            Assert-Ui (Evaluate '[...document.querySelectorAll(".timetable-card")].every(card => card.scrollWidth <= card.clientWidth + 1)') 'Schedule labels fit inside their own cards'
        }
        if ($screen.Name -eq 'admin-notifications') {
            $scopeWorks = Evaluate @'
(() => {
 const scope=document.querySelector('[data-audience]');
 const target=document.querySelector('[data-target]');
 scope.value='Class';scope.dispatchEvent(new Event('change'));
 const classWorks=!target.disabled && [...target.options].filter(o=>o.value && !o.disabled).every(o=>o.dataset.scope==='Class');
 scope.value='Major';scope.dispatchEvent(new Event('change'));
 const majorWorks=!target.disabled && [...target.options].filter(o=>o.value && !o.disabled).every(o=>o.dataset.scope==='Major');
 scope.value='School';scope.dispatchEvent(new Event('change'));
 return classWorks && majorWorks && target.disabled;
})()
'@
            Assert-Ui $scopeWorks 'Admin scope switch selects correct target options'
        }
        if ($screen.Name -eq 'teacher-notifications') {
            $loading = Evaluate @'
(() => {
 const form=document.querySelector('[data-announcement-form]');
 form.querySelector('input[name="Form.Title"]').value='Test';
 form.querySelector('textarea').value='Test';
 const target=form.querySelector('[data-target]');target.value=[...target.options].find(o=>o.value && !o.disabled).value;
 form.addEventListener('submit',event=>event.preventDefault(),{once:true});
 form.requestSubmit();
 return form.querySelector('button[type="submit"]').disabled;
})()
'@
            Assert-Ui $loading 'Compose form shows loading without submitting snapshot'
        }
        Assert-Ui (Evaluate '![...document.querySelectorAll("main script")].some(el=>el.textContent.includes("unsafe")||el.textContent.includes("secret")) && !document.querySelector("main img[onerror]")') ($screen.Name + ' keeps user content encoded')
    }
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
