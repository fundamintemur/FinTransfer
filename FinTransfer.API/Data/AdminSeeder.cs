using FinTransfer.API.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FinTransfer.API.Data;

/// <summary>Admin:Email ve Admin:Password verilmişse ilk yöneticiyi oluşturur.</summary>
public static class AdminSeeder
{
    public static async Task SeedAsync(AppDbContext db, IPasswordHasher<User> hasher, IConfiguration config)
    {
        var email = config["Admin:Email"]?.Trim().ToLowerInvariant();
        var password = config["Admin:Password"];
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password)) return;
        if (password.Length < 12) throw new InvalidOperationException("Admin:Password en az 12 karakter olmalıdır.");
        // Var olan bir kullanıcı asla otomatik olarak yöneticiye yükseltilmez.
        if (await db.Users.AnyAsync(u => u.Email == email)) return;

        var admin = new User { Email = email, Role = UserRole.Admin };
        admin.PasswordHash = hasher.HashPassword(admin, password);
        db.Users.Add(admin);
        await db.SaveChangesAsync();
    }
}
