# break-iis.ps1 - breaks YOUR server, so that you can find out why (Friday).
#   .\server\break-iis.ps1 -Case 3      cases 1 to 6, one at a time
#   .\server\break-iis.ps1 -Repair      everything as it was
# Do not read on: the cases are more fun, and you learn more, without.
param([ValidateRange(1, 6)] [int] $Case, [switch] $Repair)
. "$PSScriptRoot\server.ps1"
Import-Module WebAdministration
$path = (Get-Item "IIS:\Sites\$SiteName").physicalPath
$release = Split-Path $path
$portal = Test-Path "$release\portal\index.html"
$safe = "$Root\backups\before-break"
$app = "$release\web\$(if ($portal) { 'Payroll.Web' } else { 'Payroll.Mvc' })"
$settings = "system.applicationHost/applicationPools/" +
    "add[@name='$PoolName']/environmentVariables"
$server = @{ PSPath = 'MACHINE/WEBROOT/APPHOST'; Filter = $settings; Name = '.' }

function Repair-All {
    if (-not (Test-Path $safe)) { return }
    Copy-Item "$safe\web.config" $path -Force
    Copy-Item "$safe\*.runtimeconfig.json" "$release\web" -Force
    if ($portal) { Copy-Item "$safe\config.json" $path -Force }
    Remove-WebConfigurationProperty @server `
        -AtElement @{ name = 'ConnectionStrings__Payroll' } `
        -ErrorAction SilentlyContinue -WarningAction SilentlyContinue
    Add-WebConfigurationProperty @server -Value @{
        name = 'ConnectionStrings__Payroll'; value = $Connection }
    Invoke-Sql "ALTER LOGIN [$PoolUser] ENABLE"
    icacls "$Root\data" /grant:r "${PoolUser}:(OI)(CI)M" | Out-Null
    if ((Get-WebAppPoolState $PoolName).Value -ne 'Started') {
        Start-WebAppPool $PoolName }
    Restart-WebAppPool $PoolName
    Remove-Item $safe -Recurse
}

Repair-All
if ($Repair) { Write-Host 'Everything is as it was.'; return }
if (-not $Case) { throw 'Which one? -Case 1 to 6, or -Repair' }

New-Item $safe -ItemType Directory -Force | Out-Null
Copy-Item "$path\web.config", "$app.runtimeconfig.json" $safe
if ($portal) { Copy-Item "$path\config.json" $safe }
switch ($Case) {
    1 { Stop-WebAppPool $PoolName }
    2 { $xml = Get-Content "$path\web.config" -Raw
        Set-Content "$path\web.config" ($xml -replace '</system.webServer>',
            '<payrollCache on="true" /></system.webServer>') }
    3 { Remove-WebConfigurationProperty @server `
            -AtElement @{ name = 'ConnectionStrings__Payroll' }
        Restart-WebAppPool $PoolName }
    4 { $json = Get-Content "$app.runtimeconfig.json" -Raw
        Set-Content "$app.runtimeconfig.json" ($json -replace '11\.0\.0', '12.0.0')
        Restart-WebAppPool $PoolName }
    5 { Invoke-Sql "ALTER LOGIN [$PoolUser] DISABLE"
        Restart-WebAppPool $PoolName }
    6 { if ($portal) {
            Set-Content "$path\config.json" '{ "apiUrl": "/api" }' }
        else { icacls "$Root\data" /grant:r "${PoolUser}:(OI)(CI)RX" | Out-Null } }
}
Write-Host "Case $Case is ready. Open the app, use it, and write down what you see."
