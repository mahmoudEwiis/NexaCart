/*
  Gives every demo product between 3 and 15 reviews, in Arabic and English:
    sqlcmd -S ".\SQLEXPRESS" -E -C -d NexaCartDb -f 65001 -i scripts/demo-reviews.sql
  On a hosting, paste it into the query window of its database page.

  Run demo-products.mjs first, and demo-customers.sql or demo-year.sql for the people who write them. They don't need to
  have bought the product, unlike real customers, so this is only for a store that shows what it can do.
  All or nothing. Running it again only adds what is missing, such as for new products.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_WARNINGS ON;
SET ANSI_PADDING ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;

DECLARE @Now datetime2(0) = SYSUTCDATETIME();

BEGIN TRANSACTION;

SELECT Id, Language, CAST(SWITCHOFFSET(CreatedAt, 0) AS datetime2(0)) AS Joined, ROW_NUMBER() OVER (ORDER BY Id) AS Position
INTO #People
FROM Users
WHERE IsActive = 1 AND (Email LIKE N'%@shopper.example' OR Email LIKE N'%@customer.example');
DECLARE @PeopleCount int = (SELECT COUNT(*) FROM #People);
IF @PeopleCount < 100
    THROW 50000, 'There are no demo customers. Run scripts/demo-customers.sql first.', 1;

SELECT p.Id, CAST(SWITCHOFFSET(p.CreatedAt, 0) AS datetime2(0)) AS Launched,
    3 + number.Value % 13 - (SELECT COUNT(*) FROM ProductReviews r WHERE r.ProductId = p.Id) AS Missing,
    -- Some products are better than others.
    number.Value / 13 % 5 AS Quality
INTO #Products
FROM Products p
-- Looks random, but is the same each time for a product.
CROSS APPLY (SELECT CHECKSUM(p.Id) & 2147483647 AS Value) number
WHERE p.IsActive = 1 AND p.IsPublished = 1
  AND EXISTS (SELECT 1 FROM ProductVariants v WHERE v.ProductId = p.Id AND v.Sku LIKE 'DEMO-%');
IF NOT EXISTS (SELECT 1 FROM #Products)
    THROW 50000, 'There are no demo products. Run scripts/demo-products.mjs first.', 1;

-- Random numbers are stored before they are used, because each use of NEWID() would be another one. More people than
-- needed, as some of them already wrote about the product.
SELECT p.Id AS ProductId, p.Launched, p.Missing, p.Quality, n.N,
    1 + ABS(CHECKSUM(NEWID()) % @PeopleCount) AS Person, ABS(CHECKSUM(NEWID()) % 100) AS RRating,
    ABS(CHECKSUM(NEWID()) % 8) AS RComment, ABS(CHECKSUM(NEWID()) % 10000) / 10000.0 AS RTime
INTO #Wanted
FROM #Products p
JOIN (SELECT TOP (40) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS N FROM sys.all_objects) n ON n.N <= p.Missing * 2 + 5
WHERE p.Missing > 0;

DECLARE @Comments TABLE (Rating int, Id int, En nvarchar(200), Ar nvarchar(200), PRIMARY KEY (Rating, Id));
-- Those that are left out are only stars, without words.
INSERT @Comments VALUES
    (5, 0, N'Great quality, and it arrived in two days.', N'جودة ممتازة، ووصل خلال يومين.'),
    (5, 1, N'Looks just like the photo. Good value.', N'مطابق للصورة تمامًا وسعره مناسب.'),
    (5, 2, N'I ordered a second one for my sister.', N'طلبت واحدًا آخر لأختي.'),
    (5, 3, N'Better than I expected. Thank you!', N'أفضل مما توقعت، شكرًا لكم!'),
    (5, 4, N'I have used it every day for a month, and it is still like new.', N'أستخدمه يوميًا منذ شهر وما زال كالجديد.'),
    (5, 5, N'Everybody asks me where I bought it.', N'الجميع يسألني من أين اشتريته.'),
    (4, 0, N'Good, but the color is a little darker.', N'جيد، لكن اللون أغمق قليلًا.'),
    (4, 1, N'Nice, and the packaging was careful.', N'جميل، والتغليف كان جيدًا.'),
    (4, 2, N'Works well so far.', N'يعمل جيدًا حتى الآن.'),
    (4, 3, N'Good for the price. I would buy it again.', N'جيد مقارنة بسعره، وسأشتريه مرة أخرى.'),
    (4, 4, N'I like it. I only wish there were more colors.', N'أعجبني، وأتمنى توفر ألوان أكثر.'),
    (3, 0, N'Fine for the price.', N'مقبول مقارنة بسعره.'),
    (3, 1, N'The delivery took longer than I thought.', N'التوصيل تأخر عما توقعت.'),
    (3, 2, N'It is okay.', N'لا بأس به.'),
    (3, 3, N'Good, but it looks better in the photo.', N'جيد، لكنه يبدو أجمل في الصورة.'),
    (2, 0, N'Not what I expected.', N'ليس كما توقعت.'),
    (2, 1, N'I expected better quality.', N'توقعت جودة أفضل من ذلك.'),
    (1, 0, N'It arrived with a fault.', N'وصل وبه عيب.'),
    (1, 1, N'I returned it.', N'أعدته إلى المتجر.');

INSERT ProductReviews (Id, ProductId, UserId, Rating, Comment, Status, CreatedAt)
SELECT NEWID(), x.ProductId, x.UserId, x.Rating, IIF(x.Language = 'ar', c.Ar, c.En),
    -- The newest ones still wait for an employee.
    IIF(x.WrittenAt > DATEADD(hour, -3, @Now), 'Pending', 'Approved'), TODATETIMEOFFSET(x.WrittenAt, 0)
FROM (
    SELECT w.ProductId, u.Id AS UserId, u.Language, w.RComment, w.Missing, t.WrittenAt,
        CASE WHEN w.RRating < 30 + w.Quality * 10 THEN 5 WHEN w.RRating < 65 + w.Quality * 6 THEN 4
            WHEN w.RRating < 84 + w.Quality * 3 THEN 3 WHEN w.RRating < 94 + w.Quality THEN 2 ELSE 1 END AS Rating,
        ROW_NUMBER() OVER (PARTITION BY w.ProductId ORDER BY w.N) AS Place
    FROM (
        SELECT *, ROW_NUMBER() OVER (PARTITION BY ProductId, Person ORDER BY N) AS Copy FROM #Wanted
    ) w
    JOIN #People u ON u.Position = w.Person
    -- After both the product and the customer came.
    CROSS APPLY (SELECT IIF(u.Joined > w.Launched, u.Joined, w.Launched) AS Since) s
    CROSS APPLY (SELECT DATEADD(minute, CAST(w.RTime * DATEDIFF(minute, s.Since, @Now) AS int), s.Since) AS WrittenAt) t
    WHERE w.Copy = 1 AND s.Since < @Now
      AND NOT EXISTS (SELECT 1 FROM ProductReviews r WHERE r.ProductId = w.ProductId AND r.UserId = u.Id)
) x
LEFT JOIN @Comments c ON c.Rating = x.Rating AND c.Id = x.RComment
WHERE x.Place <= x.Missing
ORDER BY x.WrittenAt;
DECLARE @Added int = @@ROWCOUNT;

COMMIT;

SELECT @Added AS ReviewsAdded, (SELECT COUNT(*) FROM #Products) AS Products;
DROP TABLE #People, #Products, #Wanted;
