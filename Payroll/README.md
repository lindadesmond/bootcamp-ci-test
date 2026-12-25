# Payroll (Week 15, Track A): tested, and in containers

Last week's web app, with two test projects and a Docker set-up. The
program itself has two small changes: the console command `db migrate`, and an
error page of our own.

| New | What it is |
|---|---|
| `tests/Payroll.UnitTests` | 54 tests of the rules, without a database: under 2 seconds |
| `tests/Payroll.WebTests` | 20 tests of the whole app, on a real SQL Server |
| `tools/break-it.cs` | breaks one line at a time: do your tests notice? |
| `Dockerfile`, `.dockerignore`, `compose.yaml`, `.env.example` | app + SQL Server with one command |
| `tools/docker-check.cs` | ten questions about your containers |
| `global.json` | `dotnet test` uses the new Microsoft.Testing.Platform |
| `IStoreSetup`, `DbStoreSetup` | `db migrate`: both sets of migrations, without `dotnet ef` |

New packages, in the test projects only: `xunit.v3.mtp-v2` 3.2.2, `Moq`
4.21.0, `Microsoft.AspNetCore.Mvc.Testing` 11.0.1.

> Tax rules change. This is a training project: check the Nigeria Revenue
> Service before using any figure for real pay. Every person and company
> here is fictional.

## The tests

```
dotnet test --project tests/Payroll.UnitTests
dotnet test --project tests/Payroll.WebTests
dotnet run tools/break-it.cs 1
```

The web tests need a SQL Server and your user-secrets (part 1 below). They
make a database `PayrollTests_...` of their own and delete it at the end.
Stopped halfway with Ctrl+C? Then delete it yourself, in SSMS or VS Code.

`break-it.cs` works on a copy: your files are never changed. The number is a
TODO, 1 to 6; without a number it does all of them, in about 90 seconds.

Only one class: `--filter-class Payroll.UnitTests.TaxTests`.

## The containers

Copy `.env.example` to `.env`, fill it in, and stop the app if it runs.

```
docker compose up --build
dotnet run tools/docker-check.cs
```

The address is `http://localhost:8080`. This is a **new, empty**
SQL Server: your own one is not touched. Fill it in a second terminal:

```
docker compose run --rm cli db import /samples/2027-01 2027-01
docker compose run --rm cli db run 2027-01
docker compose run --rm cli users add tunde.pay Payroll
```

| Command | Does |
|---|---|
| `docker compose ps -a` | what runs, what has stopped |
| `docker compose logs web` | what the app says |
| `docker compose down` | stops and removes the containers; the data stays |
| `docker compose down -v` | **the data too**: the volumes are deleted |

"Port is already allocated": something else uses 8080. Change the first 8080
of `127.0.0.1:8080:8080` in `compose.yaml`.

A Mac with an Apple chip: SQL Server exists for Intel only. In Docker
Desktop, Settings, General, turn on **Rosetta**.

The password in `.env` is set when the volume is made. A new one later does
not change it: the app cannot sign in any more. In a training database, use
`docker compose down -v` and start again.

## 1. The connection string (once, as in Weeks 6-14)

```
cd Payroll
dotnet user-secrets set "ConnectionStrings:Payroll" "Server=localhost,1433;Database=SahelPayroll;User Id=sa;Password=YOUR-PASSWORD;TrustServerCertificate=True" --project src/Payroll.Cli
```

Payroll.Mvc shares the same user-secrets id, so it finds the same value.

## 2. The database

There are two sets of tables now, each with its own migrations: the payroll
(`PayrollDbContext`) and the accounts (`AccountsDbContext`). So `dotnet ef`
always needs `--context`.

```
dotnet tool restore
dotnet build
dotnet ef database update --context PayrollDbContext --project src/Payroll.Data --startup-project src/Payroll.Cli
dotnet ef database update --context AccountsDbContext --project src/Payroll.Data --startup-project src/Payroll.Cli
```

There is no new migration this week: after Week 13 there is nothing to do.
`dotnet run -- db migrate` in `src/Payroll.Cli` does the same without `dotnet ef`.

Skip this part if January to March are already paid:

```
cd src/Payroll.Cli
dotnet run -- db import samples/2027-01 2027-01
dotnet run -- db run 2027-01
```

and the same for 2027-02 and 2027-03.

Then the e-mail addresses (made up, at `example.com`: nobody can get them).
14 of the 20 people have one:

```
dotnet run -- db emails samples/emails.csv
```

## 3. Accounts

