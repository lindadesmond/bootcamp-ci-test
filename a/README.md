# Week 17 reference, Track A: MVC

The top folder of the repository, as it looks after Week 17. New since Week 16:

- `server/`: `setup.ps1` (TODOs 1 to 5), `deploy.ps1` (TODO 8), and the given
  scripts `server.ps1`, `iis-check.ps1`, `break-iis.ps1`
- `Payroll/src/Payroll.Mvc/web.config` (http to https, headers), `DatabaseHealthCheck.cs`, `/health` in `PayrollMvc.cs`, two tests in `HealthTests.cs`

On a Windows computer, in Windows PowerShell 5.1 as administrator:

```
Set-ExecutionPolicy -Scope Process Bypass
.\server\setup.ps1 -Step 1      (then the Hosting Bundle, URL Rewrite, step 1 again)
.\server\setup.ps1 -Step 2      (then unpack v1.1.0 into C:\payroll\releases)
.\server\setup.ps1 -Step 3      (then db migrate, db import, users add: booklet 1.4)
.\server\setup.ps1 -Step 4 -Version v1.1.0
.\server\setup.ps1 -Step 5
.\server\deploy.ps1 -Version v1.2.0 -From C:\releases\v1.2.0
.\server\iis-check.ps1
```

`https://localhost/health` says Healthy. How to run and test the app on your own
computer is in `Payroll/README.md`.
