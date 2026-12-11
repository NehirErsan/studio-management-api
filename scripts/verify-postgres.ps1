param([int]$DatabasePort = 55439, [int]$ApiPort = 5053)
# Geçici PostgreSQL ile, API yeniden başlatıldığında kayıtların kalıp kalmadığını kontrol eder.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$container = 'studio-pg-test-' + [Guid]::NewGuid().ToString('N').Substring(0, 10)
$apiProcess = $null
$baseUrl = "http://localhost:$ApiPort"

function DockerCheck([string[]]$DockerArgs) {
    & docker @DockerArgs
    if ($LASTEXITCODE -ne 0) { throw "Docker command failed: $($DockerArgs[0])" }
}
function Start-TestApi {
    $info = New-Object System.Diagnostics.ProcessStartInfo
    $info.FileName = 'dotnet'
    $info.Arguments = '"' + (Join-Path $root 'bin/Debug/net10.0/StudioManagement.dll') + '"'
    $info.WorkingDirectory = $root
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $info.EnvironmentVariables['ASPNETCORE_ENVIRONMENT'] = 'Development'
    $info.EnvironmentVariables['DOTNET_ENVIRONMENT'] = 'Development'
    $info.EnvironmentVariables['Demo__Public'] = 'false'
    $info.EnvironmentVariables.Remove('RENDER')
    $info.EnvironmentVariables.Remove('DOTNET_RUNNING_IN_CONTAINER')
    $info.EnvironmentVariables['PORT'] = "$ApiPort"
    $info.EnvironmentVariables['Storage__Provider'] = 'Postgres'
    # Yalnızca geçici, loopback'e bağlı test container'ı; gerçek parola/bağlantı yok.
    $info.EnvironmentVariables['ConnectionStrings__StudioDatabase'] = "Host=127.0.0.1;Port=$DatabasePort;Database=studio_test;Username=studio_backend;SSL Mode=Disable;Timeout=5"
    $script:apiProcess = [Diagnostics.Process]::Start($info)
    $script:stdout = $script:apiProcess.StandardOutput.ReadToEndAsync()
    $script:stderr = $script:apiProcess.StandardError.ReadToEndAsync()
    for ($i = 0; $i -lt 40; $i++) {
        if ($script:apiProcess.HasExited) { throw "Test API exited: $($script:stderr.GetAwaiter().GetResult())" }
        try { $null = Invoke-RestMethod "$baseUrl/api/dashboard/getDashboardSummary"; return } catch { Start-Sleep -Milliseconds 250 }
    }
    throw 'Postgres test API did not become ready'
}
function Stop-TestApi {
    if ($script:apiProcess -and -not $script:apiProcess.HasExited) {
        $script:apiProcess.Kill(); $script:apiProcess.WaitForExit()
    }
}
try {
    DockerCheck @('run','--rm','-d','--name',$container,'-p',"127.0.0.1:${DatabasePort}:5432",'-e','POSTGRES_HOST_AUTH_METHOD=trust','-e','POSTGRES_DB=studio_test','postgres:17-alpine')
    $ready = $false
    for ($i = 0; $i -lt 60; $i++) {
        & docker exec $container pg_isready -U postgres -d studio_test *> $null
        if ($LASTEXITCODE -eq 0) { $ready = $true; break }
        Start-Sleep -Milliseconds 500
    }
    if (-not $ready) { throw 'Test PostgreSQL did not become ready' }
    DockerCheck @('exec',$container,'psql','-U','postgres','-d','studio_test','-v','ON_ERROR_STOP=1','-c','CREATE ROLE anon; CREATE ROLE authenticated; CREATE ROLE service_role BYPASSRLS;')
    foreach ($file in @('01_schema.sql','02_seed.sql')) {
        DockerCheck @('cp',(Join-Path $root "database/$file"),"${container}:/tmp/$file")
        DockerCheck @('exec',$container,'psql','-U','postgres','-d','studio_test','-v','ON_ERROR_STOP=1','-f',"/tmp/$file")
    }
    Start-TestApi
    & (Join-Path $PSScriptRoot 'verify-api.ps1') -BaseUrl $baseUrl
    Stop-TestApi
    Start-TestApi
    $member = Invoke-RestMethod "$baseUrl/api/members/getMemberById/13"
    $fee = Invoke-RestMethod "$baseUrl/api/members/getMemberMonthlyFee/13"
    $session = Invoke-RestMethod "$baseUrl/api/sessions/getSessionById/5"
    if ($member.name -ne 'Guncel Uye' -or $fee.monthlyFee -ne 2500 -or $session.time -ne '11.45') { throw 'Restart persistence failed' }
    Write-Output 'PASS: Member, monthly fee and session persisted across API restart.'
    DockerCheck @('exec',$container,'psql','-U','postgres','-d','studio_test','-v','ON_ERROR_STOP=1','-f','/tmp/02_seed.sql')
    if ((Invoke-RestMethod "$baseUrl/api/members/getMemberById/13").name -ne 'Guncel Uye' -or (Invoke-RestMethod "$baseUrl/api/dashboard/getDashboardSummary").members -ne 13) { throw 'Seed rerun overwrote data' }
    Write-Output 'PASS: Seed rerun preserved existing data.'
    $securitySql = @'
DO $$
DECLARE role_name text;
BEGIN
  FOREACH role_name IN ARRAY ARRAY['anon','authenticated','service_role'] LOOP
    IF has_schema_privilege(role_name, 'studio', 'USAGE') OR has_table_privilege(role_name, 'studio.members', 'SELECT') THEN
      RAISE EXCEPTION 'Data API role has private access';
    END IF;
  END LOOP;
  IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'studio_backend' AND (rolsuper OR rolbypassrls OR rolcreatedb OR rolcreaterole)) THEN
    RAISE EXCEPTION 'Backend has excessive privileges';
  END IF;
  IF (SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='studio' AND c.relkind='r' AND c.relrowsecurity AND c.relforcerowsecurity) <> 7 THEN
    RAISE EXCEPTION 'RLS missing';
  END IF;
  IF has_schema_privilege('studio_backend', 'studio', 'CREATE') OR has_table_privilege('studio_backend', 'studio.members', 'DELETE') OR has_table_privilege('studio_backend', 'studio.members', 'TRUNCATE') THEN
    RAISE EXCEPTION 'Backend has excessive write privileges';
  END IF;
END $$;
'@
    DockerCheck @('exec',$container,'psql','-U','postgres','-d','studio_test','-v','ON_ERROR_STOP=1','-c',$securitySql)
    Write-Output 'PASS: RLS and least-privilege roles verified in isolated PostgreSQL.'
    Write-Output 'SUCCESS: PostgreSQL HTTP, persistence, seed and access checks passed.'
} finally {
    Stop-TestApi
    & docker rm -f $container *> $null
}
