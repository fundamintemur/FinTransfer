namespace FinTransfer.Api.Auth;

[AttributeUsage(AttributeTargets.Method)]
public sealed class RequiresFinTransferHeaderAttribute : Attribute
{
}
