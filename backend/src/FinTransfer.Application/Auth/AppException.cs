namespace FinTransfer.Application.Auth;

public sealed class AppException : Exception
{
    public string Code { get; }

    public AppException(string code, string message)
        : base(message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Code = code;
    }
}
