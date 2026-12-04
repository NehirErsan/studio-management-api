param([string]$BaseUrl = 'http://localhost:5050')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
$client = New-Object System.Net.Http.HttpClient
$client.BaseAddress = [Uri]$BaseUrl
$script:checks = 0

function Assert($condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
    Write-Output "PASS: $message"
}

function Send([string]$method, [string]$path, $body = $null, [int]$expected = 200, [string]$origin = '') {
    $request = New-Object System.Net.Http.HttpRequestMessage([System.Net.Http.HttpMethod]::new($method), $path)
    if ($null -ne $body) {
        $json = ConvertTo-Json -InputObject $body -Depth 10 -Compress
        $request.Content = New-Object System.Net.Http.StringContent($json, [Text.Encoding]::UTF8, 'application/json')
    }
    if ($origin) { $request.Headers.Add('Origin', $origin) }
    if ($method -eq 'OPTIONS') {
        $request.Headers.Add('Access-Control-Request-Method', 'PUT')
        $request.Headers.Add('Access-Control-Request-Headers', 'content-type')
    }
    $response = $client.SendAsync($request).GetAwaiter().GetResult()
    $raw = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    if ([int]$response.StatusCode -ne $expected) { throw "$method $path expected $expected, got $([int]$response.StatusCode): $raw" }
    $script:checks++
    Write-Host "PASS: $method $path -> $expected"
    $data = if ($raw -and $response.Content.Headers.ContentType.MediaType -match 'json') { ConvertFrom-Json $raw } else { $raw }
    $result = [pscustomobject]@{ Data = $data; Raw = $raw; Headers = $response.Headers.ToString() }
    $response.Dispose()
    $request.Dispose()
    return $result
}

