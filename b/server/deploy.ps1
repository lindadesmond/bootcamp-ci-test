# deploy.ps1 - puts a release on this server; back again when it is not well.
#   .\server\deploy.ps1 -Version v1.2.0 -From C:\Users\me\Downloads\v1.2.0
#   .\server\deploy.ps1 -Version v1.1.0 -Back       the old one, at once
# -From: the folder with the zips and SHA256SUMS.txt of the release:
#   gh release download v1.2.0 --dir C:\Users\me\Downloads\v1.2.0
param([Parameter(Mandatory)] [ValidatePattern('^v\d+\.\d+\.\d+$')]
    [string] $Version, [string] $From, [switch] $Back)
. "$PSScriptRoot\server.ps1"
Import-Module WebAdministration
$release = "$Root\releases\$Version"

# ---- TODO 8a: only what the pipeline made, and nothing that is broken ----
function Expand-Release {
    foreach ($line in Get-Content "$From\SHA256SUMS.txt") {
        $sum, $file = $line -split '\s+\*?', 2
        $real = (Get-FileHash "$From\$file" -Algorithm SHA256).Hash
        if ($real -ne $sum) { throw "$file is not the file of the release" }
    }
    if (Test-Path $release) { throw "$Version is here already: use -Back" }
    foreach ($part in 'web', 'cli', 'portal') {
        $zip = "$From\payroll-$part-$Version.zip"
        if (Test-Path $zip) { Expand-Archive $zip "$release\$part" }
    }
    # What differs from one server to the next is not in the build (Week 14)
    if (Test-Portal $Version) {
        Set-Content "$release\portal\config.json" '{ "apiUrl": "/backend/api" }'
    }
    Write-Host "1. $Version is unpacked, and complete"
}

# ---- TODO 8b: a way back for the data, then the new tables ----
function Update-Database {
    $file = "$Database-$(Get-Date -Format yyyyMMdd-HHmmss).bak"
    # SQL Server writes this file itself, with its own account
    $folder = Invoke-Sql ("SELECT CAST(SERVERPROPERTY(" +
        "'InstanceDefaultBackupPath') AS nvarchar(400))")
    Invoke-Sql ("BACKUP DATABASE [$Database] " +
        "TO DISK = '$folder\$file' WITH CHECKSUM")
    Move-Item "$folder\$file" "$Root\backups\"
    Write-Host "2. Backup: $Root\backups\$file"

    $env:ConnectionStrings__Payroll = $Connection
    # As YOU: the app itself may not change tables
    dotnet "$release\cli\Payroll.Cli.dll" db migrate | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'The migration failed.' }
    Write-Host '3. The database is up to date'
}

# ---- TODO 8c: switch; look; and back when it is not well ----
function Switch-To([string] $To) {
    $portal = Test-Portal $To
    $front = if ($portal) { 'portal' } else { 'web' }
    Set-ItemProperty "IIS:\Sites\$SiteName" physicalPath "$Root\releases\$To\$front"
    if ($portal) {
        Set-ItemProperty "IIS:\Sites\$SiteName\backend" physicalPath `
            "$Root\releases\$To\web"
    }
    Restart-Pool
}

function Get-Current {
    $path = (Get-Item "IIS:\Sites\$SiteName").physicalPath
    return Split-Path (Split-Path $path) -Leaf
}

function Test-Healthy([string] $Of) {
    $path = if (Test-Portal $Of) { '/backend/health' } else { '/health' }
    foreach ($try in 1..5) {
        $page = Get-Page "https://localhost$path"
        if ($page.Status -eq 200) { return $true }
        Start-Sleep -Seconds 2
    }
    Write-Host "   $path answers $($page.Status)"
    return $false
}

if ($Back) {
    if (-not (Test-Path $release)) { throw "There is no $release" }
    Switch-To $Version
    Write-Host "$SiteName shows $Version again. Open it and look."
    return
}
$old = Get-Current
Expand-Release
try {
    Update-Database
    Switch-To $Version
    if (-not (Test-Healthy $Version)) { throw 'It is not well.' }
}
catch {
    if ((Get-Current) -ne $old) { Switch-To $old }
    Remove-Item $release -Recurse           # so that you can try again
    throw "$Version is not live, $old is. $_"
}
Write-Host "4. $SiteName shows $Version. Before: $old"
