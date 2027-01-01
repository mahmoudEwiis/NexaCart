using Microsoft.EntityFrameworkCore.Migrations;

namespace NexaCart.Infrastructure.Persistence;

/// <summary>
/// For migrations. Gives every row of some tables a random id in place of its number, and changes what refers to them
/// along with it. SQL Server can't turn a number into an id, and EF Core would only try that.
/// </summary>
internal static class RandomIds
{
    /// <summary>Changes the column Id of these tables. The numbers are gone afterwards, so there is no way back.</summary>
    public static void UseRandomIds(this MigrationBuilder migration, params string[] tables) =>
        migration.UseRandomIds(tables, known: []);

    /// <param name="migration">The migration.</param>
    /// <param name="tables">The tables.</param>
    /// <param name="known">The ids of rows that the code refers to.</param>
    public static void UseRandomIds(
        this MigrationBuilder migration, string[] tables, IEnumerable<(string Table, int Old, Guid New)> known)
    {
        var setKnown = string.Join(' ', known.Select(
            row => $"UPDATE [{row.Table}] SET [Id_New] = '{row.New}' WHERE [Id] = {row.Old};"));
        var names = string.Join(", ", tables.Select(table => $"(N'{table}')"));
        migration.Sql($"""
            DECLARE @tables TABLE (Id int PRIMARY KEY);
            INSERT @tables SELECT OBJECT_ID(QUOTENAME(t.Name)) FROM (VALUES {names}) t(Name);

            -- The ids themselves, and the columns with a foreign key to one.
            DECLARE @columns TABLE (TableId int, ColumnId int, Name sysname, TargetId int NULL, IsNullable bit);
            INSERT @columns
            SELECT c.object_id, c.column_id, c.name, NULL, 0
            FROM sys.columns c JOIN @tables t ON t.Id = c.object_id
            WHERE c.name = 'Id'
            UNION ALL
            SELECT c.object_id, c.column_id, c.name, k.referenced_object_id, c.is_nullable
            FROM sys.foreign_key_columns k
            JOIN @tables t ON t.Id = k.referenced_object_id
            JOIN sys.columns c ON c.object_id = k.parent_object_id AND c.column_id = k.parent_column_id
            UNION ALL
            -- The moves of the stock refer to orders, but without a foreign key.
            SELECT c.object_id, c.column_id, c.name, t.Id, c.is_nullable
            FROM sys.columns c JOIN @tables t ON t.Id = OBJECT_ID('Orders')
            WHERE c.object_id = OBJECT_ID('InventoryTransactions') AND c.name = 'ReferenceId';

            -- What is in the way, and how to make it again. The order is the one to make it in.
            DECLARE @parts TABLE (Position int, DropSql nvarchar(max), CreateSql nvarchar(max));
            INSERT @parts
            SELECT 3,
                CONCAT('ALTER TABLE ', QUOTENAME(OBJECT_NAME(f.parent_object_id)), ' DROP CONSTRAINT ', QUOTENAME(f.name), ';'),
                CONCAT('ALTER TABLE ', QUOTENAME(OBJECT_NAME(f.parent_object_id)), ' ADD CONSTRAINT ', QUOTENAME(f.name),
                    ' FOREIGN KEY (', QUOTENAME(COL_NAME(k.parent_object_id, k.parent_column_id)), ') REFERENCES ',
                    QUOTENAME(OBJECT_NAME(f.referenced_object_id)), ' ([Id]) ON DELETE ',
                    REPLACE(f.delete_referential_action_desc, '_', ' ') COLLATE DATABASE_DEFAULT, ';')
            FROM sys.foreign_keys f
            JOIN sys.foreign_key_columns k ON k.constraint_object_id = f.object_id
            JOIN @tables t ON t.Id = f.referenced_object_id;

            INSERT @parts
            SELECT IIF(i.is_primary_key = 1, 1, 2),
                IIF(i.is_primary_key = 1,
                    CONCAT('ALTER TABLE ', QUOTENAME(OBJECT_NAME(i.object_id)), ' DROP CONSTRAINT ', QUOTENAME(i.name), ';'),
                    CONCAT('DROP INDEX ', QUOTENAME(i.name), ' ON ', QUOTENAME(OBJECT_NAME(i.object_id)), ';')),
                IIF(i.is_primary_key = 1,
                    CONCAT('ALTER TABLE ', QUOTENAME(OBJECT_NAME(i.object_id)), ' ADD CONSTRAINT ', QUOTENAME(i.name),
                        ' PRIMARY KEY ', i.type_desc COLLATE DATABASE_DEFAULT, ' (', parts.Keys, ');'),
                    CONCAT('CREATE ', IIF(i.is_unique = 1, 'UNIQUE ', ''), 'INDEX ', QUOTENAME(i.name), ' ON ',
                        QUOTENAME(OBJECT_NAME(i.object_id)), ' (', parts.Keys, ')',
                        ' INCLUDE (' + parts.Included + ')', ' WHERE ' + i.filter_definition, ';'))
            FROM sys.indexes i
            CROSS APPLY (
                SELECT (
                        SELECT STRING_AGG(CONCAT(QUOTENAME(COL_NAME(c.object_id, c.column_id)),
                            IIF(c.is_descending_key = 1, ' DESC', '')), ', ') WITHIN GROUP (ORDER BY c.key_ordinal)
                        FROM sys.index_columns c
                        WHERE c.object_id = i.object_id AND c.index_id = i.index_id AND c.is_included_column = 0) AS Keys,
                    (
                        SELECT STRING_AGG(QUOTENAME(COL_NAME(c.object_id, c.column_id)), ', ')
                            WITHIN GROUP (ORDER BY c.index_column_id)
                        FROM sys.index_columns c
                        WHERE c.object_id = i.object_id AND c.index_id = i.index_id AND c.is_included_column = 1) AS Included
            ) parts
            WHERE EXISTS (
                SELECT 1 FROM sys.index_columns c
                JOIN @columns changed ON changed.TableId = c.object_id AND changed.ColumnId = c.column_id
                WHERE c.object_id = i.object_id AND c.index_id = i.index_id);

            INSERT @parts
            SELECT DISTINCT 4,
                CONCAT('ALTER TABLE ', QUOTENAME(OBJECT_NAME(k.parent_object_id)), ' DROP CONSTRAINT ', QUOTENAME(k.name), ';'),
                CONCAT('ALTER TABLE ', QUOTENAME(OBJECT_NAME(k.parent_object_id)), ' ADD CONSTRAINT ', QUOTENAME(k.name),
                    ' CHECK ', k.definition, ';')
            FROM sys.check_constraints k
            JOIN @columns changed ON changed.TableId = k.parent_object_id
                AND CHARINDEX(QUOTENAME(changed.Name), k.definition) > 0;

            DECLARE @drop nvarchar(max) =
                (SELECT STRING_AGG(DropSql, ' ') WITHIN GROUP (ORDER BY Position DESC) FROM @parts);
            DECLARE @create nvarchar(max) =
                (SELECT STRING_AGG(CreateSql, ' ') WITHIN GROUP (ORDER BY Position) FROM @parts);

            DECLARE @add nvarchar(max) = (
                SELECT STRING_AGG(CAST(CONCAT('ALTER TABLE ', QUOTENAME(OBJECT_NAME(TableId)), ' ADD ', QUOTENAME(Name + '_New'),
                    ' uniqueidentifier ',
                    -- NEWID is random, unlike NEWSEQUENTIALID.
                    IIF(TargetId IS NULL,
                        CONCAT('NOT NULL CONSTRAINT ', QUOTENAME('DF_New_' + OBJECT_NAME(TableId)), ' DEFAULT NEWID()'),
                        'NULL'), ';') AS nvarchar(max)), ' ')
                FROM @columns);
            DECLARE @fill nvarchar(max) = (
                SELECT STRING_AGG(CAST(CONCAT('UPDATE r SET ', QUOTENAME(Name + '_New'), ' = t.[Id_New] FROM ',
                    QUOTENAME(OBJECT_NAME(TableId)), ' r JOIN ', QUOTENAME(OBJECT_NAME(TargetId)),
                    ' t ON t.[Id] = r.', QUOTENAME(Name), ';') AS nvarchar(max)), ' ')
                FROM @columns WHERE TargetId IS NOT NULL);
            -- The audit log keeps ids as text. It has no foreign key, because it also remembers what was deleted.
            DECLARE @audit nvarchar(max) = (
                SELECT STRING_AGG(CAST(CONCAT('UPDATE a SET [EntityId] = LOWER(CONVERT(char(36), t.[Id_New])) FROM [AuditLogs] a JOIN ',
                    QUOTENAME(names.TableName), ' t ON a.[EntityId] = CONVERT(varchar(20), t.[Id]) WHERE a.[EntityName] = ''',
                    names.EntityName, ''';') AS nvarchar(max)), ' ')
                FROM (VALUES
                    ('Users', 'User'), ('Roles', 'Role'), ('Coupons', 'Coupon'), ('Orders', 'Order'), ('Payments', 'Payment'),
                    ('ReturnRequests', 'ReturnRequest'), ('ProductReviews', 'ProductReview')) names(TableName, EntityName)
                JOIN @tables t ON t.Id = OBJECT_ID(names.TableName));
            SET @audit = CONCAT(@audit, (
                SELECT STRING_AGG(CAST(CONCAT('UPDATE a SET [Details] = JSON_MODIFY(a.[Details], ''', names.Path,
                    ''', LOWER(CONVERT(char(36), t.[Id_New]))) FROM [AuditLogs] a JOIN ', QUOTENAME(names.TableName),
                    ' t ON JSON_VALUE(a.[Details], ''', names.Path, ''') = CONVERT(varchar(20), t.[Id]);') AS nvarchar(max)), ' ')
                FROM (VALUES ('Orders', '$.orderId'), ('ReturnRequests', '$.returnRequestId')) names(TableName, Path)
                JOIN @tables t ON t.Id = OBJECT_ID(names.TableName)));
            DECLARE @replace nvarchar(max) = (
                SELECT STRING_AGG(CAST(CONCAT(
                    IIF(TargetId IS NULL, CONCAT('ALTER TABLE ', QUOTENAME(OBJECT_NAME(TableId)), ' DROP CONSTRAINT ',
                        QUOTENAME('DF_New_' + OBJECT_NAME(TableId)), ';'), ''),
                    ' ALTER TABLE ', QUOTENAME(OBJECT_NAME(TableId)), ' DROP COLUMN ', QUOTENAME(Name), ';',
                    ' EXEC sp_rename ''', QUOTENAME(OBJECT_NAME(TableId)), '.', QUOTENAME(Name + '_New'), ''', ''', Name,
                    ''', ''COLUMN'';') AS nvarchar(max)), ' ')
                FROM @columns);
            DECLARE @require nvarchar(max) = (
                SELECT STRING_AGG(CAST(CONCAT('ALTER TABLE ', QUOTENAME(OBJECT_NAME(TableId)), ' ALTER COLUMN ', QUOTENAME(Name),
                    ' uniqueidentifier NOT NULL;') AS nvarchar(max)), ' ')
                FROM @columns WHERE IsNullable = 0);

            EXEC (@drop);
            EXEC (@add);
            EXEC (N'{setKnown.Replace("'", "''")}');
            EXEC (@fill);
            EXEC (@audit);
            EXEC (@replace);
            EXEC (@require);
            EXEC (@create);
            """);
    }
}
