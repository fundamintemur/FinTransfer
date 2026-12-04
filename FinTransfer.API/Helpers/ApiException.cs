namespace FinTransfer.API.Helpers;

/// <summary>İstemciye güvenle gösterilebilecek hata.</summary>
public class ApiException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    public static ApiException NotFound(string what) => new(404, $"{what} bulunamadı.");
    public static ApiException Conflict(string message) => new(409, message);
    public static ApiException BadRequest(string message) => new(400, message);
}
