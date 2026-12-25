namespace Payroll.Domain;

// What went wrong, for problems we expect: bad input, a missing record.
// Code is for programs ("period.format"); Message is for people.
public sealed record Error(string Code, string Message);

// Either a value or an Error - never both, never neither. Methods return a
// Result when failing is a normal outcome, so the caller cannot forget to
// check: reading Value of a failure is refused.
public sealed class Result<T>
{
    private readonly T? _value;

    private Result(T? value, Error? error)
    {
        _value = value;
        Error = error;
    }

    public Error? Error { get; }
    public bool IsSuccess => Error is null;

    public T Value
    {
        get
        {
            if (Error is not null)
            {
                throw new InvalidOperationException(
                    $"No value: the result failed ({Error.Code})");
            }
            return _value!;
        }
    }

    public static Result<T> Success(T value) => new(value, null);

    public static Result<T> Failure(string code, string message) =>
        new(default, new Error(code, message));

    public static Result<T> Failure(Error error) => new(default, error);
}
