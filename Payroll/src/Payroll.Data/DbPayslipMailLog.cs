using Microsoft.EntityFrameworkCore;
using Payroll.Domain;

namespace Payroll.Data;

// The adapter behind the IPayslipMailLog port (Week 13)
internal sealed class DbPayslipMailLog : IPayslipMailLog
{
    private readonly PayrollDbContext _db;

    public DbPayslipMailLog(PayrollDbContext db)
    {
        _db = db;
    }

    // The month's payslips that have no row in PayslipEmails
    public Task<List<PayslipRecipient>> NotYetSentAsync(PayPeriod period) =>
        _db.Payslips.AsNoTracking()
            .Where(p => p.PayRun.PeriodStart == period.Start)
            .Where(p => !_db.PayslipEmails.Any(e =>
                e.PayRunId == p.PayRunId && e.StaffId == p.StaffId))
            .OrderBy(p => p.StaffId)
            .Select(p => new PayslipRecipient(p.StaffId, p.Employee.Name,
                p.Employee.Email))
            .ToListAsync();

    public async Task RecordSentAsync(PayPeriod period, string staffId,
        DateTime sentAt)
    {
        int payRunId = await _db.PayRuns
            .Where(r => r.PeriodStart == period.Start)
            .Select(r => r.PayRunId)
            .SingleAsync();
        _db.PayslipEmails.Add(new PayslipEmailEntity
        {
            PayRunId = payRunId,
            StaffId = staffId,
            SentAt = sentAt,
        });
        await _db.SaveChangesAsync();
    }
}
