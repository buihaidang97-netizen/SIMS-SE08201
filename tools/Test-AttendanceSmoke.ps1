param(
    [string]$BaseUrl = 'http://localhost:5053'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
$savedMessage = [System.Net.WebUtility]::HtmlDecode('&#272;&#227; l&#432;u &#273;i&#7875;m danh.')

function Assert-Check([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
    Write-Output "PASS: $Message"
}

function New-TestClient {
    $handler = New-Object System.Net.Http.HttpClientHandler
    $handler.AllowAutoRedirect = $false
    $handler.CookieContainer = New-Object System.Net.CookieContainer
    $client = New-Object System.Net.Http.HttpClient($handler)
    $client.BaseAddress = [Uri]$BaseUrl
    $client.Timeout = [TimeSpan]::FromSeconds(20)
    return $client
}

function Get-Html($Client, [string]$Path) {
    $response = $Client.GetAsync($Path).GetAwaiter().GetResult()
    try {
        if ([int]$response.StatusCode -ne 200) { throw "GET $Path returned $([int]$response.StatusCode)" }
        return $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    }
    finally { $response.Dispose() }
}

function Get-InputValue([string]$Html, [string]$Name) {
    foreach ($inputTag in [regex]::Matches($Html, '<input\b[^>]*>')) {
        if ($inputTag.Value -match ('\bname="' + [regex]::Escape($Name) + '"')) {
            $match = [regex]::Match($inputTag.Value, '\bvalue="([^"]*)"')
            return [System.Net.WebUtility]::HtmlDecode($match.Groups[1].Value)
        }
    }
    throw "Missing input: $Name"
}

function Send-Form($Client, [string]$Path, [hashtable]$Fields) {
    $encoded = New-Object 'System.Collections.Generic.Dictionary[string,string]'
    foreach ($key in $Fields.Keys) { $encoded.Add($key, [string]$Fields[$key]) }
    $content = New-Object System.Net.Http.FormUrlEncodedContent($encoded)
    try { return $Client.PostAsync($Path, $content).GetAwaiter().GetResult() }
    finally { $content.Dispose() }
}

function Connect-TestUser($Client, [string]$Email) {
    $html = Get-Html $Client '/Login'
    $prefix = if ($html -match 'name="Login\.Email"') { 'Login.' } else { '' }
    $response = Send-Form $Client '/Login' @{
        ($prefix + 'Email') = $Email
        ($prefix + 'Password') = '123456' # Tai khoan mau cua DbSeeder, chi dung tren database phat trien.
        __RequestVerificationToken = Get-InputValue $html '__RequestVerificationToken'
    }
    try {
        Assert-Check ([int]$response.StatusCode -eq 302 -and $response.Headers.Location.OriginalString -eq '/Dashboard') "Login $Email"
    }
    finally { $response.Dispose() }
}

function Get-SelectedStatus([string]$Html, [int]$Index) {
    $pattern = '\bname="Students\[' + $Index + '\]\.Status"'
    foreach ($radio in [regex]::Matches($Html, '<input\b[^>]*>')) {
        if ($radio.Value -match $pattern -and $radio.Value -match '\bchecked=') {
            return [regex]::Match($radio.Value, '\bvalue="([^"]*)"').Groups[1].Value
        }
    }
    return ''
}

function Get-Note([string]$Html, [int]$Index) {
    $pattern = '<textarea\b[^>]*\bname="Students\[' + $Index + '\]\.Note"[^>]*>([\s\S]*?)</textarea>'
    $match = [regex]::Match($Html, $pattern)
    if (-not $match.Success) { throw "Missing note field for row $Index" }
    $value = [System.Net.WebUtility]::HtmlDecode($match.Groups[1].Value).Replace("`r`n", "`n")
    # HTML textarea ignores its first newline; match the browser, including Razor's leading newline.
    if ($value.StartsWith("`n")) { $value = $value.Substring(1) }
    return $value
}

$teacherClient = New-TestClient
$otherTeacherClient = New-TestClient
$studentClient = New-TestClient
$anonymousClient = New-TestClient
$originalForm = $null
$restoreNeeded = $false
try {
    $response = $anonymousClient.GetAsync('/Attendance').GetAwaiter().GetResult()
    try { Assert-Check ([int]$response.StatusCode -eq 302 -and $response.Headers.Location.OriginalString -match '/Login') 'Anonymous user must sign in' }
    finally { $response.Dispose() }

    Connect-TestUser $teacherClient 'teacher@sims.edu'
    $response = $teacherClient.GetAsync('/Modules/Attendance').GetAwaiter().GetResult()
    try { Assert-Check ([int]$response.StatusCode -eq 302 -and $response.Headers.Location.OriginalString -eq '/Attendance') 'Teacher menu opens real attendance' }
    finally { $response.Dispose() }

    $html = Get-Html $teacherClient '/Attendance'
    $classSelect = [regex]::Match($html, 'id="attendance-class"[\s\S]*?</select>').Value
    $classId = [regex]::Match($classSelect, '<option value="([1-9]\d*)"').Groups[1].Value
    if (-not $classId) { throw 'Seeded teacher has no class' }
    $html = Get-Html $teacherClient "/Attendance?classRoomId=$classId"
    $sessionLink = [regex]::Match($html, '<a\b[^>]*class="[^"]*attendance-session-link[^"]*"[^>]*>').Value
    $sessionHref = [System.Net.WebUtility]::HtmlDecode([regex]::Match($sessionLink, '\bhref="([^"]*)"').Groups[1].Value)
    $sessionId = [regex]::Match($sessionHref, '[?&]classSessionId=([1-9]\d*)').Groups[1].Value
    if (-not $sessionId) { throw 'Seeded class has no session' }
    $sheetPath = "/Attendance?classRoomId=$classId&classSessionId=$sessionId"
    $html = Get-Html $teacherClient $sheetPath
    Assert-Check ($html.Contains('action="/Attendance/Save"')) 'Real save form is rendered'

    $originalForm = @{
        ClassRoomId = $classId
        ClassSessionId = $sessionId
        __RequestVerificationToken = Get-InputValue $html '__RequestVerificationToken'
    }
    $changedForm = $originalForm.Clone()
    $rowIndexes = [regex]::Matches($html, '\bname="Students\[(\d+)\]\.StudentId"')
    if ($rowIndexes.Count -eq 0) { throw 'Seeded class has no students' }
    foreach ($row in $rowIndexes) {
        $index = [int]$row.Groups[1].Value
        $name = "Students[$index].StudentId"
        $originalForm[$name] = Get-InputValue $html $name
        $changedForm[$name] = $originalForm[$name]
        $statusName = "Students[$index].Status"
        $status = Get-SelectedStatus $html $index
        if ($status -notin @('P', 'A', 'L')) { throw 'Smoke test requires existing marks so it can restore the original data' }
        $originalForm[$statusName] = $status
        $changedForm[$statusName] = if ($status -eq 'L') { 'P' } else { 'L' }
        $noteName = "Students[$index].Note"
        $originalForm[$noteName] = Get-Note $html $index
        $changedForm[$noteName] = [System.Net.WebUtility]::HtmlDecode('&#272;&#7871;n mu&#7897;n 10 ph&#250;t') + "`n<script>smoke-test</script>"
    }

    Connect-TestUser $otherTeacherClient 'teacher2@sims.edu'
    Connect-TestUser $studentClient 'an@sims.edu'
    foreach ($client in @($otherTeacherClient, $studentClient)) {
        $response = $client.GetAsync($sheetPath).GetAwaiter().GetResult()
        try { Assert-Check ([int]$response.StatusCode -eq 302 -and $response.Headers.Location.OriginalString -match '/Login/Denied') 'Unauthorized user cannot open the teacher sheet' }
        finally { $response.Dispose() }
    }

    $withoutToken = $changedForm.Clone()
    $withoutToken.Remove('__RequestVerificationToken')
    $response = Send-Form $teacherClient '/Attendance/Save' $withoutToken
    try { Assert-Check ([int]$response.StatusCode -eq 400) 'Save rejects a missing antiforgery token' }
    finally { $response.Dispose() }

    $overLimit = $changedForm.Clone()
    $firstIndex = [int]$rowIndexes[0].Groups[1].Value
    $overLimit["Students[$firstIndex].Note"] = 'x' * 501
    $response = Send-Form $teacherClient '/Attendance/Save' $overLimit
    try { Assert-Check ([int]$response.StatusCode -eq 400) 'Save rejects a note over 500 characters' }
    finally { $response.Dispose() }
    $unchangedHtml = Get-Html $teacherClient $sheetPath
    foreach ($row in $rowIndexes) {
        $index = [int]$row.Groups[1].Value
        Assert-Check ((Get-SelectedStatus $unchangedHtml $index) -eq $originalForm["Students[$index].Status"]) "Invalid note did not change status $index"
        Assert-Check ((Get-Note $unchangedHtml $index) -eq $originalForm["Students[$index].Note"]) "Invalid note did not change note $index"
    }

    $restoreNeeded = $true
    $response = Send-Form $teacherClient '/Attendance/Save' $changedForm
    try { Assert-Check ([int]$response.StatusCode -eq 302) 'Save succeeds and redirects' }
    finally { $response.Dispose() }
    $html = Get-Html $teacherClient $sheetPath
    Assert-Check ([System.Net.WebUtility]::HtmlDecode($html).Contains($savedMessage)) 'Success message appears after save'
    foreach ($row in $rowIndexes) {
        $index = [int]$row.Groups[1].Value
        Assert-Check ((Get-SelectedStatus $html $index) -eq $changedForm["Students[$index].Status"]) "Saved row $index is read back"
        Assert-Check ((Get-Note $html $index) -eq $changedForm["Students[$index].Note"]) "Saved note $index is read back"
    }
    Assert-Check (-not $html.Contains('<script>smoke-test</script>')) 'Note markup is escaped in the page'
    $html = Get-Html $teacherClient $sheetPath
    Assert-Check (-not [System.Net.WebUtility]::HtmlDecode($html).Contains($savedMessage)) 'Success message is shown once'
}
finally {
    try {
        if ($restoreNeeded) {
            $response = Send-Form $teacherClient '/Attendance/Save' $originalForm
            try { Assert-Check ([int]$response.StatusCode -eq 302) 'Original marks restored through the application' }
            finally { $response.Dispose() }
            $restoredHtml = Get-Html $teacherClient $sheetPath
            foreach ($row in $rowIndexes) {
                $index = [int]$row.Groups[1].Value
                Assert-Check ((Get-SelectedStatus $restoredHtml $index) -eq $originalForm["Students[$index].Status"]) "Original row $index verified"
                Assert-Check ((Get-Note $restoredHtml $index) -eq $originalForm["Students[$index].Note"]) "Original note $index verified"
            }
        }
    }
    finally {
        $teacherClient.Dispose()
        $otherTeacherClient.Dispose()
        $studentClient.Dispose()
        $anonymousClient.Dispose()
    }
}
