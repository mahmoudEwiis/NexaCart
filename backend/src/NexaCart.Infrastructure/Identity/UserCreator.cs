using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auth;
using NexaCart.Application.Users;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Identity;

internal sealed class UserCreator(ApplicationDbContext db, UserManager<ApplicationUser> users)
{
    private const int UniqueIndexViolation = 2601;

    /// <summary>Creates the user and assigns the role together, so no user is ever left without a role.</summary>
    public async Task<ApplicationUser> CreateAsync(
        string fullName, string email, string phoneNumber, string password, string role,
        CancellationToken cancellationToken)
    {
        try
        {
            return await db.Database.CreateExecutionStrategy().ExecuteAsync(async ct =>
            {
                // Drop what a failed attempt added, so a retry starts clean.
                db.ChangeTracker.Clear();
                await using var transaction = await db.Database.BeginTransactionAsync(ct);

                email = email.Trim();
                var user = new ApplicationUser
                {
                    FullName = fullName.Trim(),
                    UserName = email,
                    Email = email,
                    PhoneNumber = UserRules.NormalizePhoneNumber(phoneNumber)
                };
                ThrowIfFailed(await users.CreateAsync(user, password));
                ThrowIfFailed(await users.AddToRoleAsync(user, role));

                await transaction.CommitAsync(ct);
                return user;
            }, cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException { Number: UniqueIndexViolation })
        {
            // Another request registered the same email after Identity checked it.
            throw AuthErrors.EmailTaken(exception);
        }
    }

    private static void ThrowIfFailed(IdentityResult result)
    {
        if (result.Succeeded)
        {
            return;
        }

        if (result.Errors.Any(error => error.Code is
            nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            throw AuthErrors.EmailTaken();
        }

        // The validators are at least as strict as Identity, so the two went out of sync.
        throw new InvalidOperationException(
            $"Identity rejected a validated user: {string.Join(", ", result.Errors.Select(error => error.Code))}");
    }
}
