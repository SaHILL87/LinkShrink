namespace LinkShrink.Application.Common;

public enum ErrorType
{
    Validation,
    Unauthorized,
    NotFound,
    Conflict,
    ServiceUnavailable
}

public sealed record AppError(
    ErrorType Type,
    string Code,
    string Message,
    IReadOnlyDictionary<string, string[]>? FieldErrors = null)
{
    public static AppError Validation(
        string message,
        IReadOnlyDictionary<string, string[]>? fieldErrors = null) =>
        new(ErrorType.Validation, "validation_error", message, fieldErrors);

    public static AppError Unauthorized(string code, string message) =>
        new(ErrorType.Unauthorized, code, message);

    public static AppError NotFound(string code, string message) =>
        new(ErrorType.NotFound, code, message);

    public static AppError Conflict(string code, string message) =>
        new(ErrorType.Conflict, code, message);

    public static AppError ServiceUnavailable(string code, string message) =>
        new(ErrorType.ServiceUnavailable, code, message);
}

public sealed class Result<T>
{
    private Result(bool isSuccess, T? value, AppError? error)
    {
        IsSuccess = isSuccess;
        Value = value;
        Error = error;
    }

    public bool IsSuccess { get; }

    public T? Value { get; }

    public AppError? Error { get; }

    public static Result<T> Success(T value) => new(true, value, null);

    public static Result<T> Failure(AppError error) =>
        new(false, default, error ?? throw new ArgumentNullException(nameof(error)));
}
