/*
  Shows a store as it would look after a year: customers, their addresses and orders, stock that came and went, cash,
  refunds, returns, reviews, wishlists, coupons and notifications, up to this moment.

  Only for a store with demo products, so run demo-products.mjs first:
    node scripts/demo-products.mjs
    sqlcmd -S ".\SQLEXPRESS" -E -C -d NexaCartDb -f 65001 -i scripts/demo-year.sql
  On a hosting, paste it into the query window of its database page.

  It is SQL and not a program that uses the API, because the API only knows the present: nobody can order last March.
  All or nothing: when something is wrong, it stops and changes nothing. It only runs once in a database.
  The customers are made up and have no password, so nobody can sign in as one. No emails are sent.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_WARNINGS ON;
SET ANSI_PADDING ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;

DECLARE @CustomerCount int = 400;
DECLARE @OrderCount int = 3000;

DECLARE @Now datetime2(0) = SYSUTCDATETIME();
DECLARE @Start datetime2(0) = DATEADD(day, -365, CAST(CAST(@Now AS date) AS datetime2(0)));
DECLARE @Domain nvarchar(50) = N'@customer.example';
DECLARE @Staff uniqueidentifier = (
    SELECT TOP (1) u.Id FROM Users u JOIN UserRoles ur ON ur.UserId = u.Id JOIN Roles r ON r.Id = ur.RoleId
    WHERE r.Name = N'SuperAdmin' ORDER BY u.CreatedAt, u.Id);
DECLARE @CustomerRole uniqueidentifier = (SELECT Id FROM Roles WHERE Name = N'Customer');
DECLARE @TaxRate decimal(18, 2), @FreeFrom decimal(18, 2), @ReturnDays int;
SELECT @TaxRate = TaxRate, @FreeFrom = FreeShippingThreshold, @ReturnDays = ReturnWindowDays FROM StoreSettings;

IF @Staff IS NULL OR @CustomerRole IS NULL OR @TaxRate IS NULL
    THROW 50000, 'This is not the database of a store that was started once.', 1;
IF EXISTS (SELECT 1 FROM Users WHERE Email LIKE N'%' + @Domain)
    THROW 50000, 'This store already has the demo customers.', 1;

BEGIN TRANSACTION;

/* ---------- Products: most of them were there from the start, the others came during the year ---------- */

-- Those that somebody already ordered keep their real history.
SELECT p.Id, ROW_NUMBER() OVER (ORDER BY p.CreatedAt, p.Id) AS Position, CAST(NULL AS datetime2(0)) AS Launched
INTO #Products
FROM Products p
WHERE p.IsActive = 1 AND p.IsPublished = 1
  AND EXISTS (SELECT 1 FROM ProductVariants v WHERE v.ProductId = p.Id AND v.Sku LIKE 'DEMO-%')
  AND NOT EXISTS (
      SELECT 1 FROM InventoryTransactions t JOIN ProductVariants v ON v.Id = t.ProductVariantId
      WHERE v.ProductId = p.Id AND t.ReferenceId IS NOT NULL);

