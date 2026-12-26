# Payroll portal (Week 14, Track B): the whole system

Week 13's portal, made ready for a real web address: it finds its API when it
starts, it says what went wrong, and it tells us about its own mistakes.

```
http://localhost:4300                       http://localhost:5207
 the built portal  --GET /api/runs-------->  the API
  connection > retryReads > bearer            CORS > sign-in > endpoint
        ^                                          |
        +--- JSON, or ProblemDetails + reference --+
```

| Folder | What is new in Week 14 |
|---|---|
| `public/config.json` | where the API is; each installation has its own |
| `src/app/data` | `config.ts` (reads it), `problem.ts` (a sentence for each kind of failure) |
| `src/app/errors` | `retry-reads.ts`, `connection.ts`, `portal-error-handler.ts` |
| `src/app/shared` | `ProblemMessage` shows a reference for the IT desk |
| `tools/serve.mjs` | a small web server for the BUILT portal, on port 4300 |

The pages, the forms and the store are Week 13's.

**The tokens are kept in memory only.** Load the page again and you sign in
again. The booklet (chapter 1) says what the other way would cost.

## Set up (once)

Node 24 (LTS):

```
cd payroll-portal
npm install
```

`npm install` downloads the packages named in `package-lock.json` (about
290 MB). Never commit `node_modules` or `dist`.

## Run it while you write: `ng serve`

The API first: `cd Payroll/src/Payroll.Web`, then `dotnet run`. In a second
terminal:

```
npx ng serve
```

Open `http://localhost:4200`. `ng serve` passes `/api/...` on to 5207, so the
browser sees ONE site: here you never meet CORS.

## Run it as production does: two addresses

```
npx ng build
node tools/serve.mjs
```

(or `npm run site`, which does both). Open `http://localhost:4300`. Now the
page is from 4300 and the API is on 5207: another origin, and the browser asks
the API "may I?". The API says yes to the addresses in its setting
`Portal:Origins`.

| You see | It usually means |
|---|---|
| "No answer. Check your connection..." | the API is not running, or its `Portal:Origins` does not name this address. The browser's console says which |
| "That was not an answer of the payroll" | `apiUrl` is wrong: something else answered |
| "The payroll is not available" | the API runs, its database does not |
| "The payroll portal cannot start" | `config.json` is missing or wrong |

## Test it

```
npx ng test
```

The tests (Vitest) need no API: a fake one answers. `q` stops them;
`npx ng test --watch=false` runs them once.

## The TODOs (starter)

The lab is in BOTH programs this week. Work on one branch in each, called
`week14-end-to-end`, one commit for each TODO. The numbers are portal tests
and API checks (`dotnet run --project src/Payroll.Checks`).

| TODO | Where | What | Portal | API |
|---|---|---|---|---|
| - | the starter | | 127 of 143 | 269 of 284 |
| 1 | `data/config.ts` | read `config.json`, and check it | 129 | 269 |
| 2 | API `Portal/PortalOptions.cs` | what is a good origin? | 129 | 273 |
| 3 | API `Portal/PortalCors.cs`, `PayrollWeb.cs` | the CORS policy, in the right place | 129 | 277 |
| 4 | `data/problem.ts` | a sentence for each kind of failure | 132 | 277 |
| 5 | `errors/retry-reads.ts` | reads: try again; changes: never | 135 | 277 |
| 6 | API `Portal/PortalCors.cs` | exposed headers, max age | 135 | 279 |
| 7 | API `PayrollExceptionHandler.cs` | 503 when the database is away | 135 | 281 |
| 8 | API `Portal/ClientErrorEndpoints.cs` | one log line for each report | 135 | 284 |
| 9 | `data/problem.ts`, `shared/problem-message.ts` | the reference | 137 | 284 |
| 10 | `errors/portal-error-handler.ts` | the last net | 140 | 284 |
| 11 | `errors/connection.ts` | connection lost, and back | 143 | 284 |
| 12 | your ticket, `my.spec.ts` | a test for it | 144 | 284 |

Portal files are in `src/app`, API files in `Payroll/src/Payroll.Web`.
