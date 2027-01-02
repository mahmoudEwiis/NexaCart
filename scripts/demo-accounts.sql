/*
  Adds accounts that visitors of a demo can sign in with: one employee for each role, a super admin too, and a customer. The README has
  their password, so everybody knows it:
    sqlcmd -S ".\SQLEXPRESS" -E -C -d NexaCartDb -f 65001 -i scripts/demo-accounts.sql
  On a hosting, paste it into the query window of its database page.

  If it answers "Operand type clash", the database is older than this release. Update it first, and run it again:
    dotnet ef database update -p src/NexaCart.Infrastructure -s src/NexaCart.API     (from the folder backend)

  NEVER run it in a store with real customers: these employees see names, phone numbers and addresses.

  Every visitor can be super admin, and so can turn off your own account or take its role. This gives both back:
    SET QUOTED_IDENTIFIER ON;
    UPDATE Users SET IsActive = 1 WHERE Email = 'you@example.com';
    INSERT UserRoles (UserId, RoleId) SELECT u.Id, r.Id FROM Users u JOIN Roles r ON r.Name = 'SuperAdmin'
    WHERE u.Email = 'you@example.com' AND NOT EXISTS (SELECT 1 FROM UserRoles x WHERE x.UserId = u.Id AND x.RoleId = r.Id);
  To have no super admin among them, delete the line of admin@nexacart.example below.

  Run it again whenever a visitor changed something: the accounts get their password, name and role back.
  To remove the accounts from a store, deactivate them: UPDATE Users SET IsActive = 0 WHERE Email LIKE '%@nexacart.example'
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_WARNINGS ON;
SET ANSI_PADDING ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;

-- Of the password in the README, as ASP.NET Core Identity stores it.
DECLARE @PasswordHash nvarchar(200) = N'AQAAAAIAAYagAAAAEH5y2itXlyomUrsc48t4mWuyrHSaUSZKZ8Poa2T4JxltPoBWzrolAr7zMVyn1r+DOQ==';
DECLARE @Now datetimeoffset = SYSDATETIMEOFFSET() AT TIME ZONE 'UTC';

DECLARE @Accounts TABLE (Email nvarchar(100) PRIMARY KEY, FullName nvarchar(100), RoleName nvarchar(50), Phone nvarchar(20));
INSERT @Accounts VALUES
    (N'admin@nexacart.example', N'Youssef Amin', N'SuperAdmin', N'+201000000006'),
    (N'manager@nexacart.example', N'Mona Hassan', N'StoreManager', N'+201000000001'),
    (N'products@nexacart.example', N'Karim Adel', N'ProductManager', N'+201000000002'),
    (N'orders@nexacart.example', N'Dina Mansour', N'OrderManager', N'+201000000003'),
    (N'stock@nexacart.example', N'Omar Helmy', N'InventoryManager', N'+201000000004'),
    (N'customer@nexacart.example', N'Sara Nabil', N'Customer', N'+201000000005');

IF EXISTS (SELECT 1 FROM @Accounts a WHERE NOT EXISTS (SELECT 1 FROM Roles r WHERE r.Name = a.RoleName))
    THROW 50000, 'This is not the database of a store that was started once.', 1;

BEGIN TRANSACTION;

UPDATE u SET FullName = a.FullName, IsActive = 1, UpdatedAt = @Now, PasswordHash = @PasswordHash, EmailConfirmed = 1,
    SecurityStamp = CAST(NEWID() AS nvarchar(36)), ConcurrencyStamp = CAST(NEWID() AS nvarchar(36)),
    PhoneNumber = a.Phone, AccessFailedCount = 0, LockoutEnd = NULL
FROM Users u JOIN @Accounts a ON a.Email = u.Email;

INSERT Users (Id, FullName, IsActive, CreatedAt, UserName, NormalizedUserName, Email, NormalizedEmail, EmailConfirmed,
    PasswordHash, SecurityStamp, ConcurrencyStamp, PhoneNumber, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled,
    AccessFailedCount, Language)
SELECT NEWID(), a.FullName, 1, @Now, a.Email, UPPER(a.Email), a.Email, UPPER(a.Email), 1,
    @PasswordHash, CAST(NEWID() AS nvarchar(36)), CAST(NEWID() AS nvarchar(36)), a.Phone, 0, 0, 1, 0, 'en'
FROM @Accounts a WHERE NOT EXISTS (SELECT 1 FROM Users u WHERE u.Email = a.Email);

DELETE ur FROM UserRoles ur JOIN Users u ON u.Id = ur.UserId JOIN @Accounts a ON a.Email = u.Email;
INSERT UserRoles (UserId, RoleId)
SELECT u.Id, r.Id FROM @Accounts a JOIN Users u ON u.Email = a.Email JOIN Roles r ON r.Name = a.RoleName;

-- So the customer can order right away.
INSERT Addresses (Id, UserId, RecipientName, PhoneNumber, GovernorateId, City, Street, BuildingNumber, IsDefault, CreatedAt)
SELECT NEWID(), u.Id, u.FullName, u.PhoneNumber, 1, N'Nasr City', N'El Nasr Street', N'12', 1, @Now
FROM Users u
WHERE u.Email = N'customer@nexacart.example' AND NOT EXISTS (SELECT 1 FROM Addresses a WHERE a.UserId = u.Id);

COMMIT;

SELECT a.Email, a.RoleName AS Role FROM @Accounts a ORDER BY a.Email;
