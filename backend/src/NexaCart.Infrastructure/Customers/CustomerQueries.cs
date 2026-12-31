using NexaCart.Application.Users;
using NexaCart.Infrastructure.Identity;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Customers;

internal static class CustomerQueries
{
    /// <summary>Whoever registered in the store or ordered something. Employees can do both.</summary>
    public static IQueryable<ApplicationUser> Customers(this ApplicationDbContext db) => db.Users.Where(user =>
        db.UserRoles.Any(userRole => userRole.UserId == user.Id
            && db.Roles.Any(role => role.Id == userRole.RoleId && role.Name == Roles.Customer))
        || db.Orders.Any(order => order.UserId == user.Id));
}
