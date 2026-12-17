
namespace Common.Middleware.Exceptions;

public sealed class ApiException : Exception
{
    public int StatusCode { get; }
    public string ErrorCode { get; }

    public ApiException(
        string message,
        int statusCode,
        string errorCode)
        : base(message)
    {
        if (statusCode < 400 || statusCode > 599)
        {
            throw new ArgumentOutOfRangeException(
                nameof(statusCode),
                "Status code must be between 400 and 599.");
        }

        if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException(
                "Error code is required.",
                nameof(errorCode));
        }

        StatusCode = statusCode;
        ErrorCode = errorCode;
    }
}
