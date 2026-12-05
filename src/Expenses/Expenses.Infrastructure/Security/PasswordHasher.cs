using Expenses.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using IAppPasswordHasher = Expenses.Application.Abstractions.IPasswordHasher;

namespace Expenses.Infrastructure.Security;

public class PasswordHasher : IAppPasswordHasher
{
    private readonly PasswordHasher<User> _hasher = new();

    public string Hash(User user, string password) => _hasher.HashPassword(user, password);

    public bool Verify(User user, string password)
        => _hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;
}
