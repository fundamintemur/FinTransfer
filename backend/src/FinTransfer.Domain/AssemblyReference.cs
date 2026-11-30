using System.Reflection;

namespace FinTransfer.Domain;

/// <summary>
/// Domain derlemesine işaret eder. Üst katmanlar ve mimari testler bunu kullanır.
/// </summary>
public static class AssemblyReference
{
    public static readonly Assembly Assembly = typeof(AssemblyReference).Assembly;
}
