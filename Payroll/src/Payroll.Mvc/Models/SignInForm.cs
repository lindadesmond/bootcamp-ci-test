using System.ComponentModel.DataAnnotations;

namespace Payroll.Mvc.Models;

// Week 11: what the sign-in page posts. No password RULES here (length,
// digits): those are for choosing a password, and telling them to someone
// who is guessing only helps the guesser.
public sealed class SignInForm
{
    [Display(Name = "User name")]
    [Required, StringLength(50)]
    public string? UserName { get; set; }

    // DataType.Password: <input type="password">, never sent back filled in
    [Required, StringLength(100), DataType(DataType.Password)]
    public string? Password { get; set; }
}
