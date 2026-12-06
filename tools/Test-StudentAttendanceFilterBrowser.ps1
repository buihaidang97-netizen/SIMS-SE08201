param([string]$BaseUrl = 'http://localhost:5053', [switch]$CheckDecember2026Dates)

$ErrorActionPreference = 'Stop'
$browserPath = 'C:\Program Files\Google\Chrome\Application\chrome.exe'
if (-not (Test-Path -LiteralPath $browserPath)) { throw 'Chrome is required for this local browser check.' }
$outputDirectory = Join-Path ([IO.Path]::GetTempPath()) ('sims-attendance-filter-ui-' + [guid]::NewGuid().ToString('N'))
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
    Evaluate 'document.getAnimations().filter(animation=>animation.effect&&animation.effect.getTiming().iterations!==Infinity).forEach(animation=>animation.finish()); true' | Out-Null
    $capture = Send-Cdp 'Page.captureScreenshot' @{ format = 'png'; captureBeyondViewport = $true }
    $path = Join-Path $outputDirectory $Name
    [IO.File]::WriteAllBytes($path, [Convert]::FromBase64String($capture.data))
    Write-Output "SCREENSHOT: $path"
}

function Set-Viewport([int]$Width) {
    Send-Cdp 'Emulation.setDeviceMetricsOverride' @{ width = $Width; height = 1000; deviceScaleFactor = 1; mobile = $false } | Out-Null
    Start-Sleep -Milliseconds 120
}