try {
    $zone = try { [TimeZoneInfo]::FindSystemTimeZoneById('Europe/Istanbul') } catch { [TimeZoneInfo]::FindSystemTimeZoneById('Turkey Standard Time') }
    $today = [TimeZoneInfo]::ConvertTimeFromUtc([DateTime]::UtcNow, $zone).ToString('yyyy-MM-dd')
    $period = $today.Substring(0, 7)
    $summary = (Send GET '/api/dashboard/summary').Data
    Assert ($summary.rooms -eq 3 -and $summary.members -eq 12 -and $summary.trainers -eq 4) 'Initial summary is 3 / 12 / 4 (run against a fresh server)'
    $todayRows = (Send GET '/api/sessions/today').Data
    Assert ($todayRows.Count -eq 2) 'Today excludes yesterday and tomorrow'
    Assert ($todayRows[0].id -eq 1 -and $todayRows[0].time -eq '17.00' -and $todayRows[0].lesson -eq 'Reformer' -and $todayRows[0].room -eq 'Salon 1' -and $todayRows[0].trainer -eq 'Ece') 'React table contract'
    Assert ((@($todayRows[0].PSObject.Properties.Name | Sort-Object) -join ',') -eq 'id,lesson,room,time,trainer') 'Today DTO has exactly the five contracted fields'
    Assert ((Send GET '/api/rooms').Data.Count -eq $summary.rooms) 'Rooms and summary share data'
    Assert ((Send GET '/api/trainers').Data.Count -eq $summary.trainers) 'Trainers and summary share data'
    Assert ((Send GET '/api/lesson-types').Data.Count -eq 3) 'Lesson options available'
    Assert ((Send GET '/api/members').Data.Count -eq $summary.members) 'Members and summary share data'

    $sessionBody = @{ date = $today; time = '09.30'; lessonTypeId = 3; roomId = 3; trainerId = 4 }
    $createdResponse = Send POST '/api/sessions' $sessionBody 201
    $sessionId = $createdResponse.Data.id
    Assert ($createdResponse.Headers -match "/api/sessions/$sessionId") 'Session Created response has Location'
    Assert ((Send GET "/api/sessions/$sessionId").Data.lesson -eq 'Yoga') 'Created session is readable with lesson name'
    $sessionBody.time = '11.45'; $sessionBody.roomId = 2; $sessionBody.trainerId = 1
    $null = Send PUT "/api/sessions/$sessionId" $sessionBody
    $sessions = (Send GET "/api/sessions?date=$today&roomId=2").Data
    $updated = $sessions | Where-Object id -eq $sessionId
    Assert ($updated.time -eq '11.45' -and $updated.room -eq 'Salon 2' -and $updated.trainer -eq 'Ece') 'Updated session is returned by combined filters with names'
    Assert (@((Send GET '/api/sessions/today').Data | Where-Object id -eq $sessionId).Count -eq 1) 'Created session appears in today table'
    Assert ((Send GET '/api/sessions?date=2000-01-01').Data.Count -eq 0) 'Empty date filter'

    $memberResponse = Send POST '/api/members' @{ name = 'Test Uyesi' } 201
    $memberId = $memberResponse.Data.id
    Assert ($memberResponse.Headers -match "/api/members/$memberId") 'Member Created response has Location'
    Assert ((Send GET "/api/members/$memberId").Data.name -eq 'Test Uyesi') 'Created member is readable'
    $null = Send PUT "/api/members/$memberId" @{ name = 'Guncel Uye' }
    Assert (((Send GET '/api/members').Data | Where-Object id -eq $memberId).name -eq 'Guncel Uye') 'Updated member is returned by list'
    $null = Send PUT "/api/members/$memberId/lessons" @{ lessonTypeIds = @(1, 3) }
    $lessons = (Send GET "/api/members/$memberId/lessons").Data.lessons
    Assert ($lessons.Count -eq 2 -and $lessons[0].name -eq 'Reformer') 'Enrollment replacement is readable with names'
    $null = Send PUT "/api/members/$memberId/monthly-fee" @{ monthlyFee = 2200 }
    Assert ((Send GET "/api/members/$memberId/monthly-fee").Data.monthlyFee -eq 2200) 'Monthly fee update is readable'
    $due = (Send GET "/api/members/$memberId/dues/$period").Data
    Assert ($due.amount -eq 2200 -and -not $due.isPaid -and -not $due.isRecorded) 'Setting a monthly fee does not mark a period paid'
    $null = Send PUT "/api/members/$memberId/dues/$period" @{ amount = 2200; isPaid = $true }
    $due = (Send GET "/api/members/$memberId/dues/$period").Data
    Assert ($due.isPaid -and $due.isRecorded -and $due.amount -eq 2200) 'Paid period is persisted and readable'
    $null = Send PUT "/api/members/$memberId/monthly-fee" @{ monthlyFee = 2500 }
    Assert ((Send GET "/api/members/$memberId/dues/$period").Data.amount -eq 2200) 'Fee changes preserve recorded period amount'
    Assert (-not (Send GET "/api/members/$memberId/dues/2000-01").Data.isPaid) 'Payment status is isolated by period'
    $null = Send PUT "/api/members/$memberId/dues/$period" @{ amount = 2200; isPaid = $false }
    Assert (-not (Send GET "/api/members/$memberId/dues/$period").Data.isPaid) 'Payment status can be corrected to unpaid'
    $null = Send PUT "/api/members/$memberId/lessons" @{ lessonTypeIds = @() }
    Assert ((Send GET "/api/members/$memberId/lessons").Data.lessons.Count -eq 0) 'Empty enrollment list removes registrations'
    $null = Send PUT '/api/trainers/1/fee' @{ hourlyFee = 725.50 }
    Assert ((Send GET '/api/trainers/1/fee').Data.hourlyFee -eq 725.50) 'Trainer fee update is readable'
    Assert ((Send GET '/api/dashboard/summary').Data.members -eq 13) 'Dashboard count reflects member creation'

    $sessionBody.time = '25.90'
    $null = Send POST '/api/sessions' $sessionBody 400
    $sessionBody.time = '12.30'; $sessionBody.roomId = 999
    $null = Send POST '/api/sessions' $sessionBody 400
    $null = Send POST '/api/sessions' @{} 400
    $null = Send POST '/api/members' @{ name = '   ' } 400
    $null = Send PUT "/api/members/$memberId/monthly-fee" @{ monthlyFee = -1 } 400
    $null = Send PUT "/api/members/$memberId/monthly-fee" @{ monthlyFee = 1.001 } 400
    $null = Send PUT '/api/trainers/1/fee' @{} 400
    $null = Send PUT "/api/members/$memberId/dues/$period" @{ amount = 10 } 400
    $null = Send PUT "/api/members/$memberId/lessons" @{ lessonTypeIds = @(999) } 400
    $null = Send PUT "/api/members/$memberId/lessons" @{ lessonTypeIds = @(1, 1) } 400
    $null = Send GET "/api/members/$memberId/dues/2026-13" $null 400
    $null = Send GET '/api/sessions?date=bad' $null 400
    $null = Send GET '/api/sessions?roomId=-1' $null 400
    $null = Send GET '/api/sessions/999999' $null 404
    $null = Send GET '/api/members/999999' $null 404
    $null = Send GET '/api/trainers/999999/fee' $null 404
    $null = Send GET '/api/sessions?roomId=999999' $null 404
    $null = Send PUT '/api/members/999999' @{ name = 'Missing Member' } 404
    $sessionBody.roomId = 1
    $null = Send PUT '/api/sessions/999999' $sessionBody 404
    Assert ((Send GET "/api/sessions/$sessionId").Data.time -eq '11.45') 'Rejected writes did not alter session'
    Assert ((Send GET "/api/members/$memberId/monthly-fee").Data.monthlyFee -eq 2500) 'Rejected writes did not alter fee'

    $swagger = Send GET '/swagger/index.html'
    Assert ($swagger.Raw -match 'Swagger UI') 'Swagger UI HTML is served'
    $null = Send GET '/swagger/swagger-ui-bundle.js'
    $null = Send GET '/swagger/swagger-ui.css'
    $spec = (Send GET '/swagger/v1/swagger.json').Data
    Assert ($null -ne $spec.paths.'/api/dashboard/summary'.get -and $null -ne $spec.paths.'/api/sessions'.post) 'Swagger documents read and write routes'
    $cors = Send OPTIONS '/api/members/1' $null 204 'http://localhost:5173'
    Assert ($cors.Headers -match 'Access-Control-Allow-Origin: http://localhost:5173') 'Configured React origin is allowed'
    $blocked = Send GET '/api/dashboard/summary' $null 200 'https://untrusted.example'
    Assert ($blocked.Headers -notmatch 'Access-Control-Allow-Origin') 'Other origins get no CORS permission'
    Write-Output "SUCCESS: $script:checks checks passed. Memory resets on restart; Postgres persists test changes."
} finally {
    $client.Dispose()
}
