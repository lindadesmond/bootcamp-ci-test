. "$PSScriptRoot\server.ps1"
$old = $env:OLD; $new = $env:NEW; $b = $env:T -eq 'b'
$ErrorActionPreference='Continue'
trap { "TRAP line $($_.InvocationInfo.ScriptLineNumber): $_"; continue }
function Say($t) { Write-Host "`n##### $t" }
function Show($u) { $p = Get-Page $u; $x = ($p.Text -replace '(?s)<style.*?</style>','' -replace '<[^>]+>',' ' -replace '\s+',' ').Trim()
  Write-Host "$u -> $($p.Status) $($p.Location) | $($x.Substring(0,[Math]::Min(420,$x.Length)))" }
Say 'parse'
Get-ChildItem "$PSScriptRoot\..\starter", "$PSScriptRoot\..\$env:T\server" -Recurse -Filter *.ps1 | ForEach-Object { $e = $null; [void][Management.Automation.Language.Parser]::ParseFile($_.FullName, [ref]$null, [ref]$e); "$($_.Name): $($e.Count) mistakes" }
try { & "$PSScriptRoot\..\starter\server\setup.ps1" -Step 2 } catch { "STARTER: $_" }
Say 'unpack old'
New-Item "$Root\releases\$old" -ItemType Directory -Force | Out-Null
foreach ($x in 'web','cli','portal') { $z = "C:\dl\old\payroll-$x-$old.zip"; if (Test-Path $z) { Expand-Archive $z "$Root\releases\$old\$x" } }
& "$PSScriptRoot\setup.ps1" -Step 2; icacls $Root; icacls "$Root\data"; icacls "$Root\releases\$old\web\web.config"
& "$PSScriptRoot\setup.ps1" -Step 3
$env:ConnectionStrings__Payroll = $Connection
dotnet "$Root\releases\$old\cli\Payroll.Cli.dll" db migrate
foreach ($m in '2027-01','2027-02','2027-03') { dotnet "$Root\releases\$old\cli\Payroll.Cli.dll" db import "$PSScriptRoot\..\$env:T\Payroll\src\Payroll.Cli\samples\$m" $m; dotnet "$Root\releases\$old\cli\Payroll.Cli.dll" db run $m | Select-Object -Last 2 }
foreach ($u in @('test.pay','Payroll'),@('test.hr','HR')) { cmd /c "echo Correct-Horse-27| dotnet $Root\releases\$old\cli\Payroll.Cli.dll users add $($u[0]) $($u[1])"  }
$env:ConnectionStrings__Payroll = $null
& "$PSScriptRoot\setup.ps1" -Step 4 -Version $old
Show 'http://localhost/'; Show 'http://localhost/account/sign-in'; Show 'http://localhost/backend/health'; Show 'http://localhost/runs/2027-03'
& "$PSScriptRoot\setup.ps1" -Step 5
Get-NetFirewallRule -Name 'IIS-WebServerRole-HTTP*' | Format-Table Name, Enabled, Profile
Show 'https://localhost/'; Show "https://$env:COMPUTERNAME/"
Say 'all steps a second time'
& "$PSScriptRoot\setup.ps1" -Version $old
Say 'check before v-new'; & "$PSScriptRoot\iis-check.ps1"
Say 'deploy without URL Rewrite'
try { & "$PSScriptRoot\deploy.ps1" -Version $new -From C:\dl\new } catch { "THROWN: $_" }
Show 'https://localhost/'
Say 'install URL Rewrite, deploy the same again'
Start-Process msiexec '/i C:\dl\rewrite.msi /quiet /norestart' -Wait
try { & "$PSScriptRoot\deploy.ps1" -Version $new -From C:\dl\new } catch { "THROWN: $_" }
Show 'http://localhost/runs/2027-03?x=1'; Show 'https://localhost/'; Show 'https://localhost/health'; Show 'https://localhost/backend/health'; Show 'https://localhost/runs/2027-03'; Show 'https://localhost/main-GONE.js'
if (-not $b) { foreach ($f in 'lib/bootstrap/dist/css/bootstrap.min.css','lib/jquery/dist/jquery.min.js') { "$f $(curl.exe -sk -o NUL -w '%{http_code} %{size_download}' https://localhost/$f)" } }
curl.exe -skI https://localhost/ | Select-Object -First 20
Say 'sign in, use, recycle'
$s = New-Object Microsoft.PowerShell.Commands.WebRequestSession
if ($b) {
  $body = @{ userName='test.pay'; password='Correct-Horse-27' } | ConvertTo-Json
  try { $t = Invoke-RestMethod https://localhost/backend/api/auth/sign-in -Method Post -Body $body -ContentType application/json; $t | Get-Member -MemberType NoteProperty | Select-Object -Expand Name
    foreach ($m in 'DELETE','PUT') { "$m without a token: $(curl.exe -sk -X $m -o NUL -w '%{http_code}' -H 'Content-Length: 0' https://localhost/backend/api/employees/SF001)" }; $r = Invoke-RestMethod https://localhost/backend/api/runs -Headers @{ Authorization = "Bearer $($t.accessToken)" }; $r | ConvertTo-Json -Depth 4 | Select-Object -First 1 | ForEach-Object { $_.Substring(0,300) } } catch { "SIGNIN: $_" }
  Get-Content "$Root\releases\$new\portal\config.json"
} else {
  $id = Invoke-Sql -In $Database "SELECT TOP 1 StaffId FROM Employees ORDER BY StaffId"; "employee $id"
  Set-Content C:\dl\letter.pdf '%PDF-1.4 test' -Encoding Ascii
  function Token($u) { [regex]::Match((curl.exe -sk -b C:\dl\c.txt -c C:\dl\c.txt $u | Out-String),'__RequestVerificationToken"[^>]*value="([^"]+)"').Groups[1].Value }
  function Upload { $k = Token "https://localhost/employees/$id/documents"
    $o = curl.exe -sk -b C:\dl\c.txt -c C:\dl\c.txt -w 'STATUS %{http_code}' -F "File=@C:\dl\letter.pdf;type=application/pdf" -F Kind=0 --form-string "__RequestVerificationToken=$k" "https://localhost/employees/$id/documents" | Out-String
    "upload: $(($o -replace '(?s)<head.*?</head>','' -replace '<[^>]+>',' ' -replace '\s+',' ').Trim())" }
  $k = Token 'https://localhost/account/sign-in'
  curl.exe -sk -b C:\dl\c.txt -c C:\dl\c.txt -o NUL -w 'signed in: %{http_code} %{redirect_url}\n' --data-urlencode "UserName=test.hr" --data-urlencode "Password=Correct-Horse-27" --data-urlencode "__RequestVerificationToken=$k" https://localhost/account/sign-in
  Restart-Pool
  curl.exe -sk -b C:\dl\c.txt -o NUL -w 'after a restart of the pool: %{http_code} %{redirect_url}\n' https://localhost/employees
  Upload; Get-ChildItem "$Root\data" -Recurse -File | ForEach-Object { $_.FullName }
}
Say 'check'; & "$PSScriptRoot\iis-check.ps1"
foreach ($c in 1..6) {
  Say "CASE $c"; $since = Get-Date; Start-Sleep 1
  & "$PSScriptRoot\break-iis.ps1" -Case $c
  if ($b) { Show 'https://localhost/'; Show 'https://localhost/backend/health'; Show 'https://localhost/config.json'; Show 'https://localhost/api/auth/me' } else { Show 'https://localhost/account/sign-in'; Show 'https://localhost/health'; if ($c -eq 6) { Upload } }
  Get-EventLog Application -After $since -ErrorAction SilentlyContinue | Where-Object { $_.Source -match 'IIS|ASP|\.NET|MSSQL' -and $_.EntryType -ne 'Information' } | Select-Object -First 3 | ForEach-Object { "EVENT $($_.Source) $($_.EntryType) $($_.EventID): $($_.Message.Substring(0,[Math]::Min(700,$_.Message.Length)))" }
  Get-EventLog System -After $since -ErrorAction SilentlyContinue | Where-Object { $_.Source -match 'WAS|W3SVC' } | Select-Object -First 2 | ForEach-Object { "SYSEVENT $($_.Source) $($_.EntryType): $($_.Message)" }
}
& "$PSScriptRoot\break-iis.ps1" -Repair
Say 'check after repair'; & "$PSScriptRoot\iis-check.ps1"
Say 'restore'
$bak = Get-ChildItem "$Root\backups\*.bak" | Sort-Object LastWriteTime | Select-Object -Last 1; icacls $bak.FullName
$dir = Invoke-Sql "SELECT CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(400))"
Invoke-Sql "RESTORE DATABASE SahelPayrollTest FROM DISK = '$($bak.FullName)' WITH MOVE '$Database' TO '${dir}SahelPayrollTest.mdf', MOVE '${Database}_log' TO '${dir}SahelPayrollTest_log.ldf'"
"restored: $(Invoke-Sql -In SahelPayrollTest 'SELECT COUNT(*) FROM Employees') live: $(Invoke-Sql -In $Database 'SELECT COUNT(*) FROM Employees')"
Say 'who runs it'; Get-CimInstance Win32_Process -Filter "Name='w3wp.exe'" | ForEach-Object { (Invoke-CimMethod -InputObject $_ -MethodName GetOwner).User }
Say 'back'; & "$PSScriptRoot\deploy.ps1" -Version $old -Back; Show 'https://localhost/'
& "$PSScriptRoot\deploy.ps1" -Version $new -Back; Show 'https://localhost/'
Get-ChildItem C:\inetpub\logs\LogFiles -Recurse -File | ForEach-Object { Get-Content $_.FullName | Select-Object -Last 6 }
Say 'who am i'
Import-Module WebAdministration
dotnet publish "$PSScriptRoot\..\who\WhoAmI.cs" -o C:\who-am-i | Select-Object -Last 1
New-WebAppPool WhoAmI | Out-Null; New-Website WhoAmI -Port 8081 -PhysicalPath C:\who-am-i -ApplicationPool WhoAmI | Out-Null; Start-Sleep 2
(Get-Page 'http://localhost:8081/').Text
icacls C:\who-am-i
Set-ItemProperty IIS:\AppPools\WhoAmI processModel.identityType LocalSystem; Start-Sleep 3; (Get-Page 'http://localhost:8081/').Text
Set-ItemProperty IIS:\AppPools\WhoAmI processModel.identityType ApplicationPoolIdentity
Set-Content C:\who-am-i\break.txt x; $since = Get-Date; Stop-WebAppPool WhoAmI; Start-Sleep 3; Start-WebAppPool WhoAmI; Show 'http://localhost:8081/'
Get-EventLog Application -After $since | Where-Object { $_.Source -match 'IIS|\.NET' } | Select-Object -First 4 | ForEach-Object { "EVENT $($_.Source) $($_.EntryType) $($_.EventID): $($_.Message)" }
Get-WinEvent -FilterHashtable @{ LogName='Application'; ProviderName='IIS AspNetCore Module V2' } -MaxEvents 2 | Format-List TimeCreated, Id, LevelDisplayName
exit 0
