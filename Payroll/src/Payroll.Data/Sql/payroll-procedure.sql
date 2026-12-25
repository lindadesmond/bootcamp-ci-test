-- usp_RunMonthlyPayroll: pays one month, all or nothing (Week 5)
-- Copied from Week 5 (database/06-payroll-procedure.sql). The migration
-- AddPayrollProcedure runs each batch (split at GO) with migrationBuilder.Sql.

CREATE OR ALTER PROCEDURE dbo.usp_RunMonthlyPayroll
    @PeriodStart DATE        -- the first day of the month, e.g. '2027-03-01'
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;      -- any error cancels the whole transaction

    IF @PeriodStart IS NULL OR DAY(@PeriodStart) <> 1
       OR YEAR(@PeriodStart) < 2026
        THROW 50001, 'Give the first day of a month in 2026 or later.', 1;

    DECLARE @PeriodEnd DATE = EOMONTH(@PeriodStart);
    DECLARE @PeriodDays INT = DAY(@PeriodEnd);

    -- The rules in force for this month
    DECLARE @RulesFrom DATE, @PensionRate DECIMAL(5, 4),
        @EmployerRate DECIMAL(5, 4), @NhfRate DECIMAL(5, 4),
        @ReliefRate DECIMAL(5, 4), @ReliefCap DECIMAL(12, 2),
        @MinimumWage DECIMAL(12, 2);
    SELECT TOP (1) @RulesFrom = EffectiveFrom, @PensionRate = PensionRate,
           @EmployerRate = EmployerPensionRate, @NhfRate = NhfRate,
           @ReliefRate = RentReliefRate, @ReliefCap = RentReliefCap,
           @MinimumWage = MinimumWage
    FROM dbo.PayrollRules
    WHERE EffectiveFrom <= @PeriodStart
    ORDER BY EffectiveFrom DESC;
    IF @RulesFrom IS NULL
        THROW 50002, 'No payroll rules are in force for that month.', 1;

    -- Who is due pay this month, and for how many calendar days employed.
    -- Status and pay are the ones in force on the last day of the month.
    CREATE TABLE #Due
    (
        StaffId VARCHAR(10) PRIMARY KEY,
        DepartmentId INT NOT NULL,
        Kind VARCHAR(10) NOT NULL,
        AnnualRent DECIMAL(12, 2) NOT NULL,
        DaysEmployed INT NOT NULL
    );
    INSERT INTO #Due (StaffId, DepartmentId, Kind, AnnualRent, DaysEmployed)
    SELECT e.StaffId, e.DepartmentId, e.Kind, e.AnnualRent,
           DATEDIFF(DAY,
               CASE WHEN e.HireDate > @PeriodStart
                    THEN e.HireDate ELSE @PeriodStart END,
               CASE WHEN e.ExitDate < @PeriodEnd
                    THEN e.ExitDate ELSE @PeriodEnd END) + 1
    FROM dbo.Employees AS e
    OUTER APPLY (SELECT TOP (1) s.Status
                 FROM dbo.StatusChanges AS s
                 WHERE s.StaffId = e.StaffId AND s.EffectiveFrom <= @PeriodEnd
                 ORDER BY s.EffectiveFrom DESC) AS st
    WHERE e.HireDate <= @PeriodEnd
      AND (e.ExitDate IS NULL OR e.ExitDate >= @PeriodStart)
      AND ISNULL(st.Status, 'Active') <> 'Suspended';

    BEGIN TRY
        BEGIN TRANSACTION;

        -- Only one run per month. UPDLOCK + HOLDLOCK keep a second run
        -- started at the same moment waiting until this one has finished.
        IF EXISTS (SELECT 1 FROM dbo.PayRuns WITH (UPDLOCK, HOLDLOCK)
                   WHERE PeriodStart = @PeriodStart)
            THROW 50003, 'That month has already been paid.', 1;

        INSERT INTO dbo.PayRuns (PeriodStart) VALUES (@PeriodStart);
        DECLARE @PayRunId INT = SCOPE_IDENTITY();

        -- A casual worker due pay must have a timesheet for the month
        DECLARE @missing VARCHAR(10) =
            (SELECT TOP (1) d.StaffId FROM #Due AS d
             WHERE d.Kind = 'Daily'
               AND NOT EXISTS (SELECT 1 FROM dbo.Timesheets AS t
                               WHERE t.StaffId = d.StaffId
                                 AND t.PeriodStart = @PeriodStart)
             ORDER BY d.StaffId);
        IF @missing IS NOT NULL
        BEGIN
            DECLARE @msg NVARCHAR(200) =
                CONCAT(N'No timesheet for ', @missing, N' this month.');
            THROW 50004, @msg, 1;
        END;

        WITH Earnings AS
        (
            -- Salaried: each pay item x days employed / days in the month,
            -- rounded to the kobo (ROUND on DECIMAL: 0.005 goes up)
            SELECT d.StaffId, d.DepartmentId, d.AnnualRent,
                   d.DaysEmployed AS Days,
                   x.Basic + x.Housing + x.Transport + x.Other AS Gross,
                   x.Basic + x.Housing + x.Transport AS Pensionable,
                   CASE WHEN h.JoinsNhf = 1 THEN x.Basic ELSE 0 END AS NhfBase,
                   h.Basic + h.Housing + h.Transport + h.Other AS ContractPay
            FROM #Due AS d
            CROSS APPLY (SELECT TOP (1) *
                         FROM dbo.SalaryHistory AS s
                         WHERE s.StaffId = d.StaffId
                           AND s.EffectiveFrom <= @PeriodEnd
                         ORDER BY s.EffectiveFrom DESC) AS h
            CROSS APPLY (SELECT
                ROUND(h.Basic * d.DaysEmployed / @PeriodDays, 2) AS Basic,
                ROUND(h.Housing * d.DaysEmployed / @PeriodDays, 2) AS Housing,
                ROUND(h.Transport * d.DaysEmployed / @PeriodDays, 2)
                    AS Transport,
                ROUND(h.Other * d.DaysEmployed / @PeriodDays, 2) AS Other) AS x
            WHERE d.Kind = 'Salaried'
            UNION ALL
            -- Daily: rate x days on the timesheet, never more than the days
            -- employed. No pension or NHF (the company's casual-staff policy).
            SELECT d.StaffId, d.DepartmentId, d.AnnualRent, w.Days,
                   ROUND(r.DailyRate * w.Days, 2), 0, 0,
                   ROUND(r.DailyRate * w.Days, 2)
            FROM #Due AS d
            INNER JOIN dbo.Timesheets AS t
                ON t.StaffId = d.StaffId AND t.PeriodStart = @PeriodStart
            CROSS APPLY (SELECT TOP (1) DailyRate
                         FROM dbo.DailyRateHistory AS dr
                         WHERE dr.StaffId = d.StaffId
                           AND dr.EffectiveFrom <= @PeriodEnd
                         ORDER BY dr.EffectiveFrom DESC) AS r
            CROSS APPLY (SELECT CASE WHEN t.DaysWorked < d.DaysEmployed
                                     THEN t.DaysWorked
                                     ELSE d.DaysEmployed END AS Days) AS w
            WHERE d.Kind = 'Daily'
        ),
        Deductions AS
        (
            SELECT e.*,
                   ROUND(e.Pensionable * @PensionRate, 2) AS Pension,
                   ROUND(e.NhfBase * @NhfRate, 2) AS Nhf,
                   ROUND(e.Pensionable * @EmployerRate, 2) AS EmployerPension,
                   CASE WHEN e.AnnualRent * @ReliefRate < @ReliefCap
                        THEN e.AnnualRent * @ReliefRate
                        ELSE @ReliefCap END AS RentRelief
            FROM Earnings AS e
        ),
        Chargeable AS
        (
            -- Yearly income the bands are applied to (never below 0)
            SELECT c.*,
                   CASE WHEN (c.Gross - c.Pension - c.Nhf) * 12
                             - c.RentRelief > 0
                        THEN (c.Gross - c.Pension - c.Nhf) * 12 - c.RentRelief
                        ELSE 0 END AS Income
            FROM Deductions AS c
        )
        INSERT INTO dbo.Payslips (PayRunId, StaffId, DepartmentId, Days,
            Gross, Pension, Nhf, Paye, EmployerPension)
        SELECT @PayRunId, c.StaffId, c.DepartmentId, c.Days, c.Gross,
               c.Pension, c.Nhf,
               -- at or below the minimum wage: no PAYE
               CASE WHEN c.ContractPay <= @MinimumWage THEN 0
                    ELSE ROUND(ISNULL(tax.Annual, 0) / 12, 2) END,
               c.EmployerPension
        FROM Chargeable AS c
        -- Each band's rate on the part of the income inside the band
        OUTER APPLY (SELECT SUM(inBand.Tax) AS Annual
                     FROM (SELECT b.Rate *
                               (CASE WHEN b.ToAmount IS NULL
                                          OR c.Income < b.ToAmount
                                     THEN c.Income ELSE b.ToAmount END
                                - b.FromAmount) AS Tax
                           FROM dbo.TaxBands AS b
                           WHERE b.EffectiveFrom = @RulesFrom
                             AND c.Income > b.FromAmount) AS inBand) AS tax;

        COMMIT;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK;
        THROW;              -- pass the same error on to the caller
    END CATCH;

    -- The month's totals, for whoever ran it
    SELECT PeriodStart, People, Gross, Paye, Pension, Nhf, Net
    FROM dbo.vw_PayRunTotals
    WHERE PeriodStart = @PeriodStart;
END;
GO
