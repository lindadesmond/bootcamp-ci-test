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
    # a) Every line of SHA256SUMS.txt: is Get-FileHash the same? If not: throw
    # b) Is this version here already? throw. Never write over a release
    # c) Expand-Archive web, cli (and portal) into $release\web, ...
    # d) Track B: $release\portal\config.json says "/backend/api"
    throw 'TODO: Expand-Release'
}

# ---- TODO 8b: a way back for the data, then the new tables ----
function Update-Database {
    # a) BACKUP DATABASE ... TO DISK ... WITH CHECKSUM, with Invoke-Sql.
    #    SQL Server writes the file itself, into ITS folder: ask for
    #    SERVERPROPERTY('InstanceDefaultBackupPath'), then Move-Item
    # b) $env:ConnectionStrings__Payroll = $Connection
    #    dotnet "$release\cli\Payroll.Cli.dll" db migrate | Out-Host
    # c) $LASTEXITCODE not 0: throw. The old release is still running
    throw 'TODO: Update-Database'
}

# ---- TODO 8c: switch; look; and back when it is not well ----
function Switch-To([string] $To) {
    # The site (and for Track B the application backend) shows another folder:
    # Set-ItemProperty ... physicalPath. Then Restart-Pool (server.ps1)
    throw 'TODO: Switch-To'
}

function Get-Current {
    $path = (Get-Item "IIS:\Sites\$SiteName").physicalPath
    return Split-Path (Split-Path $path) -Leaf
}

function Test-Healthy([string] $Of) {
    # Five tries, two seconds between them: does Get-Page
    # "https://localhost/health" (Track B: /backend/health) answer 200?
    # return $true, or $false
    throw 'TODO: Test-Healthy'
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
