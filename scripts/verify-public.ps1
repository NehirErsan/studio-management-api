param([string]$BaseUrl = 'http://localhost:5052', [string]$Origin = 'https://class.example')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
$client = New-Object System.Net.Http.HttpClient
$client.BaseAddress = [Uri]$BaseUrl
$checks = 0
try {
    foreach ($path in @('/api/dashboard/summary', '/api/sessions/today')) {
        $response = $client.GetAsync($path).GetAwaiter().GetResult()
        if ([int]$response.StatusCode -ne 200) { throw "Public GET failed: $path" }
        $data = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json
        if ($path -like '*summary') {
            if ($data.rooms -ne 3 -or $data.members -ne 12 -or $data.trainers -ne 4) { throw 'Synthetic summary mismatch' }
        } else {
            if ($data.Count -ne 2 -or $data[0].time -ne '17.00' -or $data[0].trainer -ne 'Ece') { throw 'Today DTO mismatch' }
        }
        $checks++
        $response.Dispose()
    }
    $privatePaths = @('/api/rooms', '/api/trainers', '/api/trainers/1/fee', '/api/lesson-types',
        '/api/sessions', '/api/sessions/1', '/api/members', '/api/members/1', '/api/members/1/lessons',
        '/api/members/1/monthly-fee', '/api/members/1/dues/2026-12', '/swagger/index.html', '/swagger/v1/swagger.json')
    foreach ($path in $privatePaths) {
        foreach ($method in @('GET','POST','PUT','PATCH','DELETE','HEAD','OPTIONS')) {
            $request = New-Object System.Net.Http.HttpRequestMessage([System.Net.Http.HttpMethod]::new($method), $path)
            $response = $client.SendAsync($request).GetAwaiter().GetResult()
            if ([int]$response.StatusCode -ne 404) { throw "Private endpoint was accessible: $method $path" }
            $checks++; $response.Dispose(); $request.Dispose()
        }
    }
    foreach ($path in @('/api/dashboard/summary', '/api/sessions/today')) {
        foreach ($method in @('POST','PUT','PATCH','DELETE','HEAD')) {
            $request = New-Object System.Net.Http.HttpRequestMessage([System.Net.Http.HttpMethod]::new($method), $path)
            $response = $client.SendAsync($request).GetAwaiter().GetResult()
            if ([int]$response.StatusCode -ne 404) { throw "Public method restriction failed: $method $path" }
            $checks++; $response.Dispose(); $request.Dispose()
        }
        $request = New-Object System.Net.Http.HttpRequestMessage([System.Net.Http.HttpMethod]::Options, $path)
        $request.Headers.Add('Origin', $Origin)
        $request.Headers.Add('Access-Control-Request-Method', 'GET')
        $response = $client.SendAsync($request).GetAwaiter().GetResult()
        if ([int]$response.StatusCode -ne 204 -or $response.Headers.ToString() -notmatch [regex]::Escape("Access-Control-Allow-Origin: $Origin")) { throw 'Public CORS preflight failed' }
        $checks++; $response.Dispose(); $request.Dispose()
    }
    Write-Output "SUCCESS: $checks public checks passed. Only the two synthetic GET routes are accessible."
} finally { $client.Dispose() }
