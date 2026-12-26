# BUG HUNT. "It works, do not touch it!" A colleague installed the payroll app
# with these commands, and it runs. It has EIGHT mistakes. Five let strangers
# or thieves in; three will cost you a night, one day.
# Do not run it. Read it.
Import-Module WebAdministration

# The app had no right to write its files, so:
New-Item C:\inetpub\payroll -ItemType Directory -Force
icacls C:\inetpub\payroll /grant 'Everyone:(OI)(CI)F'

New-WebAppPool Payroll
Set-ItemProperty IIS:\AppPools\Payroll managedRuntimeVersion ''
Set-ItemProperty IIS:\AppPools\Payroll processModel.identityType LocalSystem

# The new version, over the old one
Copy-Item "$HOME\source\Payroll\src\Payroll.Mvc\bin\Release\net11.0\*" `
    C:\inetpub\payroll -Recurse -Force

$config = @'
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <system.webServer>
    <handlers>
      <add name="aspNetCore" path="*" verb="*"
           modules="AspNetCoreModuleV2" resourceType="Unspecified" />
    </handlers>
    <aspNetCore processPath="dotnet" arguments=".\Payroll.Mvc.dll"
                stdoutLogEnabled="true" stdoutLogFile=".\logs\stdout"
                hostingModel="inprocess">
      <environmentVariables>
        <environmentVariable name="ASPNETCORE_ENVIRONMENT"
                             value="Development" />
        <environmentVariable name="ConnectionStrings__Payroll"
            value="Server=localhost;Database=SahelPayroll;User Id=sa;Password=Payroll-2027;TrustServerCertificate=True" />
      </environmentVariables>
    </aspNetCore>
  </system.webServer>
</configuration>
'@
Set-Content C:\inetpub\payroll\web.config $config

New-Website Payroll -Port 80 -PhysicalPath C:\inetpub\payroll `
    -ApplicationPool Payroll

# The new tables, while people are working
dotnet C:\inetpub\payroll-cli\Payroll.Cli.dll db migrate
