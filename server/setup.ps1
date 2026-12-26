# setup.ps1 - makes this Windows computer a server for the payroll app.
#   .\server\setup.ps1 -Step 1        one step, or without -Step: all of them
# Every step can run twice: it looks first, and changes only what is missing.
param([ValidateRange(0, 5)] [int] $Step = 0, [string] $Version = 'v1.1.0')
. "$PSScriptRoot\server.ps1"

# ---- TODO 1: IIS itself, and what ASP.NET Core needs from it ----
function Install-Iis {
    if (Get-Command Install-WindowsFeature -ErrorAction SilentlyContinue) {
        # Windows Server
        Install-WindowsFeature Web-Server, Web-Mgmt-Console,
            Web-Scripting-Tools | Out-Null
    }
    else {
        # Windows 11
        $names = 'IIS-WebServer', 'IIS-StaticContent', 'IIS-DefaultDocument',
            'IIS-HttpErrors', 'IIS-HttpLogging', 'IIS-RequestFiltering',
            'IIS-ManagementConsole', 'IIS-ManagementScriptingTools'
        Enable-WindowsOptionalFeature -Online -All -NoRestart `
            -FeatureName $names | Out-Null
    }
    $module = "$env:ProgramFiles\IIS\Asp.Net Core Module\V2\aspnetcorev2.dll"
    if (-not (Test-Path $module)) {
        throw 'Now install the .NET 11 Hosting Bundle, then run step 1 again.'
    }
    Write-Host 'Step 1: IIS and the ASP.NET Core module are here'
}

# ---- TODO 2: an account for the app, folders, and who may do what ----
function New-Folders {
    Import-Module WebAdministration
    if (-not (Test-Path "IIS:\AppPools\$PoolName")) {
        New-WebAppPool $PoolName | Out-Null
    }
    $pool = "IIS:\AppPools\$PoolName"
    Set-ItemProperty $pool managedRuntimeVersion ''     # "No Managed Code"
    Set-ItemProperty $pool processModel.identityType ApplicationPoolIdentity
    Set-ItemProperty $pool processModel.loadUserProfile $true

    foreach ($folder in 'releases', 'data\documents', 'data\mail', 'backups') {
        New-Item "$Root\$folder" -ItemType Directory -Force | Out-Null
    }
    # A new folder on C: may be changed by everybody who can sign in. Not ours:
    icacls $Root /inheritance:r /grant:r `
        '*S-1-5-32-544:(OI)(CI)F' '*S-1-5-18:(OI)(CI)F' `
        "${PoolUser}:(OI)(CI)RX" | Out-Null             # the app: read
    icacls "$Root\data" /grant:r "${PoolUser}:(OI)(CI)M" | Out-Null  # + write
    icacls "$Root\backups" /inheritance:r /grant:r `
        '*S-1-5-32-544:(OI)(CI)F' '*S-1-5-18:(OI)(CI)F' | Out-Null
    Write-Host "Step 2: $PoolUser may read $Root, and write only in data"
}

# ---- TODO 3: the live database, and the little that the app may do in it ----
function New-Database {
    Invoke-Sql "IF DB_ID('$Database') IS NULL CREATE DATABASE [$Database]"
    Invoke-Sql ("IF SUSER_ID('$PoolUser') IS NULL " +
        "CREATE LOGIN [$PoolUser] FROM WINDOWS")
    Invoke-Sql -In $Database ("IF USER_ID('$PoolUser') IS NULL " +
        "CREATE USER [$PoolUser] FOR LOGIN [$PoolUser]; " +
        "ALTER ROLE db_datareader ADD MEMBER [$PoolUser]; " +
        "ALTER ROLE db_datawriter ADD MEMBER [$PoolUser]")
    Write-Host "Step 3: $PoolUser reads and writes rows in $Database"
}

# ---- TODO 4: the settings and the site ----
function Set-Setting([string] $Name, [string] $Value) {
    $list = "system.applicationHost/applicationPools/" +
        "add[@name='$PoolName']/environmentVariables"
    $there = @{ PSPath = 'MACHINE/WEBROOT/APPHOST'
        Filter = $list; Name = '.' }
    Remove-WebConfigurationProperty @there -AtElement @{ name = $Name } `
        -ErrorAction SilentlyContinue -WarningAction SilentlyContinue
    Add-WebConfigurationProperty @there -Value @{
        name = $Name; value = $Value }
}

function New-PayrollSite {
    Import-Module WebAdministration
    $release = "$Root\releases\$Version"
    if (-not (Test-Path "$release\web")) {
        throw "Unpack the release first: there is no $release\web"
    }
    Set-Setting 'ConnectionStrings__Payroll' $Connection
    if (Test-Portal $Version) {
        # The key that signs the tokens. Made here, once, and nobody sees it
        $list = Get-WebConfiguration -PSPath 'MACHINE/WEBROOT/APPHOST' ("system" +
            ".applicationHost/applicationPools/add[@name='$PoolName']" +
            "/environmentVariables/add[@name='Jwt__SigningKey']")
        if (-not $list) {
            $bytes = [byte[]]::new(48)
            [Security.Cryptography.RandomNumberGenerator]::Create().
                GetBytes($bytes)
            Set-Setting 'Jwt__SigningKey' ([Convert]::ToBase64String($bytes))
        }
    }
    else {
        Set-Setting 'Documents__Folder' "$Root\data\documents"
        Set-Setting 'Mail__Folder' "$Root\data\mail"
    }

    if (Get-Website 'Default Web Site') { Remove-Website 'Default Web Site' }
    $front = if (Test-Portal $Version) { "$release\portal" } else {
        "$release\web" }
    if (-not (Get-Website $SiteName)) {
        New-Website $SiteName -Port 80 -PhysicalPath $front `
            -ApplicationPool $PoolName | Out-Null
    }
    Set-ItemProperty "IIS:\Sites\$SiteName" physicalPath $front
    if ((Test-Portal $Version) -and
        -not (Get-WebApplication backend -Site $SiteName)) {
        New-WebApplication backend -Site $SiteName `
            -PhysicalPath "$release\web" -ApplicationPool $PoolName | Out-Null
    }
    # Files are read as the app's account too, not as a guest of Windows
    Set-WebConfigurationProperty -PSPath 'MACHINE/WEBROOT/APPHOST' `
        -Location $SiteName -Name userName -Value '' `
        -Filter system.webServer/security/authentication/anonymousAuthentication
    Restart-Pool
    Write-Host "Step 4: the site $SiteName shows $Version"
}

# ---- TODO 5: HTTPS, for everybody in this network ----
function New-Https {
    Import-Module WebAdministration
    $name = $env:COMPUTERNAME
    $mine = Get-ChildItem Cert:\LocalMachine\My |
        Where-Object { $_.FriendlyName -eq 'Payroll' -and
            $_.NotAfter -gt (Get-Date).AddDays(30) } | Select-Object -First 1
    if (-not $mine) {
        # Every address of this computer: cable, Wi-Fi, hotspot
        $ips = [Net.Dns]::GetHostAddresses($name) |
            Where-Object AddressFamily -eq InterNetwork |
            ForEach-Object { "&IPAddress=$_" }
        $mine = New-SelfSignedCertificate -FriendlyName Payroll `
            -CertStoreLocation Cert:\LocalMachine\My -Subject "CN=$name" `
            -NotAfter (Get-Date).AddMonths(12) -TextExtension @(
                "2.5.29.17={text}DNS=$name&DNS=$name.local&" +
                "DNS=localhost" + (-join $ips))
    }
    # Whoever trusts this file sees no warning. It holds no private key
    Export-Certificate -Cert $mine -FilePath "$Root\payroll.cer" | Out-Null
    Import-Certificate "$Root\payroll.cer" `
        -CertStoreLocation Cert:\LocalMachine\Root | Out-Null

    if (-not (Get-WebBinding $SiteName -Protocol https)) {
        New-WebBinding $SiteName -Protocol https -Port 443
    }
    (Get-WebBinding $SiteName -Protocol https).AddSslCertificate(
        $mine.Thumbprint, 'My')
    Enable-NetFirewallRule -Name 'IIS-WebServerRole-HTTP*-In-TCP'
    Write-Host "Step 5: https://$name (until $($mine.NotAfter.ToString(
        'd MMM yyyy')))"
}

$steps = 'Install-Iis', 'New-Folders', 'New-Database', 'New-PayrollSite',
    'New-Https'
if ($Step -gt 0) { & $steps[$Step - 1] } else { $steps | ForEach-Object { & $_ } }
