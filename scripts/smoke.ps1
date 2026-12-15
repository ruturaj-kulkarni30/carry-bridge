$ErrorActionPreference = 'Stop'
$base = 'https://localhost:7243'
# Uses the trusted local development certificate; no TLS verification bypass.
$status = Invoke-RestMethod "$base/api/v1/status"
if ($status.environment -ne 'local-development') { throw 'Unexpected status response' }
function Expect-Status([string]$Path, [string]$Method, [int]$Expected) {
    $actual = 0
    try { $r = Invoke-WebRequest -Uri "$base$Path" -Method $Method -UseBasicParsing; $actual = [int]$r.StatusCode }
    catch {
        if ($null -eq $_.Exception.Response) { throw }
        $actual = [int]$_.Exception.Response.StatusCode
    }
    if ($actual -ne $Expected) { throw "$Method $Path expected $Expected, got $actual" }
    Write-Host "PASS $Method $Path => $actual"
}
Expect-Status '/api/v1/me' 'GET' 401
Expect-Status '/api/v1/me/export' 'GET' 401
Expect-Status '/api/v1/auth/google' 'POST' 400
Expect-Status '/api/does-not-exist' 'GET' 404
$csrf = Invoke-RestMethod "$base/api/v1/auth/csrf"
if ([string]::IsNullOrWhiteSpace($csrf.token)) { throw 'CSRF token missing' }
Write-Host 'PASS CSRF token issued. Complete authenticated checks in docs/TEST-CHECKLIST.md.'