function Wait-Filter([string]$ClassId, [string]$Search = '') {
    $expectedClass = $ClassId | ConvertTo-Json -Compress
    $expectedSearch = $Search | ConvertTo-Json -Compress
    for ($attempt = 0; $attempt -lt 100; $attempt++) {
        try {
            $ready = Evaluate ('document.readyState === "complete" && !!document.querySelector("[data-history-total]") && (new URL(location.href).searchParams.get("classId") || "") === ' + $expectedClass + ' && (new URL(location.href).searchParams.get("search") || "") === ' + $expectedSearch)
            if ($ready) { return }
        } catch { Start-Sleep -Milliseconds 50 }
        Start-Sleep -Milliseconds 100
    }
    throw "Filter did not update automatically: class=$ClassId search=$Search"
}
function Change-Class([string]$ClassId) {
    Evaluate ('(() => { const select=document.querySelector("#history-class"); select.value=' + ($ClassId | ConvertTo-Json -Compress) + '; select.dispatchEvent(new Event("change",{bubbles:true})); return true; })()') | Out-Null
}
function Get-FilterState {
    return Evaluate @'
(() => ({
 classId:document.querySelector('#history-class').value,
 search:document.querySelector('#history-search').value,
 total:Number(document.querySelector('[data-history-total]').textContent),
 present:Number(document.querySelector('[data-history-present]').dataset.historyPresent),
 late:Number(document.querySelector('[data-history-late]').textContent),
 absent:Number(document.querySelector('[data-history-absent]').textContent),
 classes:[...document.querySelectorAll('tr[data-history-class-id]')].map(row=>row.dataset.historyClassId)
}))()
'@
}
$browser = Start-Process -FilePath $browserPath -ArgumentList @('--headless=new','--disable-gpu','--no-first-run','--no-default-browser-check',"--remote-debugging-port=$debugPort","--user-data-dir=$outputDirectory\profile",'--window-size=1440,1000','about:blank') -WindowStyle Hidden -PassThru
try {
    $target=$null
    for($attempt=0;$attempt -lt 100;$attempt++){
        try { $targets=Invoke-RestMethod -Uri "http://127.0.0.1:$debugPort/json/list" -TimeoutSec 1; $target=$targets | Where-Object {$_.type -eq 'page'} | Select-Object -First 1; if($target){break} }
        catch { Start-Sleep -Milliseconds 100 }
    }
    if(-not $target){throw 'Chrome did not start'}
    $socket.ConnectAsync([Uri]$target.webSocketDebuggerUrl,[Threading.CancellationToken]::None).GetAwaiter().GetResult() | Out-Null
    Send-Cdp 'Page.enable' | Out-Null
    Send-Cdp 'Emulation.setEmulatedMedia' @{ features = @(@{ name = 'prefers-reduced-motion'; value = 'reduce' }) } | Out-Null
    Set-Viewport 1440
    Navigate "$BaseUrl/Login" 'form'
    $login=Evaluate @'
(async()=>{
 const token=document.querySelector('input[name="__RequestVerificationToken"]').value;
 const prefix=document.querySelector('input[name="Login.Email"]')?'Login.':'';
 const response=await fetch('/Login',{method:'POST',body:new URLSearchParams({[prefix+'Email']:'an@sims.edu',[prefix+'Password']:'123456',__RequestVerificationToken:token})});
 return response.ok && new URL(response.url).pathname==='/Dashboard';
})()
'@
    Assert-Ui $login 'Real student login'
    Navigate "$BaseUrl/Student/Attendance" '#student-attendance-filter'
    if ($CheckDecember2026Dates) {
        Assert-Ui (Evaluate '[...document.querySelectorAll(".learning-date")].every(cell=>/^\d{2}\/12\/2026$/.test(cell.textContent.trim()))') 'Live attendance dates are in December 2026'
        Assert-Ui (Evaluate '(()=>{const dates=[...document.querySelectorAll(".learning-date")].map(cell=>cell.textContent.trim());return dates.includes("02/12/2026")&&dates.includes("14/12/2026");})()') 'Student sees the migrated CLS01 and CLS13 dates'
        Navigate "$BaseUrl/Student/Schedule?week=2026-11-30" '.learning-unscheduled'
        Assert-Ui (Evaluate 'document.querySelector(".learning-unscheduled").textContent.includes("02/12/2026")&&!document.querySelector(".learning-unscheduled").textContent.includes("CLS13")') 'First migrated session appears only in its correct week'
        Assert-Ui (Evaluate '![...document.querySelector("#schedule-week").options].some(option=>option.value.startsWith("2025-"))') 'Schedule week choices no longer contain the old 2025 dates'
        Capture 'schedule-december-first-week.png'
        Navigate "$BaseUrl/Student/Schedule?week=2026-12-14" '.learning-unscheduled'
        Assert-Ui (Evaluate 'document.querySelector(".learning-unscheduled").textContent.includes("14/12/2026")&&!document.querySelector(".learning-unscheduled").textContent.includes("CLS01")') 'Second migrated session appears only in its correct week'
        Capture 'schedule-december-third-week.png'
        Navigate "$BaseUrl/Student/Attendance" '#student-attendance-filter'
    }
    $initial=Get-FilterState
    Assert-Ui ($initial.total -eq $initial.classes.Count) 'Default table and statistics match'
    $choices=Evaluate '[...document.querySelector("#history-class").options].filter(option=>option.value).map(option=>({id:option.value,code:option.textContent.trim().split(/\s+/)[0]}))'
    # Main demo student An has records in both CLS01 and CLS13; never create or edit these rows.
    $recordedChoices=@($choices | Where-Object {$initial.classes -contains $_.id})
    Assert-Ui ($recordedChoices.Count -ge 2) 'Student has attendance in at least two classes'
    $first=$recordedChoices[0];$second=$recordedChoices[1]
    Change-Class $first.id
    Wait-Filter $first.id
    $filtered=Get-FilterState
    $firstCount=@($initial.classes | Where-Object {$_ -eq $first.id}).Count
    Assert-Ui ($filtered.total -eq $firstCount -and @($filtered.classes | Where-Object {$_ -ne $first.id}).Count -eq 0) 'Changing class automatically filters rows and total'
    Assert-Ui ($filtered.present + $filtered.late + $filtered.absent -eq $filtered.total) 'Filtered P/L/A counts match selected class'
    Assert-Ui ($filtered.classId -eq $first.id) 'Dropdown retains applied class'
    Capture 'history-filtered-desktop.png'
    Evaluate 'history.back(); true' | Out-Null
    Wait-Filter ''
    $back=Get-FilterState
    Assert-Ui ($back.classId -eq '' -and $back.total -eq $initial.total) 'Browser Back restores matching controls and results'
    Change-Class $second.id
    Wait-Filter $second.id
    $secondState=Get-FilterState
    Assert-Ui ($secondState.total -eq @($initial.classes | Where-Object {$_ -eq $second.id}).Count -and @($secondState.classes | Where-Object {$_ -ne $second.id}).Count -eq 0) 'Second class also filters immediately'
    Change-Class ''
    Wait-Filter ''
    Assert-Ui ((Get-FilterState).total -eq $initial.total) 'Selecting all classes restores complete history'
    Evaluate ('document.querySelector("#history-search").value=' + ($first.code | ConvertTo-Json -Compress) + '; true') | Out-Null
    Change-Class $first.id
    Wait-Filter $first.id $first.code
    $searchState=Get-FilterState
    Assert-Ui ($searchState.total -eq $firstCount -and $searchState.search -eq $first.code) 'Changing class keeps and applies search text'
    Change-Class $second.id
    Wait-Filter $second.id $first.code
    $empty=Get-FilterState
    Assert-Ui ($empty.total -eq 0 -and $empty.classes.Count -eq 0) 'Combined class and search show the correct empty result'
    Evaluate 'document.querySelector("#student-attendance-filter a").click(); true' | Out-Null
    Wait-Filter ''
    $reset=Get-FilterState
    Assert-Ui ($reset.classId -eq '' -and $reset.search -eq '' -and $reset.total -eq $initial.total) 'Reset clears class and search together'
    Evaluate ('document.querySelector("#history-search").value=' + ($second.code | ConvertTo-Json -Compress) + '; document.querySelector("#student-attendance-filter").requestSubmit(); true') | Out-Null
    Wait-Filter '' $second.code
    $manual=Get-FilterState
    Assert-Ui ($manual.total -gt 0 -and @($manual.classes | Where-Object {$_ -ne $second.id}).Count -eq 0) 'Search form still works when submitted explicitly'
    Evaluate 'document.querySelector("#student-attendance-filter a").click(); true' | Out-Null
    Wait-Filter ''
    Set-Viewport 375
    Change-Class $first.id
    Wait-Filter $first.id
    Assert-Ui ((Get-FilterState).total -eq $firstCount) 'Auto filtering works on mobile'
    Assert-Ui (Evaluate 'document.documentElement.scrollWidth <= innerWidth+1') 'Mobile filter does not overflow the page'
    Capture 'history-filtered-mobile.png'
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
