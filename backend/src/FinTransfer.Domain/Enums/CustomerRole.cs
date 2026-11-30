namespace FinTransfer.Domain.Enums;

/// <summary>
/// Ödev kağıdındaki Admin, bu modelde BackOffice'tir.
/// System giriş yapamaz; kasa hesabının sahibidir.
/// </summary>
public enum CustomerRole
{
    Customer = 1,
    BackOffice = 2,
    System = 3,
}
