# server.ps1 - the names that all the other scripts use, and four helpers.
# Given to you. Change a name HERE, not in five places.
$ErrorActionPreference = 'Stop'

$SiteName = 'Payroll'
$PoolName = 'Payroll'
$PoolUser = "IIS APPPOOL\$PoolName"      # the account the app runs as
$Root     = 'C:\payroll'                 # everything that is ours
$Database = 'SahelPayrollLive'           # NOT the one you develop with
# SQL Server Express instead of Developer? $env:PAYROLL_SQL = '.\SQLEXPRESS'
$SqlServer = if ($env:PAYROLL_SQL) { $env:PAYROLL_SQL } else { 'localhost' }

# No password in it: Windows itself says who is asking
$Connection = "Server=$SqlServer;Database=$Database;" +
    'Integrated Security=True;TrustServerCertificate=True'

$admin = [Security.Principal.WindowsPrincipal]::new(
    [Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $admin.IsInRole('Administrators')) {
    throw 'Start Windows PowerShell with "Run as administrator".'
}
if ($PSVersionTable.PSVersion.Major -ne 5) {
    throw 'Use Windows PowerShell 5.1 (blue), not PowerShell 7 (black).'
}

# Runs SQL as YOU (an administrator of the database), not as the app
function Invoke-Sql([string] $Sql, [string] $In = 'master') {
    $link = [Data.SqlClient.SqlConnection]::new(
        "Server=$SqlServer;Database=$In;Integrated Security=True")
    try {
        $link.Open()
        $command = $link.CreateCommand()
        $command.CommandText = $Sql
        $command.CommandTimeout = 120
        return $command.ExecuteScalar()
    }
    finally { $link.Dispose() }
}

# Asks for a page. The answer is a status, also when it is an error
function Get-Page([string] $Url) {
    $request = [Net.WebRequest]::CreateHttp($Url)
    $request.AllowAutoRedirect = $false
    $request.Timeout = 60000             # the first request starts the app
    $request.Accept = 'text/html'
    try { $answer = $request.GetResponse() }
    catch [Net.WebException] {
        $answer = $_.Exception.Response
        if (-not $answer) {
            return [pscustomobject]@{ Status = 0; Location = ''
                Text = $_.Exception.Message }
        }
    }
    $reader = [IO.StreamReader]::new($answer.GetResponseStream())
    $page = [pscustomobject]@{
        Status = [int] $answer.StatusCode
        Location = $answer.Headers['Location']
        Text = $reader.ReadToEnd() }
    $answer.Dispose()
    return $page
}

# Off, and on again. Restart-WebAppPool is gentler, but its new process can
# begin a moment too early, with the settings of before
function Restart-Pool {
    if ((Get-WebAppPoolState $PoolName).Value -eq 'Started') {
        Stop-WebAppPool $PoolName
    }
    foreach ($wait in 1..60) {
        if ((Get-WebAppPoolState $PoolName).Value -eq 'Stopped') { break }
        Start-Sleep -Milliseconds 500
    }
    Start-Sleep -Seconds 1
    Start-WebAppPool $PoolName
}

# Track B has a portal in its release: then the API lives under /backend
function Test-Portal([string] $Version) {
    Test-Path "$Root\releases\$Version\portal\index.html"
}
