# iis-check.ps1 - twelve questions about your server. It only looks.
#   .\server\iis-check.ps1
. "$PSScriptRoot\server.ps1"
Import-Module WebAdministration
$script:passed = 0; $script:failed = 0

function Check([string] $What, [scriptblock] $Is) {
    $ok = $false
    try { $ok = [bool] (& $Is) } catch { $why = $_.Exception.Message }
    if ($ok) { $script:passed++; Write-Host "  ok    $What" }
    else { $script:failed++; Write-Host "  FAIL  $What  $why" }
}

$path = if (Get-Website $SiteName) {
    (Get-Item "IIS:\Sites\$SiteName").physicalPath } else { 'C:\none\none' }
$release = Split-Path $path
$portal = Test-Path "$release\portal\index.html"
$pool = if (Test-Path "IIS:\AppPools\$PoolName") {
    Get-Item "IIS:\AppPools\$PoolName" }
$health = if ($portal) { '/backend/health' } else { '/health' }
$home1 = Get-Page 'https://localhost/'

Write-Host "The server $env:COMPUTERNAME, release $(Split-Path $release -Leaf)"
Write-Host ''
Write-Host 'The app and its account (TODOs 1 to 4)'
Check 'the app pool runs as itself, not as an administrator' {
    $pool.processModel.identityType -eq 'ApplicationPoolIdentity' }
Check 'it cannot change its own program' {
    $rules = (Get-Acl "$release\web").Access | Where-Object {
        $_.IdentityReference.Value -notmatch 'Administrators|SYSTEM' }
    $write = [Security.AccessControl.FileSystemRights] 'WriteData, Delete'
    -not ($rules | Where-Object { $_.FileSystemRights -band $write }) }
Check 'it signs in to SQL Server as itself, and is no owner there' {
    (Invoke-Sql "SELECT IS_SRVROLEMEMBER('sysadmin', '$PoolUser')") -eq 0 -and
    (Invoke-Sql -In $Database ("SELECT COUNT(*) FROM sys.database_role_members" +
        " WHERE member_principal_id = USER_ID('$PoolUser') AND " +
        "USER_NAME(role_principal_id) IN ('db_owner', 'db_ddladmin')")) -eq 0 }
Check 'no secret in the files of the release' {
    -not (Get-ChildItem "$release\web", "$release\portal" -Recurse `
        -Include *.config, *.json -ErrorAction SilentlyContinue |
        Select-String 'password=|pwd=|SigningKey') }
Check 'no error details for visitors' {
    -not (Get-ChildItem $release -Recurse -Filter web.config |
        Select-String 'Development|DETAILEDERRORS|errorMode="Detailed"') }

Write-Host 'HTTPS (TODOs 5 to 7)'
Check 'https://localhost answers' { $home1.Status -in 200, 302 }
Check 'the certificate has the name of this computer, for 30 days or more' {
    $bound = (Get-WebBinding $SiteName -Protocol https).certificateHash
    $mine = Get-Item "Cert:\LocalMachine\My\$bound"
    $mine.DnsNameList.Unicode -contains $env:COMPUTERNAME -and
        $mine.NotAfter -gt (Get-Date).AddDays(30) }
Check 'http:// is sent on to https://' {
    $page = Get-Page 'http://localhost/health'
    $page.Status -in 301, 308 -and $page.Location -like 'https://*' }
Check 'F5 on a page: the portal, or the way to sign in' {
    $page = Get-Page 'https://localhost/runs/2027-03'
    $file = Get-Page 'https://localhost/main-GONE.js'
    if ($portal) {
        $page.Text -match 'Sahel Fresh Foods' -and $file.Status -eq 404 }
    else { $page.Location -like '*/account/sign-in*' } }

Write-Host 'Every day (TODOs 8 to 10)'
Check "$health says Healthy: app and database" {
    (Get-Page "https://localhost$health").Text.Trim() -eq 'Healthy' }
Check 'the release before this one is still there: a way back' {
    @(Get-ChildItem "$Root\releases" -Directory).Count -ge 2 }
Check 'a backup that is younger than a week' {
    Get-ChildItem "$Root\backups\*.bak" | Where-Object {
        $_.LastWriteTime -gt (Get-Date).AddDays(-7) } }

Write-Host ''
Write-Host "$script:passed passed, $script:failed failed"
if ($script:failed -gt 0) { exit 1 }
