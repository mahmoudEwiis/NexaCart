namespace NexaCart.Application.Auditing;

/// <summary>Keeps a record of sensitive actions. Records are never changed or deleted.</summary>
public interface IAuditLog
{
    /// <summary>
    /// Adds a record that is saved together with the change it describes: call it before SaveChanges, in the same
    /// transaction.
    /// </summary>
    /// <param name="action">One of <see cref="AuditActions"/>.</param>
    /// <param name="entityName">The kind of thing that changed, such as "User".</param>
    /// <param name="entityId">The id of the thing that changed.</param>
    /// <param name="details">What changed. Never put passwords, tokens or payment data in it.</param>
    /// <param name="userId">Who did it. The signed-in user when it is left out.</param>
    void Record(string action, string entityName, object entityId, object? details = null, Guid? userId = null);
}
