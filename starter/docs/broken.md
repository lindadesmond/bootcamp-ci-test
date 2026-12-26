# Six broken servers (TODO 9), and a backup (TODO 10)

`.\server\break-iis.ps1 -Case 1`, then find out why. First write, then repair
it **yourself**, then `-Repair` and the next case. Do not read the script.

| Case | What the visitor sees | What I looked at, and the line that told me | The reason | My repair |
|---|---|---|---|---|
| 1 | | | | |
| 2 | | | | |
| 3 | | | | |
| 4 | | | | |
| 5 | | | | |
| 6 | | | | |

In which case did `/health` still say Healthy? What does that teach you?

## The backup

The command I used to restore it into `SahelPayrollTest`:

```sql

```

How many employees and payslips are in it? The same as in the live one?
