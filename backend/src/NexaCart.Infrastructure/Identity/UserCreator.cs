using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Auth;
using NexaCart.Application.Users;
using NexaCart.Infrastructure.Persistence;
using NexaCart.Infrastructure.Persistence.Configurations;

namespace NexaCart.Infrastructure.Identity;

internal sealed class UserCreator(ApplicationDbContext db, UserManager<ApplicationUser> users, IAuditLog audit)
{
    /// <summary>Creates a user with one role.</summary>
    /// <param name="template">The values of the new user. It isn't saved itself, because a retry needs a new one.</param>
    /// <param name="password">A password that follows the rules in <see cref="UserRules"/>.</param>
    /// <param name="role">One of <see cref="Roles"/>.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public Task<ApplicationUser> CreateAsync(
        ApplicationUser template, string password, string role, CancellationToken cancellationToken) =>
        CreateAsync(template, password, _ => Task.FromResult<IReadOnlyList<string>>([role]), cancellationToken);

    /// <summary>Creates the user and assigns the roles together, so no user is ever left without a role.</summary>
    /// <param name="template">The values of the new user. It isn't saved itself, because a retry needs a new one.</param>
    /// <param name="password">Null when the user chooses it later, with an emailed link.</param>
    /// <param name="findRoles">Returns the names of the roles, in the transaction that creates the user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<ApplicationUser> CreateAsync(
        ApplicationUser template,
        string? password,
        Func<CancellationToken, Task<IReadOnlyList<string>>> findRoles,
        CancellationToken cancellationToken)
    {
        var email = template.Email!.Trim();
        try
        {
            return await db.InTransactionAsync(async ct =>
            {
                var roles = await findRoles(ct);
                var user = new ApplicationUser
                {
                    FullName = template.FullName.Trim(),
                    UserName = email,
                    Email = email,
                    EmailConfirmed = template.EmailConfirmed,
                    PhoneNumber = template.PhoneNumber,
                    Language = template.Language
                };
                ThrowIfFailed(password is null
                    ? await users.CreateAsync(user)
                    : await users.CreateAsync(user, password));
                ThrowIfFailed(await users.AddToRolesAsync(user, roles));

                if (roles.Any(role => role != Roles.Customer))
                {
                    audit.Record(AuditActions.EmployeeCreated, "User", user.Id, new { roles });
                    await db.SaveChangesAsync(ct);
                }

                return user;
            }, cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.IsDuplicateIn(IdentityConfiguration.EmailIndex)
                || exception.IsDuplicateIn(IdentityConfiguration.UserNameIndex))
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
