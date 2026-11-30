namespace FinTransfer.Domain.Exceptions;

/// <summary>
/// İş kuralı bozulduğunda fırlatılır. API katmanı bu hataları RFC 7807 ProblemDetails yanıtına dönüştürür.
/// </summary>
public class DomainException : Exception
{
    public string Code { get; }

    public DomainException(string code, string message)
        : base(message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Code = code;
    }
}
