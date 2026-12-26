# setup.ps1 - makes this Windows computer a server for the payroll app.
#   .\server\setup.ps1 -Step 1        one step, or without -Step: all of them
# Every step can run twice: it looks first, and changes only what is missing.
param([ValidateRange(0, 5)] [int] $Step = 0, [string] $Version = 'v1.1.0')
. "$PSScriptRoot\server.ps1"

# ---- TODO 1: IIS itself, and what ASP.NET Core needs from it ----
function Install-Iis {
    # Windows 11: Enable-WindowsOptionalFeature -Online -All -NoRestart
    #   -FeatureName IIS-WebServer, IIS-StaticContent, IIS-DefaultDocument,
    #   IIS-HttpErrors, IIS-HttpLogging, IIS-RequestFiltering,
    #   IIS-ManagementConsole, IIS-ManagementScriptingTools
    # Then install the .NET 11 Hosting Bundle, AFTER IIS, by hand. Is it here?
    #   "$env:ProgramFiles\IIS\Asp.Net Core Module\V2\aspnetcorev2.dll"
    throw 'TODO: Install-Iis'
}

# ---- TODO 2: an account for the app, folders, and who may do what ----
function New-Folders {
    # a) The app pool: New-WebAppPool, then three Set-ItemProperty on
    #    IIS:\AppPools\$PoolName : managedRuntimeVersion (empty),
    #    processModel.identityType, processModel.loadUserProfile
    # b) The folders: releases, data\documents, data\mail, backups
    # c) Who may do what, with icacls (booklet 1.4): administrators and Windows
    #    everything; the app reads; it writes only in data; nothing in backups
    throw 'TODO: New-Folders'
}

# ---- TODO 3: the live database, and the little that the app may do in it ----
function New-Database {
    # Three times Invoke-Sql, and each one looks first (IF ... IS NULL):
    # a) CREATE DATABASE
    # b) CREATE LOGIN [IIS APPPOOL\Payroll] FROM WINDOWS
    # c) -In $Database: CREATE USER, and the roles db_datareader, db_datawriter
    throw 'TODO: New-Database'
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
    # a) Set-Setting (above) for ConnectionStrings__Payroll. Then Track A:
    #    Documents__Folder, Mail__Folder. Track B: Jwt__SigningKey, 48 random
    #    bytes in Base64, and only when there is none yet
    # b) Remove-Website "Default Web Site"; New-Website $SiteName -Port 80
    #    Track A shows releases\$Version\web, Track B ...\portal
    # c) Track B: New-WebApplication backend, for the API in ...\web
    # d) anonymousAuthentication: userName empty (booklet 1.6)
    # e) Restart-Pool (it is in server.ps1)
    throw 'TODO: New-PayrollSite'
}

# ---- TODO 5: HTTPS, for everybody in this network ----
function New-Https {
    # a) New-SelfSignedCertificate, with the names of this computer
    # b) Export-Certificate to $Root\payroll.cer, Import-Certificate to
    #    Cert:\LocalMachine\Root
    # c) New-WebBinding -Protocol https -Port 443, then AddSslCertificate
    # d) Enable-NetFirewallRule
    throw 'TODO: New-Https'
}

$steps = 'Install-Iis', 'New-Folders', 'New-Database', 'New-PayrollSite',
    'New-Https'
if ($Step -gt 0) { & $steps[$Step - 1] } else { $steps | ForEach-Object { & $_ } }
