using Expenses.Domain.Entities;

namespace Expenses.Application.Auth;

public record AccessToken(string Token, DateTime ExpiresAt);

public interface IJwtTokenGenerator
{
    // accounts: kullanıcının şifresi doğrulanmış tüm hesapları (aktif hesap dahil).
    AccessToken Generate(User user, IEnumerable<User> accounts);
}
