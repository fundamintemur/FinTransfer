using System.Reflection;

namespace FinTransfer.Application;

/// <summary>
/// Application derlemesine işaret eder. FluentValidation taraması bu derlemeyi okur.
/// </summary>
public static class AssemblyReference
{
    public static readonly Assembly Assembly = typeof(AssemblyReference).Assembly;

    public static Assembly DomainAssembly => Domain.AssemblyReference.Assembly;
}