DECLARE @ProductCount int = (SELECT COUNT(*) FROM #Products);
IF @ProductCount < 20
    THROW 50000, 'There are too few demo products. Run scripts/demo-products.mjs first.', 1;

UPDATE #Products SET Launched = CASE
    WHEN Position <= @ProductCount * 0.7 THEN DATEADD(minute, 7 * Position, DATEADD(day, -10, @Start))
    ELSE DATEADD(minute, CAST((Position - @ProductCount * 0.7) / (@ProductCount * 0.3) * 350 * 1440 AS int), @Start)
END;

UPDATE p SET CreatedAt = TODATETIMEOFFSET(d.Launched, 0), UpdatedAt = TODATETIMEOFFSET(d.Launched, 0)
FROM Products p JOIN #Products d ON d.Id = p.Id;
UPDATE t SET CreatedAt = TODATETIMEOFFSET(DATEADD(minute, 5, d.Launched), 0)
FROM InventoryTransactions t
JOIN ProductVariants v ON v.Id = t.ProductVariantId
JOIN #Products d ON d.Id = v.ProductId;

-- What can be sold. A few products are much more popular: they are in this list many times.
SELECT ROW_NUMBER() OVER (ORDER BY d.Launched, v.Id, n.N) AS Position, v.Id AS VariantId, d.Launched
INTO #Pool
FROM #Products d
JOIN ProductVariants v ON v.ProductId = d.Id AND v.IsActive = 1
JOIN Inventories i ON i.ProductVariantId = v.Id AND i.OnHandQuantity >= 8
CROSS APPLY (
    SELECT CASE WHEN d.Position * 7919 % 100 < 4 THEN 14 WHEN d.Position * 7919 % 100 < 20 THEN 4 ELSE 1 END AS Times
) popular
JOIN (VALUES (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14)) n(N) ON n.N <= popular.Times;
CREATE UNIQUE CLUSTERED INDEX IX_Pool ON #Pool (Position);
IF NOT EXISTS (SELECT 1 FROM #Pool WHERE Launched < @Start)
    THROW 50000, 'None of the demo products has enough stock.', 1;

/* ---------- Every number up to the count of orders ---------- */

SELECT TOP (CASE WHEN @OrderCount > @CustomerCount THEN @OrderCount ELSE @CustomerCount END)
    ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS N
INTO #Numbers
FROM sys.all_objects a CROSS JOIN sys.all_objects b;

/* ---------- Customers: more and more of them register ---------- */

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

-- The first ones are there on the first day, so that every order finds somebody.
SELECT n.N AS Position,
    CASE WHEN n.N % 10 < 7 THEN 'ar' ELSE 'en' END AS Language,
    CASE WHEN n.N % 10 < 7 THEN f.Ar + N' ' + l.Ar ELSE f.En + N' ' + l.En END AS FullName,
    N'demo' + RIGHT(N'000' + CAST(n.N AS nvarchar(10)), 4) + @Domain AS Email,
    N'+20100000' + RIGHT(N'0000' + CAST(n.N AS nvarchar(10)), 4) AS Phone,
    CASE WHEN n.N <= 12 THEN DATEADD(hour, n.N - 24, @Start)
        ELSE DATEADD(minute, CAST(POWER((n.N - 12.0) / (@CustomerCount - 11.0), 0.8) * 364 * 1440 AS int), @Start)
    END AS Joined,
    NEWID() AS UserId
INTO #Customers
FROM #Numbers n
JOIN @First f ON f.Id = n.N % 29
JOIN @Last l ON l.Id = n.N * 7 % 23
WHERE n.N <= @CustomerCount;

INSERT Users (Id, FullName, IsActive, CreatedAt, UserName, NormalizedUserName, Email, NormalizedEmail, EmailConfirmed,
    SecurityStamp, ConcurrencyStamp, PhoneNumber, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled,
    AccessFailedCount, Language)
SELECT UserId, FullName, 1, TODATETIMEOFFSET(Joined, 0), Email, UPPER(Email), Email, UPPER(Email), 1,
    CAST(NEWID() AS nvarchar(36)), CAST(NEWID() AS nvarchar(36)), Phone, 0, 0, 1, 0, Language
FROM #Customers ORDER BY Position;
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

INSERT Addresses (Id, UserId, RecipientName, PhoneNumber, GovernorateId, City, Street, BuildingNumber, IsDefault, CreatedAt)
SELECT NEWID(), c.UserId, c.FullName, c.Phone, t.GovernorateId, IIF(c.Language = 'ar', t.Ar, t.En),
    IIF(c.Language = 'ar', s.Ar, s.En), CAST(c.Position * 13 % 90 + 1 AS nvarchar(10)), 1,
    TODATETIMEOFFSET(DATEADD(minute, 4, c.Joined), 0)
FROM #Customers c
JOIN @Cities t ON t.Id = c.Position * 11 % 19
JOIN @Streets s ON s.Id = c.Position * 3 % 7;

-- Only where the store has no price yet.
INSERT ShippingRates (GovernorateId, Price)
SELECT g.Id, CASE WHEN g.Id <= 2 THEN 45 WHEN g.Id <= 14 THEN 60 ELSE 85 END
FROM Governorates g WHERE NOT EXISTS (SELECT 1 FROM ShippingRates r WHERE r.GovernorateId = g.Id);

/* ---------- Coupons ---------- */

INSERT Coupons (Id, Code, DiscountType, DiscountValue, MinimumOrderAmount, MaximumDiscountAmount, StartsAt, EndsAt,
    TotalUsageLimit, PerCustomerUsageLimit, UsedCount, IsActive, CreatedAt)
SELECT NEWID(), c.Code, c.Type, c.Value, c.Minimum, c.Maximum, TODATETIMEOFFSET(@Start, 0), NULL, NULL, NULL, 0, 1,
    TODATETIMEOFFSET(@Start, 0)
FROM (VALUES ('DEMO10', 'Percentage', 10, 300, 200), ('DEMO75', 'FixedAmount', 75, 800, NULL))
    c(Code, Type, Value, Minimum, Maximum)
WHERE NOT EXISTS (SELECT 1 FROM Coupons e WHERE e.Code = c.Code);

/* ---------- Orders: more every month, on weekends, and during the big offers of November ---------- */

SELECT d.N - 1 AS DayNumber,
    SUM((0.35 + 1.3 * d.N / 366.0)
        * CASE DATEDIFF(day, '19000105', DATEADD(day, d.N - 1, @Start)) % 7 WHEN 0 THEN 1.5 WHEN 6 THEN 1.25 ELSE 1 END
        * CASE WHEN MONTH(DATEADD(day, d.N - 1, @Start)) = 11 AND DAY(DATEADD(day, d.N - 1, @Start)) >= 18 THEN 2.2
               WHEN MONTH(DATEADD(day, d.N - 1, @Start)) IN (7, 8) THEN 1.25 ELSE 1 END
        * (0.75 + 0.5 * (d.N * 37 % 100) / 100.0)
        -- Today isn't over.
        * CASE WHEN d.N = 366 THEN DATEDIFF(minute, CAST(@Now AS date), @Now) / 1440.0 ELSE 1 END)
        OVER (ORDER BY d.N ROWS UNBOUNDED PRECEDING) AS Total
INTO #Days
FROM #Numbers d WHERE d.N <= 366;
IF (SELECT COUNT(*) FROM #Days) < 366 THROW 50000, 'The count of orders has to be at least 366.', 1;

-- Random numbers are stored before they are used, because each use of NEWID() would be another one.
SELECT n.N,
    ABS(CHECKSUM(NEWID()) % 10000) / 10000.0 AS RTime, ABS(CHECKSUM(NEWID()) % 10000) / 10000.0 AS RCustomer,
    ABS(CHECKSUM(NEWID()) % 10000) / 10000.0 AS RSize, ABS(CHECKSUM(NEWID()) % 10000) / 10000.0 AS RStatus,
    ABS(CHECKSUM(NEWID()) % 10000) / 10000.0 AS RSpeed, ABS(CHECKSUM(NEWID()) % 10000) / 10000.0 AS RCoupon,
    ABS(CHECKSUM(NEWID()) % 10000) / 10000.0 AS RExtra
INTO #Random
FROM #Numbers n WHERE n.N <= @OrderCount;

DECLARE @Weight float = (SELECT MAX(Total) FROM #Days);
DECLARE @Minutes int = DATEDIFF(minute, CAST(@Now AS date), @Now);
SELECT ROW_NUMBER() OVER (ORDER BY t.Placed, r.N) AS K, t.Placed, r.RCustomer, r.RSize, r.RStatus, r.RSpeed,
    r.RCoupon, r.RExtra, DATEDIFF(minute, t.Placed, @Now) / 60.0 AS Age
INTO #Placed
FROM #Random r
CROSS APPLY (SELECT MIN(DayNumber) AS DayNumber FROM #Days WHERE Total >= (r.N - 0.5) / @OrderCount * @Weight) d
CROSS APPLY (
    SELECT CASE WHEN d.DayNumber = 365 THEN DATEADD(minute, CAST(r.RTime * @Minutes AS int), CAST(CAST(@Now AS date) AS datetime2(0)))
        -- From the morning until after midnight, mostly in the evening.
        ELSE DATEADD(second, CAST((7 + 14.9 * POWER(r.RTime, 0.7)) * 3600 AS int), DATEADD(day, d.DayNumber, @Start)) END AS Placed
) t;

SELECT p.K, p.Placed, p.Age, p.RSize, p.RCoupon, p.RExtra, c.UserId, c.Position AS Customer, a.Id AS AddressId,
    s.Status,
    -- The hours between the steps, which are shorter when the order is too young for them.
    h.Confirmed * f.Fit AS HConfirmed, h.Processing * f.Fit AS HProcessing, h.Shipped * f.Fit AS HShipped,
    h.Finished * f.Fit AS HFinished,
    CONVERT(varchar(6), p.Placed AT TIME ZONE 'UTC' AT TIME ZONE 'Egypt Standard Time', 12) + '-'
        + RIGHT('00000' + CAST(CAST(p.K AS bigint) * 104729 % 1000000 AS varchar(6)), 6) AS Number,
    NEWID() AS IdempotencyKey
INTO #Chosen
FROM #Placed p
CROSS APPLY (SELECT COUNT(*) AS Count FROM #Customers WHERE Joined < DATEADD(hour, -1, p.Placed)) joined
JOIN #Customers c ON c.Position = 1 + CAST(POWER(p.RCustomer, 1.25) * joined.Count AS int)
JOIN Addresses a ON a.UserId = c.UserId AND a.IsDefault = 1
CROSS APPLY (
    SELECT CASE
        WHEN p.RStatus < 0.07 AND p.Age > 6 THEN 'Cancelled'
        WHEN p.RStatus < 0.11 AND p.Age > 120 THEN 'Returned'
        WHEN p.Age > 168 THEN 'Delivered'
        WHEN p.Age > 96 THEN IIF(p.RStatus < 0.7, 'Delivered', 'Shipped')
        WHEN p.Age > 48 THEN IIF(p.RStatus < 0.65, 'Shipped', 'Processing')
        WHEN p.Age > 20 THEN IIF(p.RStatus < 0.45, 'Processing', 'Confirmed')
        WHEN p.Age > 3 THEN IIF(p.RStatus < 0.4, 'Confirmed', 'Pending')
        ELSE 'Pending' END AS Status
) s
CROSS APPLY (
    SELECT 1 + 11 * p.RSpeed AS Confirmed, 4 + 14 * p.RSpeed AS Processing, 10 + 30 * p.RSpeed AS Shipped,
        CASE s.Status WHEN 'Cancelled' THEN 2 + 20 * p.RSpeed ELSE 34 + 80 * p.RSpeed END AS Finished
) h
CROSS APPLY (
    SELECT CASE s.Status WHEN 'Pending' THEN 0 WHEN 'Confirmed' THEN h.Confirmed WHEN 'Processing' THEN h.Processing
        WHEN 'Shipped' THEN h.Shipped ELSE h.Finished END AS Needed
) needed
CROSS APPLY (SELECT CASE WHEN needed.Needed > p.Age * 0.9 THEN p.Age * 0.9 / needed.Needed ELSE 1 END AS Fit) f;
CREATE UNIQUE CLUSTERED INDEX IX_Chosen ON #Chosen (K);

/* What is in them. Nobody orders what wasn't in the store yet. */
SELECT c.K, n.N AS Line, ABS(CHECKSUM(NEWID()) % 1000000) / 1000000.0 AS RProduct,
    IIF(ABS(CHECKSUM(NEWID()) % 100) < 18, 2, 1) AS Quantity
INTO #Wanted
FROM #Chosen c
JOIN (VALUES (1),(2),(3),(4)) n(N)
    ON n.N <= CASE WHEN c.RSize < 0.5 THEN 1 WHEN c.RSize < 0.79 THEN 2 WHEN c.RSize < 0.93 THEN 3 ELSE 4 END;

SELECT x.K, ROW_NUMBER() OVER (PARTITION BY x.K ORDER BY x.Line) AS Line, x.VariantId, x.Quantity, v.ProductId,
    v.Sku, v.Price, CAST(0 AS decimal(18, 2)) AS Discount
INTO #Lines
FROM (
    SELECT w.K, w.Line, w.Quantity, p.VariantId, ROW_NUMBER() OVER (PARTITION BY w.K, p.VariantId ORDER BY w.Line) AS Copy
    FROM #Wanted w
    JOIN #Chosen c ON c.K = w.K
    CROSS APPLY (SELECT MAX(Position) AS Count FROM #Pool WHERE Launched < DATEADD(hour, -2, c.Placed)) known
    JOIN #Pool p ON p.Position = 1 + CAST(w.RProduct * known.Count AS int)
) x
JOIN ProductVariants v ON v.Id = x.VariantId
WHERE x.Copy = 1;

/* What they cost, by the same rules as OrderPrice and Coupon. */
SELECT c.K, s.Subtotal, k.Code, k.Discount, f.Fee AS ShippingFee, s.Subtotal - k.Discount + f.Fee AS GrandTotal,
    CAST(ROUND((s.Subtotal - k.Discount + f.Fee) * @TaxRate / (100 + @TaxRate), 2) AS decimal(18, 2)) AS Tax
INTO #Prices
FROM #Chosen c
JOIN Addresses a ON a.Id = c.AddressId
JOIN ShippingRates r ON r.GovernorateId = a.GovernorateId
JOIN (SELECT K, CAST(SUM(Price * Quantity) AS decimal(18, 2)) AS Subtotal FROM #Lines GROUP BY K) s ON s.K = c.K
CROSS APPLY (SELECT CASE WHEN @FreeFrom IS NOT NULL AND s.Subtotal >= @FreeFrom THEN 0 ELSE r.Price END AS Fee) f
CROSS APPLY (
    SELECT CASE WHEN c.RCoupon < 0.12 AND s.Subtotal >= 300 THEN 'DEMO10'
        WHEN c.RCoupon BETWEEN 0.12 AND 0.2 AND s.Subtotal >= 800 THEN 'DEMO75' END AS Code
) wanted
CROSS APPLY (
    SELECT wanted.Code, CAST(CASE wanted.Code
        WHEN 'DEMO10' THEN IIF(s.Subtotal * 0.1 > 200, 200, ROUND(s.Subtotal * 0.1, 2))
        WHEN 'DEMO75' THEN 75 ELSE 0 END AS decimal(18, 2)) AS Discount
) k;

-- Shared by what the products cost. Each part is rounded together with those before it, so nothing gets lost.
WITH Shares AS (
    SELECT l.Discount, CAST(ROUND(p.Discount * SUM(l.Price * l.Quantity)
            OVER (PARTITION BY l.K ORDER BY l.Line ROWS UNBOUNDED PRECEDING) / p.Subtotal, 2) AS decimal(18, 2))
        - CAST(ROUND(p.Discount * (SUM(l.Price * l.Quantity)
            OVER (PARTITION BY l.K ORDER BY l.Line ROWS UNBOUNDED PRECEDING) - l.Price * l.Quantity) / p.Subtotal, 2)
            AS decimal(18, 2)) AS Share
    FROM #Lines l JOIN #Prices p ON p.K = l.K
)
UPDATE Shares SET Discount = Share;

-- Every step with its time. A cancelled order never left the store.
SELECT c.K, x.Step, x.Status, x.OldStatus, x.ByCustomer, x.Note,
    DATEADD(second, CAST(x.Hours * 3600 AS int), c.Placed) AS At
INTO #Steps
FROM #Chosen c
CROSS APPLY (SELECT CASE c.Status WHEN 'Pending' THEN 1 WHEN 'Confirmed' THEN 2 WHEN 'Processing' THEN 3
    WHEN 'Shipped' THEN 4 WHEN 'Cancelled' THEN 0 ELSE 5 END AS Count) r
CROSS APPLY (
    SELECT 1 AS Step, 'Pending' AS Status, CAST(NULL AS varchar(20)) AS OldStatus, 1 AS ByCustomer,
        CAST(NULL AS nvarchar(200)) AS Note, 0.0 AS Hours
    UNION ALL SELECT 2, 'Confirmed', 'Pending', 0, NULL, c.HConfirmed WHERE r.Count >= 2
    UNION ALL SELECT 3, 'Processing', 'Confirmed', 0, NULL, c.HProcessing WHERE r.Count >= 3
    UNION ALL SELECT 4, 'Shipped', 'Processing', 0, NULL, c.HShipped WHERE r.Count >= 4
    UNION ALL SELECT 5, c.Status, 'Shipped', 0,
        IIF(c.Status = 'Returned', N'The customer did not accept the delivery', NULL), c.HFinished WHERE r.Count = 5
    UNION ALL SELECT 2, 'Cancelled', 'Pending', IIF(c.RExtra < 0.6, 1, 0),
        IIF(c.RExtra < 0.6, NULL, N'The customer did not answer the phone'), c.HFinished WHERE r.Count = 0
) x;
CREATE CLUSTERED INDEX IX_Steps ON #Steps (K, Step);

-- The carrier brings the cash some days after the delivery.
SELECT c.K, CASE WHEN c.Status = 'Delivered' AND p.GrandTotal > 0 AND paid.At <= @Now THEN paid.At END AS PaidAt, d.At AS DeliveredAt
INTO #Cash
FROM #Chosen c
JOIN #Prices p ON p.K = c.K
JOIN #Steps d ON d.K = c.K AND d.Status = 'Delivered'
CROSS APPLY (SELECT DATEADD(minute, CAST((1 + 3 * c.RExtra) * 1440 AS int), d.At) AS At) paid;

SELECT K, NEWID() AS OrderId INTO #Ids FROM #Chosen;
CREATE UNIQUE CLUSTERED INDEX IX_Ids ON #Ids (K);

INSERT Orders (Id, Number, IdempotencyKey, UserId, PaymentMethod, Status, Subtotal, ShippingFee, TaxTotal, GrandTotal,
    CreatedAt, UpdatedAt, PaidAt, Shipment_CarrierName, Shipment_TrackingNumber, CouponCode, DiscountTotal)
SELECT i.OrderId, c.Number, c.IdempotencyKey, c.UserId, 'CashOnDelivery', c.Status, p.Subtotal, p.ShippingFee, p.Tax,
    p.GrandTotal, TODATETIMEOFFSET(c.Placed, 0), TODATETIMEOFFSET(last.At, 0), TODATETIMEOFFSET(m.PaidAt, 0),
    IIF(c.Status IN ('Shipped', 'Delivered', 'Returned'), CHOOSE(c.K % 3 + 1, N'Fast Delivery', N'Nile Express', N'City Couriers'), NULL),
    IIF(c.Status IN ('Shipped', 'Delivered', 'Returned'), N'DEMO-' + CAST(100000 + c.K AS nvarchar(10)), NULL),
    p.Code, p.Discount
FROM #Chosen c
JOIN #Ids i ON i.K = c.K
JOIN #Prices p ON p.K = c.K
LEFT JOIN #Cash m ON m.K = c.K
CROSS APPLY (SELECT MAX(At) AS At FROM #Steps s WHERE s.K = c.K) last
ORDER BY c.K;

INSERT OrderAddresses (OrderId, RecipientName, PhoneNumber, GovernorateName, GovernorateNameAr, City, Street, BuildingNumber)
SELECT i.OrderId, a.RecipientName, a.PhoneNumber, g.NameEn, g.NameAr, a.City, a.Street, a.BuildingNumber
FROM #Ids i JOIN #Chosen c ON c.K = i.K JOIN Addresses a ON a.Id = c.AddressId JOIN Governorates g ON g.Id = a.GovernorateId;

INSERT OrderItems (Id, OrderId, Position, ProductVariantId, Sku, ProductName, ProductNameAr, VariantDescription, VariantDescriptionAr,
    UnitPrice, Quantity, DiscountAmount)
SELECT NEWID(), i.OrderId, l.Line, l.VariantId, l.Sku, p.Name, p.NameAr, d.En, d.Ar, l.Price, l.Quantity, l.Discount
FROM #Lines l
JOIN #Ids i ON i.K = l.K
JOIN Products p ON p.Id = l.ProductId
OUTER APPLY (
    SELECT STRING_AGG(CAST(a.Name + N': ' + v.Value AS nvarchar(312)), N', ') WITHIN GROUP (ORDER BY a.Name) AS En,
        STRING_AGG(CAST(ISNULL(a.NameAr, a.Name) + N': ' + ISNULL(v.ValueAr, v.Value) AS nvarchar(312)), N'، ')
            WITHIN GROUP (ORDER BY a.Name) AS Ar
    FROM ProductVariantAttributeValues v JOIN ProductAttributes a ON a.Id = v.AttributeId WHERE v.VariantId = l.VariantId
) d
ORDER BY l.K, l.Line;

INSERT OrderStatusHistory (Id, OrderId, OldStatus, NewStatus, ChangedByUserId, Note, CreatedAt)
SELECT NEWID(), i.OrderId, s.OldStatus, s.Status, IIF(s.ByCustomer = 1, c.UserId, @Staff), s.Note, TODATETIMEOFFSET(s.At, 0)
FROM #Steps s JOIN #Ids i ON i.K = s.K JOIN #Chosen c ON c.K = s.K
ORDER BY s.At, s.K, s.Step;

INSERT CouponUsages (Id, CouponId, UserId, OrderId, DiscountAmount, UsedAt)
SELECT NEWID(), k.Id, c.UserId, i.OrderId, p.Discount, TODATETIMEOFFSET(c.Placed, 0)
FROM #Prices p JOIN #Chosen c ON c.K = p.K JOIN #Ids i ON i.K = p.K JOIN Coupons k ON k.Code = p.Code
-- A cancelled order gives the coupon back.
WHERE c.Status <> 'Cancelled'
ORDER BY c.K;
UPDATE k SET UsedCount = k.UsedCount + u.Count
FROM Coupons k
JOIN (SELECT n.CouponId, COUNT(*) AS Count FROM CouponUsages n JOIN #Ids i ON i.OrderId = n.OrderId GROUP BY n.CouponId) u
    ON u.CouponId = k.Id;

INSERT Payments (Id, OrderId, Reference, Provider, Amount, Currency, Status, CreatedAt, PaidAt, RefundedAmount)
SELECT NEWID(), i.OrderId, NEWID(), 'Cash', p.GrandTotal, 'EGP', 'Paid', TODATETIMEOFFSET(m.PaidAt, 0), TODATETIMEOFFSET(m.PaidAt, 0), 0
FROM #Cash m JOIN #Ids i ON i.K = m.K JOIN #Prices p ON p.K = m.K
WHERE m.PaidAt IS NOT NULL ORDER BY m.PaidAt;

/* ---------- Returns: one in sixteen orders, of one piece ---------- */

SELECT x.K, x.OrderItemId, x.VariantId, x.Quantity, x.Paid, x.Asked, x.Reason, x.RExtra,
    CASE WHEN DATEDIFF(hour, x.Asked, @Now) < 60 THEN 'Requested' WHEN DATEDIFF(hour, x.Asked, @Now) < 140 THEN 'Approved'
        WHEN x.RExtra < 0.15 THEN 'Rejected' WHEN x.RExtra < 0.2 THEN 'Cancelled' ELSE 'Received' END AS Status,
    DATEADD(hour, 40, x.Asked) AS AnsweredAt, DATEADD(hour, 130, x.Asked) AS ReceivedAt
INTO #Returns
FROM (
    SELECT c.K, t.Id AS OrderItemId, t.ProductVariantId AS VariantId, t.Quantity,
        CAST(ROUND((t.UnitPrice * t.Quantity - t.DiscountAmount) / t.Quantity, 2) AS decimal(18, 2)) AS Paid,
        DATEADD(minute, CAST((0.05 + 0.8 * c.RCoupon) * @ReturnDays * 1440 AS int), m.DeliveredAt) AS Asked,
        CHOOSE(c.K % 5 + 1, 'Damaged', 'WrongItem', 'NotAsDescribed', 'ChangedMind', 'ChangedMind') AS Reason,
        ABS(CHECKSUM(CAST(c.IdempotencyKey AS varchar(36))) % 100) / 100.0 AS RExtra,
        ROW_NUMBER() OVER (PARTITION BY c.K ORDER BY t.Position) AS Line
    FROM #Chosen c
    JOIN #Cash m ON m.K = c.K
    JOIN #Ids i ON i.K = c.K
    JOIN OrderItems t ON t.OrderId = i.OrderId
    WHERE c.K % 16 = 5
) x
WHERE x.Line = 1 AND x.Asked < @Now;

INSERT ReturnRequests (Id, OrderId, Status, Reason, Comment, Answer, CreatedAt, UpdatedAt)
SELECT NEWID(), i.OrderId, r.Status, r.Reason, CASE r.Reason WHEN 'Damaged' THEN N'وصل المنتج وبه عيب واضح.'
        WHEN 'WrongItem' THEN N'استلمت مقاسًا مختلفًا عما طلبته.' WHEN 'NotAsDescribed' THEN N'The color is different from the picture.' END,
    CASE r.Status WHEN 'Rejected' THEN N'المنتج مستخدم، ولا يمكننا استرجاعه.' WHEN 'Received' THEN N'شكرًا لك، أرسل المنتج إلينا من فضلك.'
        WHEN 'Approved' THEN N'شكرًا لك، أرسل المنتج إلينا من فضلك.' END,
    TODATETIMEOFFSET(r.Asked, 0),
    TODATETIMEOFFSET(CASE r.Status WHEN 'Requested' THEN NULL WHEN 'Received' THEN r.ReceivedAt ELSE r.AnsweredAt END, 0)
FROM #Returns r JOIN #Ids i ON i.K = r.K
ORDER BY r.Asked;
INSERT ReturnItems (Id, ReturnRequestId, OrderItemId, Quantity, RestockedQuantity)
SELECT NEWID(), q.Id, r.OrderItemId, 1, CASE WHEN r.Status <> 'Received' THEN NULL WHEN r.Reason = 'Damaged' THEN 0 ELSE 1 END
FROM #Returns r JOIN #Ids i ON i.K = r.K JOIN ReturnRequests q ON q.OrderId = i.OrderId;

INSERT Refunds (Id, PaymentId, ReturnRequestId, Reference, Amount, Reason, Status, CreatedByUserId, LastTriedAt, CreatedAt)
SELECT NEWID(), p.Id, q.Id, NEWID(), r.Paid, N'The items came back', 'Completed', @Staff, TODATETIMEOFFSET(t.At, 0), TODATETIMEOFFSET(t.At, 0)
FROM #Returns r
JOIN #Ids i ON i.K = r.K
JOIN ReturnRequests q ON q.OrderId = i.OrderId
JOIN Payments p ON p.OrderId = i.OrderId
CROSS APPLY (SELECT DATEADD(hour, 3, r.ReceivedAt) AS At) t
WHERE r.Status = 'Received' AND r.Paid > 0 AND t.At <= @Now AND p.PaidAt < TODATETIMEOFFSET(t.At, 0)
ORDER BY t.At;
UPDATE p SET RefundedAmount = f.Amount, UpdatedAt = f.CreatedAt
FROM Payments p JOIN Refunds f ON f.PaymentId = p.Id JOIN #Ids i ON i.OrderId = p.OrderId;

/* ---------- Stock: what every order did to it, and new stock every month for what was sold ---------- */

SELECT l.VariantId, s.At, NULLIF(i.OrderId, '00000000-0000-0000-0000-000000000000') AS OrderId, l.Quantity, 2 AS Priority,
    CASE s.Status WHEN 'Pending' THEN 'OrderReservation' WHEN 'Cancelled' THEN 'ReservationRelease'
        WHEN 'Shipped' THEN 'OrderDeduction' WHEN 'Returned' THEN 'ReturnRestock' END AS Type,
    CASE WHEN s.ByCustomer = 1 THEN c.UserId ELSE @Staff END AS UserId
INTO #Moves
FROM #Lines l
JOIN #Steps s ON s.K = l.K AND s.Status IN ('Pending', 'Cancelled', 'Shipped', 'Returned')
JOIN #Chosen c ON c.K = l.K
JOIN #Ids i ON i.K = l.K
UNION ALL
SELECT r.VariantId, r.ReceivedAt, i.OrderId, 1, 2, 'ReturnRestock', @Staff
FROM #Returns r JOIN #Ids i ON i.K = r.K WHERE r.Status = 'Received' AND r.Reason <> 'Damaged';

-- Before the month begins, or soon after the product is new.
INSERT #Moves (VariantId, At, OrderId, Quantity, Priority, Type, UserId)
SELECT x.VariantId, IIF(x.Arrived < DATEADD(minute, 30, x.Launched), DATEADD(minute, 30, x.Launched), x.Arrived), NULL,
    x.Quantity, 1, 'StockReceived', @Staff
FROM (
    SELECT l.VariantId, MIN(d.Launched) AS Launched, SUM(l.Quantity) AS Quantity,
        DATEADD(day, 30 * (DATEDIFF(day, @Start, c.Placed) / 30), @Start) AS Arrived
    FROM #Lines l JOIN #Chosen c ON c.K = l.K JOIN #Products d ON d.Id = l.ProductId
    WHERE c.Status NOT IN ('Cancelled', 'Returned')
    GROUP BY l.VariantId, DATEDIFF(day, @Start, c.Placed) / 30
) x;

SELECT m.*, stock.OnHandQuantity + SUM(CASE m.Type WHEN 'StockReceived' THEN m.Quantity WHEN 'ReturnRestock' THEN m.Quantity
        WHEN 'OrderDeduction' THEN -m.Quantity ELSE 0 END) OVER (PARTITION BY m.VariantId
        ORDER BY m.At, m.Priority, m.OrderId ROWS UNBOUNDED PRECEDING) AS OnHand,
    stock.ReservedQuantity + SUM(CASE m.Type WHEN 'OrderReservation' THEN m.Quantity WHEN 'OrderDeduction' THEN -m.Quantity
        WHEN 'ReservationRelease' THEN -m.Quantity ELSE 0 END) OVER (PARTITION BY m.VariantId
        ORDER BY m.At, m.Priority, m.OrderId ROWS UNBOUNDED PRECEDING) AS Reserved,
    ROW_NUMBER() OVER (PARTITION BY m.VariantId ORDER BY m.At DESC, m.Priority DESC, m.OrderId DESC) AS Latest
INTO #Ledger
FROM #Moves m JOIN Inventories stock ON stock.ProductVariantId = m.VariantId;

IF EXISTS (SELECT 1 FROM #Ledger WHERE Reserved < 0 OR Reserved > OnHand)
    THROW 50000, 'More was sold than there was. Start it again: every run is different.', 1;

INSERT InventoryTransactions (ProductVariantId, TransactionType, Quantity, OnHandAfter, ReservedAfter, ReferenceType,
    ReferenceId, CreatedByUserId, CreatedAt)
SELECT VariantId, Type, Quantity, OnHand, Reserved, IIF(OrderId IS NULL, NULL, 'Order'), OrderId, UserId, TODATETIMEOFFSET(At, 0)
FROM #Ledger ORDER BY At, Priority, OrderId, VariantId;
UPDATE i SET OnHandQuantity = l.OnHand, ReservedQuantity = l.Reserved, UpdatedAt = TODATETIMEOFFSET(l.At, 0)
FROM Inventories i JOIN #Ledger l ON l.VariantId = i.ProductVariantId AND l.Latest = 1;

/* ---------- What customers were told, wrote and like ---------- */

-- Without a time for the email, so none is sent.
INSERT Notifications (Id, UserId, OrderId, Type, CreatedAt, ReadAt, EmailDueAt, EmailAttempts)
SELECT NEWID(), c.UserId, i.OrderId, 'Order' + s.Status, TODATETIMEOFFSET(s.At, 0),
    IIF(s.At < DATEADD(day, -3, @Now), TODATETIMEOFFSET(DATEADD(hour, 2, s.At), 0), NULL), NULL, 0
FROM #Steps s JOIN #Chosen c ON c.K = s.K JOIN #Ids i ON i.K = s.K
WHERE s.Status <> 'Pending' AND s.At > DATEADD(day, -90, @Now)
ORDER BY s.At;

DECLARE @Comments TABLE (Id int, Rating int, En nvarchar(200), Ar nvarchar(200));
INSERT @Comments VALUES
    (0, 5, N'Great quality, and it arrived in two days.', N'جودة ممتازة، ووصل خلال يومين.'),
    (1, 5, N'Looks just like the photo. Good value.', N'مطابق للصورة تمامًا وسعره مناسب.'),
    (2, 5, N'I ordered a second one for my sister.', N'طلبت واحدًا آخر لأختي.'),
    (3, 5, NULL, NULL),
    (0, 4, N'Good, but the color is a little darker.', N'جيد، لكن اللون أغمق قليلًا.'),
    (1, 4, N'Nice, and the packaging was careful.', N'جميل، والتغليف كان جيدًا.'),
    (2, 4, NULL, NULL), (3, 4, N'Works well so far.', N'يعمل جيدًا حتى الآن.'),
    (0, 3, N'Fine for the price.', N'مقبول مقارنة بسعره.'), (1, 3, NULL, NULL),
    (2, 3, N'The delivery took longer than I thought.', N'التوصيل تأخر عما توقعت.'), (3, 3, N'It is okay.', N'لا بأس به.'),
    (0, 2, N'Not what I expected.', N'ليس كما توقعت.'), (1, 2, NULL, NULL),
    (2, 2, N'The material feels thin.', N'الخامة خفيفة.'), (3, 2, N'I expected more.', N'توقعت أفضل من ذلك.'),
    (0, 1, N'It arrived with a fault.', N'وصل وبه عيب.'), (1, 1, N'It stopped after a week.', N'تعطل بعد أسبوع.'),
    (2, 1, NULL, NULL), (3, 1, N'I returned it.', N'أعدته إلى المتجر.');

SELECT x.ProductId, x.UserId, x.Language, x.WrittenAt, x.RComment,
    CASE WHEN x.RRating < 52 THEN 5 WHEN x.RRating < 82 THEN 4 WHEN x.RRating < 92 THEN 3 WHEN x.RRating < 97 THEN 2 ELSE 1 END AS Rating
INTO #Reviews
FROM (
    SELECT l.ProductId, c.UserId, u.Language, DATEADD(minute, CAST((1 + 9 * c.RSize) * 1440 AS int), m.DeliveredAt) AS WrittenAt,
        ABS(CHECKSUM(CAST(c.IdempotencyKey AS varchar(36)), l.Line, 'a') % 100) AS RChosen,
        ABS(CHECKSUM(CAST(c.IdempotencyKey AS varchar(36)), l.Line, 'b') % 100) AS RRating,
        ABS(CHECKSUM(CAST(c.IdempotencyKey AS varchar(36)), l.Line, 'c') % 4) AS RComment,
        ROW_NUMBER() OVER (PARTITION BY c.UserId, l.ProductId ORDER BY c.K, l.Line) AS Copy
    FROM #Lines l JOIN #Chosen c ON c.K = l.K JOIN #Cash m ON m.K = c.K JOIN Users u ON u.Id = c.UserId
) x
WHERE x.Copy = 1 AND x.RChosen < 30 AND x.WrittenAt < @Now;

INSERT ProductReviews (Id, ProductId, UserId, Rating, Comment, Status, CreatedAt)
SELECT NEWID(), r.ProductId, r.UserId, r.Rating, IIF(r.Language = 'ar', t.Ar, t.En),
    -- The newest ones still wait for an employee.
    IIF(r.WrittenAt > DATEADD(hour, -30, @Now), 'Pending', 'Approved'), TODATETIMEOFFSET(r.WrittenAt, 0)
FROM #Reviews r JOIN @Comments t ON t.Rating = r.Rating AND t.Id = r.RComment
ORDER BY r.WrittenAt;

INSERT WishlistItems (UserId, ProductId, CreatedAt)
SELECT c.UserId, d.Id, TODATETIMEOFFSET(IIF(d.Launched > c.Joined, DATEADD(hour, 1, d.Launched), DATEADD(hour, 1, c.Joined)), 0)
FROM #Customers c JOIN #Products d ON (c.Position * 31 + d.Position * 17) % @ProductCount < 2
WHERE c.Position % 3 > 0 AND IIF(d.Launched > c.Joined, d.Launched, c.Joined) < DATEADD(hour, -1, @Now);

COMMIT;

SELECT (SELECT COUNT(*) FROM #Customers) AS Customers, (SELECT COUNT(*) FROM #Ids) AS Orders,
    (SELECT SUM(p.GrandTotal) FROM #Prices p JOIN #Cash m ON m.K = p.K WHERE m.PaidAt IS NOT NULL) AS Paid,
    (SELECT COUNT(*) FROM #Returns) AS Returns, (SELECT COUNT(*) FROM #Reviews) AS Reviews;

DROP TABLE #Products, #Pool, #Numbers, #Customers, #Days, #Random, #Placed, #Chosen, #Wanted, #Lines, #Prices, #Steps, #Cash,
    #Ids, #Returns, #Moves, #Ledger, #Reviews;