There is no "register" page: an administrator adds people. In
`src/Payroll.Cli` (it asks for the password and does not show it: 12
characters or more, with a capital, a small letter and a digit):

```
dotnet run -- users add amina.hr HR
dotnet run -- users add tunde.pay Payroll
dotnet run -- users add amaka.self Employee SF001
dotnet run -- users list
```

`users unlock tunde.pay` ends a lockout; `users remove tunde.pay` deletes the
account (the person's payroll records stay).

## 4. The pages

```
cd src/Payroll.Mvc
dotnet run
```

Open `http://localhost:5209` as `tunde.pay`: the home page twice, then
**Annual tax**. The terminal shows one line for each page:

```
GET Home.Index answered 200 in 474 ms, 4 queries
GET Home.Index answered 200 in 5 ms, 0 queries
```

While developing, the browser shows the same: F12, **Network**, a page,
**Timing**, "Server Timing".

Uploaded documents and written messages go to `data/`, beside `src`: personal
data, so it belongs in `.gitignore` (Week 13).

## The content policy

| `Security:Csp` | What the browser does |
|---|---|
| `ReportOnly` | shows everything, and reports what breaks the policy |
| `Enforce` | refuses it, and reports it. The default, and what `appsettings.json` says |

A report is one line in the log:

```
/dashboard breaks the content policy: style-src-attr, inline
```

A new page? Read the browser's console and this log first. The answer is
almost always "move it to a file of our own", not "allow more".

## Sending real e-mail

Leave `Mail:Mode` on `Folder` while you learn. For a mail server, `Mail:Mode`
is `Smtp`, and the rest is a secret of each installation: never in
`appsettings.json`.

```
cd src/Payroll.Mvc
dotnet user-secrets set "Mail:Mode" "Smtp"
dotnet user-secrets set "Mail:Host" "smtp.example.com"
dotnet user-secrets set "Mail:Port" "587"
dotnet user-secrets set "Mail:UserName" "YOUR-USER-NAME"
dotnet user-secrets set "Mail:Password" "YOUR-PASSWORD"
```

`Mail:Security` is `StartTls` (port 587) unless you say `Tls` (port 465).
`None` is only for the checks' own server. The app does not start with
settings that are missing or make no sense.

`SmtpMailSender` turns these into our own `MailNotSentException`:

| Exception | When |
|---|---|
| `SocketException`, `IOException`, `TimeoutException` | no server there, or the line broke |
| `SslHandshakeException` | the server's certificate is not good |
| `NotSupportedException` | the server offers no encryption, and we insist |
| `AuthenticationException` | wrong user name or password |
| `CommandException`, `ProtocolException` | the server said no, or said nonsense |
| `ServiceNotConnectedException` | the server hung up before we were done |

## 5. The checks

```
dotnet run --project src/Payroll.Checks
```

They build their own database, `SahelPayrollChecks`, and start the MVC app on
a free port. They count queries, not milliseconds: a count is the same on
every computer. What a real browser refuses, no check can say: look at the
console (F12).

## The TODOs (starter)

TODO 1 to TODO 12, one commit each, on a branch called `week15-tests-docker`.
A `Skip` is a test you still owe: replace it by your own.

| TODO | Where | What | Passes |
|---|---|---|---|
| 1 | `UnitTests/TaxTests.cs` | the tax bands, at their edges | 15 unit |
| 2 | `UnitTests/PayPeriodTests.cs` | good months, bad months | 28 |
| 3 | `UnitTests/EmployeeTests.cs` | people who join and leave | 39 |
| 4 | `UnitTests/PayrollRunTests.cs` | the first mocks | 43 |
| 5 | `UnitTests/PayrollServiceTests.cs` | never pay a month twice | 46 |
| 6 | `UnitTests/EmployeeServiceTests.cs` | the rules for somebody new | 54 |
| 7 | `WebTests/PayrollApp.cs` | the app, with a database of its own | 1 web |
| 8 | `WebTests/AccessTests.cs` | who may open what | 15 |
| 9 | `WebTests/EmployeeTests.cs` | a whole journey | 19 |
| 10 | `WebTests/FailureTests.cs`, `Error.cshtml` | break it on purpose | 20 |
| 11 | `Dockerfile`, `.dockerignore` | two small images | `docker build` |
| 12 | `compose.yaml`, `.env` | the whole system | docker-check: 10 |

The counts are ours. A row more or less in a `[Theory]` changes yours, and
that is fine; what counts is that `break-it.cs` finds nothing that survives.
