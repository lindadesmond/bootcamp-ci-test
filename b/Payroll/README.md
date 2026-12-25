# Payroll (Week 15, Track B): tested, and in containers

Last week's API, with two test projects and a Docker set-up. The
program itself has one small change: the console command `db migrate`.

| New | What it is |
|---|---|
| `tests/Payroll.UnitTests` | 54 tests of the rules, without a database: under 2 seconds |
| `tests/Payroll.WebTests` | 21 tests of the whole app, on a real SQL Server |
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

Copy `.env.example` to `.env`, fill it in, and stop the API if it runs.

```
docker compose up --build
dotnet run tools/docker-check.cs
```

The address is `http://localhost:8080/health`. This is a **new, empty**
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

## Week 13: paying a month

| Endpoint | Does | Answers |
|---|---|---|
| `GET /api/runs/next` | the next month to pay, its days, and the casual staff who need a timesheet | 200; 409 |
| `POST /api/runs` | pays that month: `{ "month": "2027-04", "timesheets": [{ "staffId": "CW001", "daysWorked": 20 }] }` | 201; 400; 409 |

Both need the Payroll role (the policy `ChangePay`). Months are paid in
order, once. The codes: `run.paid`, `run.order`, `run.first` (409);
`timesheet.missing`, `timesheet.unknown`, `timesheet.days` (400).

**Have you set up Week 14's API?** This one uses the same database,
the same secrets and the same port: stop yours, and start this one. There is
no new migration. To pay April again later, set the database up once more
(part 2).

The rest of this file is Week 10's.

## Week 10: securing the API

Week 9's REST API (`Payroll.Web`, port **5207**) now needs a **token**. The
people who may sign in are kept with **ASP.NET Core Identity** (users,
hashed passwords, roles, lockout). Signing in gives two tokens:

- an **access token**: a signed **JWT**, good for 15 minutes, sent with every
  call as `Authorization: Bearer <token>`;
- a **refresh token**: 32 random bytes, good for 7 days, swapped for a new
  pair when the access token runs out. It works **once** (rotation); the
  database keeps only its SHA-256 hash.

| Method and URL | Does | Answers |
|---|---|---|
| `POST /api/auth/sign-in` | user name + password -> both tokens | 200; 400; 401 |
| `POST /api/auth/refresh` | refresh token -> a NEW pair (the old one dies) | 200; 400; 401 |
| `POST /api/auth/sign-out` | cancel a refresh token | 204 |
| `GET /api/auth/me` | who the access token says you are | 200; 401 |
| `GET /api/me/payslips[/2027-03]` | an Employee's OWN payslips (staff id from the token) | 200; 401; 403; 404 |

Every other endpoint needs a token with the right **role**:

| Endpoints | Policy | HR | Payroll | Employee |
|---|---|---|---|---|
| `GET /api/employees`, `/api/employees/{id}`, `/api/departments` | ReadStaff | yes | yes | 403 |
| `POST`, `PUT`, `DELETE /api/employees...` | ChangeStaff | yes | 403 | 403 |
| `GET /api/employees/{id}/payslips...`, `/api/runs...` | ReadPay | 403 | yes | 403 |
| `POST /api/runs`, `GET /api/runs/next` | ChangePay | 403 | yes | 403 |
| `GET /api/me/payslips...` | OwnPay | 403 | 403 | own only |
| anything else (`/api/about`, `/api/auth/me`, `/api/client-errors`) | fallback: signed in | yes | yes | yes |
| `/health`, sign-in, refresh, sign-out; Swagger (Development) | anonymous | | | |

No token, or a bad one: **401**. A good token without the role: **403**.

