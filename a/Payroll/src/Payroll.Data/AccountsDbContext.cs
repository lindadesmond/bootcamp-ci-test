using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Payroll.Data;

// Week 11 Track A: who may sign in (Track B made it in Week 10). ASP.NET Core Identity's tables
// (AspNetUsers, AspNetRoles, AspNetUserRoles, ...) plus our RefreshTokens,
// in the SAME database as the payroll but in a context of their own: the
// payroll's conventions (every string VARCHAR(10)) would cut a password hash
// short, and signing in is a different job from paying people.
public class AccountsDbContext : IdentityDbContext<PayrollUser>
{
    public AccountsDbContext(DbContextOptions<AccountsDbContext> options)
        : base(options)
    {
    }

    public DbSet<RefreshTokenEntity> RefreshTokens =>
        Set<RefreshTokenEntity>();

    // The same SQL Server settings as PayrollDbContext
    public static DbContextOptionsBuilder Configure(
        DbContextOptionsBuilder builder, string connectionString) =>
        builder.UseSqlServer(connectionString,
            sql => sql.UseCompatibilityLevel(150));

    public static DbContextOptions<AccountsDbContext> Options(
        string connectionString)
    {
        DbContextOptionsBuilder<AccountsDbContext> builder = new();
        Configure(builder, connectionString);
        return builder.Options;
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Identity's own tables first, then ours
        base.OnModelCreating(builder);

        // The three roles, as seed data: every database has them
        builder.Entity<IdentityRole>().HasData(
            Role("1", "HR"), Role("2", "Payroll"), Role("3", "Employee"));

        builder.Entity<PayrollUser>(user =>
            user.Property(u => u.StaffId).HasMaxLength(10).IsUnicode(false));

        builder.Entity<RefreshTokenEntity>(token =>
        {
            token.ToTable("RefreshTokens");
            token.HasKey(t => t.Id);
            // SHA-256 as 64 hex digits; a token is looked up by its hash
            token.Property(t => t.TokenHash).HasMaxLength(64)
                .IsUnicode(false).IsFixedLength();
            token.HasIndex(t => t.TokenHash).IsUnique();
            token.HasOne<PayrollUser>().WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    // Fixed ids and stamps: seed data must be the same every time the
    // model is built, or each build would look like a change to migrate
    private static IdentityRole Role(string id, string name) => new(name)
    {
        Id = id,
        NormalizedName = name.ToUpperInvariant(),
        ConcurrencyStamp = id,
    };
}

// A person who may sign in. IdentityUser has the user name, the password
// HASH (never the password), the lockout counters and a security stamp.
// We add the staff id of an employee's own record (null for HR and Payroll).
public class PayrollUser : IdentityUser
{
    public string? StaffId { get; set; }
}

// One refresh token (for Track B's API; this app signs in with a cookie, but
// the same database can serve both). Only its SHA-256 hash is stored: someone who reads
// this table cannot use what they read. Revoked = used up (by a refresh),
// signed out, or cancelled because a used token came back.
public class RefreshTokenEntity
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public string TokenHash { get; set; } = "";
    public DateTimeOffset Created { get; set; }
    public DateTimeOffset Expires { get; set; }
    public DateTimeOffset? Revoked { get; set; }
}
