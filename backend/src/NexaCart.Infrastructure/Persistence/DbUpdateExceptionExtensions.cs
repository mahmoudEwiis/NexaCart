using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace NexaCart.Infrastructure.Persistence;

internal static class DbUpdateExceptionExtensions
{
    private const int UniqueIndexViolation = 2601;
    private const int ConstraintViolation = 547;

    /// <summary>True when another record already has the value. SQL Server only names the index in the message.</summary>
    public static bool IsDuplicateIn(this DbUpdateException exception, string indexName) =>
        exception.InnerException is SqlException { Number: UniqueIndexViolation } error
        && error.Message.Contains($"'{indexName}'", StringComparison.Ordinal);

    /// <summary>True when a record that is still used was deleted, or one that is gone was used.</summary>
    public static bool IsForeignKeyViolation(this DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: ConstraintViolation };

    /// <summary>The same for one foreign key. SQL Server only names it in the message.</summary>
    public static bool IsViolationOf(this DbUpdateException exception, string foreignKey) =>
        exception.IsForeignKeyViolation()
        && exception.InnerException!.Message.Contains($"\"{foreignKey}\"", StringComparison.Ordinal);
}