| Project | What is new in Week 10 |
|---|---|
| `src/Payroll.Domain` | the `IAccountStore` port; `Account`, `RefreshTokenRecord` |
| `src/Payroll.Data` | `AccountsDbContext` (Identity's tables + `RefreshTokens`), `IdentityAccountStore`, the `Migrations/Accounts` migration |
| `src/Payroll.Hosting` | `AccountService`: sign in, refresh (rotation, reuse detection), sign out, add an account; `PayrollRoles` |
| `src/Payroll.Web` | `Auth/`: `JwtOptions`, `TokenIssuer`, `Policies`, `AuthEndpoints`; JwtBearer set-up and the Authorize button in `PayrollWeb.cs` |
| `src/Payroll.Cli` | `users add` and `users list` |
| `postman/` | signs in first; folder 3 tests roles and tokens |
| `src/Payroll.Checks` | 284 known answers; `Checks.Auth.cs`, `Checks.Runs.cs`, `Checks.Portal.cs` |

New packages: `Microsoft.AspNetCore.Authentication.JwtBearer` 11.0.1 (Web)
and `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 11.0.1 (Data).
`Payroll.Web.csproj` also names `Microsoft.Bcl.Cryptography` 10.0.16: the
version JwtBearer brings in, 10.0.2, has a known vulnerability (NU1903).

> Tax rules change. This is a training project: check the Nigeria Revenue
> Service before using any figure for real pay. Every person and company
> here is fictional.

## 1. Secrets: the connection string and the signing key

Neither goes in `appsettings.json` or in git.

```
cd Payroll
dotnet user-secrets set "ConnectionStrings:Payroll" "Server=localhost,1433;Database=SahelPayroll;User Id=sa;Password=YOUR-PASSWORD;TrustServerCertificate=True" --project src/Payroll.Cli
dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -base64 48)" --project src/Payroll.Web
```

(On Windows PowerShell, make the key with
`[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))`.)
The key must be at least 32 characters: the app refuses to start without
one. Anyone who has it can make tokens for any role.

## 2. The database: two contexts now

```
dotnet tool restore
dotnet build
dotnet ef database update --context PayrollDbContext --project src/Payroll.Data --startup-project src/Payroll.Cli
dotnet ef database update --context AccountsDbContext --project src/Payroll.Data --startup-project src/Payroll.Cli
cd src/Payroll.Cli
dotnet run -- db import samples/2027-01 2027-01
dotnet run -- db run 2027-01
```

and the same for 2027-02 and 2027-03 (skip if they are already paid). With
two contexts in one project, every `dotnet ef` command needs `--context`.

## 3. Accounts

```
dotnet run -- users add amina.hr HR
dotnet run -- users add tunde.pay Payroll
dotnet run -- users add amaka.self Employee SF001
dotnet run -- users list
```

Each asks for the password (at least 12 characters) and does not show it.
An Employee account needs the staff id of someone on the payroll.

## 4. The API and Swagger UI

```
cd ../Payroll.Web
dotnet run
```

Open `http://localhost:5207/swagger`. Call **sign-in** (it needs no token),
copy `accessToken`, press **Authorize** and paste it: now the other
endpoints work, as far as that role allows.

`dotnet run -- db migrate` in `src/Payroll.Cli` brings both contexts up to
date without `dotnet ef`.

## 5. Postman

**Import** both files in `postman/` and choose the environment **Local
(your laptop)**. Type the three passwords into its `hrPassword`,
`payPassword` and `selfPassword` values (they are marked secret and stay
empty in the file). Then **Run collection**: folder 0 signs in as each
role and keeps the tokens.

With Newman, pass the passwords on the command line instead of saving them:

```
npx newman run postman/SahelPayroll.postman_collection.json -e postman/local.postman_environment.json --env-var hrPassword=... --env-var payPassword=... --env-var selfPassword=...
```

Five wrong passwords in a row lock an account for 15 minutes.

## 6. The checks

```
dotnet run --project src/Payroll.Checks
```

They build their own database, `SahelPayrollChecks`, with their own
accounts and a random signing key, start the API on a free port and call
it with tokens of each role. They never use your passwords or your key.

## Expected results

Amaka (Employee, SF001) sees her own three payslips, net ₦335,935.00 each,
and gets 403 for anyone else's. Tunde (Payroll) can read pay but not add
anyone; Amina (HR) can add people but not read pay. A refresh token used
twice cancels the account's other tokens too.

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
| 8 | `WebTests/AccessTests.cs` | who may ask what | 15 |
| 9 | `WebTests/EmployeeTests.cs` | a whole journey | 19 |
| 10 | `WebTests/FailureTests.cs` | break it on purpose | 21 |
| 11 | `Dockerfile`, `.dockerignore` | two small images | `docker build` |
| 12 | `compose.yaml`, `.env` | the whole system | docker-check: 10 |

The counts are ours. A row more or less in a `[Theory]` changes yours, and
that is fine; what counts is that `break-it.cs` finds nothing that survives.
