namespace Payroll.Mvc.Models;

// The page shown for an error status code (404, 400, ...)
public sealed class StatusViewModel
{
    public required int Code { get; init; }

    public string Title => Code switch
    {
        404 => "Page not found",
        400 => "That request could not be understood",
        _ => $"Error {Code}",
    };
}
