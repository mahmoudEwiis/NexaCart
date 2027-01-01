/*
  Adds 1000 made-up customers with an address each, who registered during the last year:
    sqlcmd -S ".\SQLEXPRESS" -E -C -d NexaCartDb -f 65001 -i scripts/demo-customers.sql
  On a hosting, paste it into the query window of its database page.

  They have no orders; demo-year.sql adds customers with orders. Both can run in the same store, in any order.
  All or nothing, and only once in a database. Nobody can sign in as one of them, as they have no password.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_WARNINGS ON;
SET ANSI_PADDING ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;

DECLARE @CustomerCount int = 1000;

DECLARE @Now datetime2(0) = SYSUTCDATETIME();
DECLARE @Domain nvarchar(50) = N'@shopper.example';
DECLARE @CustomerRole int = (SELECT Id FROM Roles WHERE Name = N'Customer');

IF @CustomerRole IS NULL
    THROW 50000, 'This is not the database of a store that was started once.', 1;
IF EXISTS (SELECT 1 FROM Users WHERE Email LIKE N'%' + @Domain)
    THROW 50000, 'This store already has these customers.', 1;

BEGIN TRANSACTION;

DECLARE @First TABLE (Id int PRIMARY KEY, En nvarchar(30), Ar nvarchar(30));
INSERT @First VALUES
    (0, N'Ahmed', N'أحمد'), (1, N'Sara', N'سارة'), (2, N'Mohamed', N'محمد'), (3, N'Mona', N'منى'),
    (4, N'Omar', N'عمر'), (5, N'Nour', N'نور'), (6, N'Youssef', N'يوسف'), (7, N'Mariam', N'مريم'),
    (8, N'Khaled', N'خالد'), (9, N'Yasmin', N'ياسمين'), (10, N'Mostafa', N'مصطفى'), (11, N'Hana', N'هنا'),
    (12, N'Karim', N'كريم'), (13, N'Salma', N'سلمى'), (14, N'Tarek', N'طارق'), (15, N'Dina', N'دينا'),
    (16, N'Hassan', N'حسن'), (17, N'Farida', N'فريدة'), (18, N'Amr', N'عمرو'), (19, N'Aya', N'آية'),
    (20, N'Sherif', N'شريف'), (21, N'Heba', N'هبة'), (22, N'Mahmoud', N'محمود'), (23, N'Laila', N'ليلى'),
    (24, N'Ibrahim', N'إبراهيم'), (25, N'Rana', N'رنا'), (26, N'Ali', N'علي'), (27, N'Nada', N'ندى'),
    (28, N'Hossam', N'حسام');
DECLARE @Last TABLE (Id int PRIMARY KEY, En nvarchar(30), Ar nvarchar(30));
INSERT @Last VALUES
    (0, N'Hassan', N'حسن'), (1, N'Ibrahim', N'إبراهيم'), (2, N'Fathy', N'فتحي'), (3, N'El Sayed', N'السيد'),
    (4, N'Mansour', N'منصور'), (5, N'Farouk', N'فاروق'), (6, N'Shawky', N'شوقي'), (7, N'Nabil', N'نبيل'),
    (8, N'Saleh', N'صالح'), (9, N'Gamal', N'جمال'), (10, N'Ramadan', N'رمضان'), (11, N'Osman', N'عثمان'),
    (12, N'Helmy', N'حلمي'), (13, N'Zaki', N'زكي'), (14, N'Abdallah', N'عبد الله'), (15, N'Kamel', N'كامل'),
    (16, N'Younes', N'يونس'), (17, N'Hamdy', N'حمدي'), (18, N'Salem', N'سالم'), (19, N'Lotfy', N'لطفي'),
    (20, N'Badawy', N'بدوي'), (21, N'Taha', N'طه'), (22, N'Adel', N'عادل');

SELECT n.N AS Position,
    CASE WHEN n.N % 10 < 7 THEN 'ar' ELSE 'en' END AS Language,
    CASE WHEN n.N % 10 < 7 THEN f.Ar + N' ' + l.Ar ELSE f.En + N' ' + l.En END AS FullName,
    N'shopper' + RIGHT(N'0000' + CAST(n.N AS nvarchar(10)), 5) + @Domain AS Email,
    N'+2010001' + RIGHT(N'00000' + CAST(n.N AS nvarchar(10)), 5) AS Phone,
    -- More of them every month.
    DATEADD(minute, CAST((POWER((n.N - 0.5) / @CustomerCount, 0.7) - 1) * 365 * 1440 AS int), @Now) AS Joined,
    CAST(NULL AS int) AS UserId
INTO #Customers
FROM (
    SELECT TOP (@CustomerCount) CAST(ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS int) AS N
    FROM sys.all_objects a CROSS JOIN sys.all_objects b
) n
JOIN @First f ON f.Id = (n.N + 11) % 29
-- So that few of them have the same name.
JOIN @Last l ON l.Id = (n.N * 7 + n.N / 667) % 23;

INSERT Users (FullName, IsActive, CreatedAt, UserName, NormalizedUserName, Email, NormalizedEmail, EmailConfirmed,
    SecurityStamp, ConcurrencyStamp, PhoneNumber, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled,
    AccessFailedCount, Language)
SELECT FullName, 1, TODATETIMEOFFSET(Joined, 0), Email, UPPER(Email), Email, UPPER(Email), 1,
    CAST(NEWID() AS nvarchar(36)), CAST(NEWID() AS nvarchar(36)), Phone, 0, 0, 1, 0, Language
FROM #Customers ORDER BY Position;
UPDATE c SET UserId = u.Id FROM #Customers c JOIN Users u ON u.Email = c.Email;
INSERT UserRoles (UserId, RoleId) SELECT UserId, @CustomerRole FROM #Customers;

-- Half of Egypt's online shoppers live around Cairo.
DECLARE @Cities TABLE (Id int IDENTITY(0, 1) PRIMARY KEY, GovernorateId int, En nvarchar(50), Ar nvarchar(50));
INSERT @Cities (GovernorateId, En, Ar) VALUES
    (1, N'Nasr City', N'مدينة نصر'), (1, N'Maadi', N'المعادي'), (1, N'Heliopolis', N'مصر الجديدة'),
    (1, N'New Cairo', N'القاهرة الجديدة'), (1, N'Shubra', N'شبرا'), (2, N'Dokki', N'الدقي'),
    (2, N'6th of October', N'السادس من أكتوبر'), (2, N'Haram', N'الهرم'), (3, N'Smouha', N'سموحة'),
    (3, N'Miami', N'ميامي'), (4, N'Banha', N'بنها'), (5, N'Zagazig', N'الزقازيق'), (6, N'Mansoura', N'المنصورة'),
    (7, N'Tanta', N'طنطا'), (8, N'Shebin El Kom', N'شبين الكوم'), (12, N'Port Fouad', N'بورفؤاد'),
    (18, N'Asyut', N'أسيوط'), (21, N'Luxor', N'الأقصر'), (23, N'Hurghada', N'الغردقة');
DECLARE @Streets TABLE (Id int PRIMARY KEY, En nvarchar(50), Ar nvarchar(50));
INSERT @Streets VALUES
    (0, N'El Nasr Street', N'شارع النصر'), (1, N'El Gomhoria Street', N'شارع الجمهورية'),
    (2, N'El Horreya Street', N'شارع الحرية'), (3, N'El Salam Street', N'شارع السلام'),
    (4, N'El Nil Street', N'شارع النيل'), (5, N'El Zohour Street', N'شارع الزهور'),
    (6, N'El Madina Street', N'شارع المدينة');

INSERT Addresses (UserId, RecipientName, PhoneNumber, GovernorateId, City, Street, BuildingNumber, IsDefault, CreatedAt)
SELECT c.UserId, c.FullName, c.Phone, t.GovernorateId, IIF(c.Language = 'ar', t.Ar, t.En),
    IIF(c.Language = 'ar', s.Ar, s.En), CAST(c.Position * 13 % 90 + 1 AS nvarchar(10)), 1, TODATETIMEOFFSET(c.Joined, 0)
FROM #Customers c
JOIN @Cities t ON t.Id = c.Position * 11 % 19
JOIN @Streets s ON s.Id = c.Position * 3 % 7;

COMMIT;

SELECT COUNT(*) AS CustomersAdded FROM #Customers;
DROP TABLE #Customers;
