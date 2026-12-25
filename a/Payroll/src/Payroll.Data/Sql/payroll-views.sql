-- Week 5 views: totals, cost by department, monthly cost, pay changes
-- Copied from Week 5 (database/04-views.sql). The migration
-- AddPayrollProcedure runs each batch (split at GO) with migrationBuilder.Sql.

-- Every payslip with the names filled in (joins, so nobody retypes them)
CREATE OR ALTER VIEW dbo.vw_PayslipDetails
AS
SELECT r.PayRunId, r.PeriodStart, p.StaffId, e.Name,
       d.Name AS Department, e.Kind, p.Days, p.Gross, p.Pension, p.Nhf,
       p.Paye, p.Net, p.EmployerPension,
       p.Gross + p.EmployerPension AS EmployerCost
FROM dbo.Payslips AS p
INNER JOIN dbo.PayRuns AS r ON r.PayRunId = p.PayRunId
INNER JOIN dbo.Employees AS e ON e.StaffId = p.StaffId
INNER JOIN dbo.Departments AS d ON d.DepartmentId = p.DepartmentId;
GO

-- One row per pay run: the totals for the month
CREATE OR ALTER VIEW dbo.vw_PayRunTotals
AS
SELECT r.PeriodStart,
       COUNT(p.StaffId) AS People,
       ISNULL(SUM(p.Gross), 0) AS Gross,
       ISNULL(SUM(p.Paye), 0) AS Paye,
       ISNULL(SUM(p.Pension + p.EmployerPension), 0) AS Pension,
       ISNULL(SUM(p.Nhf), 0) AS Nhf,
       ISNULL(SUM(p.Net), 0) AS Net,
       ISNULL(SUM(p.Gross + p.EmployerPension), 0) AS EmployerCost
FROM dbo.PayRuns AS r
LEFT JOIN dbo.Payslips AS p ON p.PayRunId = r.PayRunId
GROUP BY r.PeriodStart;
GO

-- Cost by department for each month (Week 4: CostByDepartment)
CREATE OR ALTER VIEW dbo.vw_DepartmentCost
AS
SELECT PeriodStart, Department,
       COUNT(*) AS People,
       SUM(Gross) AS Gross,
       SUM(Paye) AS Paye,
       SUM(EmployerCost) AS EmployerCost
FROM dbo.vw_PayslipDetails
GROUP BY PeriodStart, Department;
GO

-- Employer cost by month and the change from the month before
-- (Week 4: MonthlyCost). LAG reads the previous row; the first month has
-- no previous row, so its change is NULL, not 0.
CREATE OR ALTER VIEW dbo.vw_MonthlyCost
AS
SELECT PeriodStart, People, EmployerCost,
       EmployerCost - LAG(EmployerCost) OVER (ORDER BY PeriodStart)
           AS Change
FROM dbo.vw_PayRunTotals;
GO

-- Who started or stopped being paid compared with the run before
-- (Week 4: Movements)
CREATE OR ALTER VIEW dbo.vw_PayChanges
AS
WITH Runs AS
(
    SELECT PayRunId, PeriodStart,
           LAG(PayRunId) OVER (ORDER BY PeriodStart) AS PreviousRunId
    FROM dbo.PayRuns
)
SELECT r.PeriodStart, p.StaffId, 'newly paid' AS Change
FROM Runs AS r
INNER JOIN dbo.Payslips AS p ON p.PayRunId = r.PayRunId
WHERE r.PreviousRunId IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM dbo.Payslips AS b
                  WHERE b.PayRunId = r.PreviousRunId
                    AND b.StaffId = p.StaffId)
UNION ALL
SELECT r.PeriodStart, b.StaffId, 'not paid' AS Change
FROM Runs AS r
INNER JOIN dbo.Payslips AS b ON b.PayRunId = r.PreviousRunId
WHERE NOT EXISTS (SELECT 1 FROM dbo.Payslips AS p
                  WHERE p.PayRunId = r.PayRunId
                    AND p.StaffId = b.StaffId);
GO
