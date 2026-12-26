# Week 17: live

The same starter for both tracks. It **adds** files to your own repository
`enterprise-payroll`; it replaces nothing of yours.

| File | What it is |
|---|---|
| `server/server.ps1` | the names that all scripts use (given) |
| `server/setup.ps1` | TODOs 1 to 5: this computer becomes a server |
| `server/deploy.ps1` | TODO 8: a release goes live, and back again |
| `server/iis-check.ps1` | twelve questions about your server (given) |
| `server/break-iis.ps1` | breaks it on purpose, for TODO 9 (given) |
| `docs/broken.md` | TODO 9: what did you see, where was the reason? |
| `docs/cloud.md` | TODO 12: our own server, Azure or AWS? |
| `track-a-only/` | TODOs 6 and 7 for Track A |
| `track-b-only/` | TODOs 6 and 7 for Track B |

## Copying it

In the folder that has `Week17_Starter` **and** `enterprise-payroll` in it.
Track A:

```
robocopy Week17_Starter enterprise-payroll /E /XD track-a-only track-b-only
robocopy Week17_Starter\track-a-only enterprise-payroll /E
```

Track B: the same, with `track-b-only` in the second line.

## Before you begin

- **Windows PowerShell 5.1**, started with "Run as administrator". Not
  PowerShell 7. Windows blocks scripts from the internet; in this window only:
  `Set-ExecutionPolicy -Scope Process Bypass`
- **Your release** `v1.1.0` (or `v1.0.0`) of Week 16:
  `gh release download v1.1.0 --dir C:\releases\v1.1.0`
- SQL Server Express instead of Developer? In the same window:
  `$env:PAYROLL_SQL = '.\SQLEXPRESS'`

## The TODOs, on the branch `week17-iis`

| TODO | Where | What |
|---|---|---|
| 1 | `setup.ps1` | IIS and the Hosting Bundle |
| 2 | `setup.ps1` | an account for the app, folders, rights |
| 3 | `setup.ps1` | the live database, and the first data |
| 4 | `setup.ps1` | settings and the site |
| 5 | `setup.ps1` | HTTPS: your neighbour opens it |
| 6 | A: `PayrollMvc.cs`; B: `public/web.config` | A: `/health`; B: F5 on every page |
| 7 | `web.config` | http is sent on to https; headers |
| 8 | `deploy.ps1` | `v1.2.0` goes live, with a way back |
| 9 | `docs/broken.md` | six broken servers |
| 10 | `docs/broken.md` | restore the backup, into another database |
| 11 | `iis-check.ps1` | twelve times ok |
| 12 | `docs/cloud.md` | one page for a director |

TODOs 6 and 7 change the app: a pull request, the gate of Week 16, and the
tag `v1.2.0`.

## Three rules

1. **Never** a password in a file of the release, in `web.config` or in Git.
2. Only made-up people in the live database: your neighbours can open it.
3. After class, on a Wi-Fi you do not know: stop the site
   (`Stop-Website Payroll`).
