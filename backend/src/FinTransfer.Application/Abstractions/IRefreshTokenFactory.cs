namespace FinTransfer.Application.Abstractions;

public interface IRefreshTokenFactory
{
    string Generate();

    string Hash(string rawToken);
}
