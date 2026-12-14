-- ANDtr query pack: read-only demonstration queries (SQL Server T-SQL).
-- Run: sqlcmd -S "(localdb)\MSSQLLocalDB" -d AndtrRecall -E -C -W -i query_pack.sql
SET NOCOUNT ON;
PRINT '== Q1 Recalls per class (GROUP BY, ORDER BY)';
SELECT RecallClass, COUNT(*) AS Notices FROM Notices GROUP BY RecallClass ORDER BY RecallClass;

PRINT '== Q2 Recall numbers shared by several product codes (HAVING)';
SELECT COUNT(*) AS RecallNumbersWithManyProductCodes FROM (SELECT RecallNumber FROM Notices GROUP BY RecallNumber HAVING COUNT(*) > 1) x;
SELECT TOP 3 RecallNumber, COUNT(*) AS ProductCodes FROM Notices GROUP BY RecallNumber HAVING COUNT(*) > 1 ORDER BY COUNT(*) DESC, RecallNumber;

PRINT '== Q3 Keyword + class + date range + stable sort + first page (WHERE, LIKE, BETWEEN, ORDER BY, OFFSET/FETCH)';
SELECT NoticeId, RecallNumber, RecallClass, CenterClassificationDate, LEFT(TradeName, 40) AS TradeName
FROM Notices
WHERE (TradeName LIKE '%cardioplegia%' OR ProductDescription LIKE '%cardioplegia%')
  AND RecallClass = '2'
  AND CenterClassificationDate BETWEEN '2014-01-01' AND '2015-12-31'
ORDER BY CenterClassificationDate DESC, NoticeId
OFFSET 0 ROWS FETCH NEXT 5 ROWS ONLY;

PRINT '== Q4 Companies with the most notices (aggregate, TOP)';
SELECT TOP 5 FirmName, COUNT(*) AS Notices FROM Notices GROUP BY FirmName ORDER BY COUNT(*) DESC, FirmName;

PRINT '== Q5 Notices per classification year (function YEAR, NULL handling)';
SELECT TOP 6 YEAR(CenterClassificationDate) AS [Year], COUNT(*) AS Notices FROM Notices
WHERE CenterClassificationDate IS NOT NULL GROUP BY YEAR(CenterClassificationDate) ORDER BY COUNT(*) DESC, YEAR(CenterClassificationDate);

PRINT '== Q6 Customer > project > review > notice (multi-table JOIN)';
SELECT c.Name AS Customer, p.Name AS Project, r.Name AS Review, r.Status, n.RecallNumber, n.RecallClass
FROM Customers c JOIN Projects p ON p.CustomerId = c.CustomerId JOIN Reviews r ON r.ProjectId = p.ProjectId
JOIN ReviewNotices rn ON rn.ReviewId = r.ReviewId JOIN Notices n ON n.NoticeId = rn.NoticeId
ORDER BY c.Name, p.Name, r.Name, n.RecallNumber;

PRINT '== Q7 Active shares per customer (LEFT JOIN, conditional count)';
SELECT c.Name, COUNT(s.ReviewShareId) AS ActiveShares
FROM Customers c LEFT JOIN ReviewShares s ON s.CustomerId = c.CustomerId AND s.RevokedAt IS NULL GROUP BY c.Name ORDER BY c.Name;

PRINT '== Q8 Reviews with no notices (anti-join)';
SELECT r.ReviewId, r.Name FROM Reviews r LEFT JOIN ReviewNotices rn ON rn.ReviewId = r.ReviewId WHERE rn.ReviewId IS NULL;

PRINT '== Q9 Firms with more Class I notices than the average firm (subquery)';
SELECT TOP 5 FirmName, COUNT(*) AS ClassI FROM Notices WHERE RecallClass = '1' GROUP BY FirmName
HAVING COUNT(*) > (SELECT AVG(cnt * 1.0) FROM (SELECT COUNT(*) AS cnt FROM Notices WHERE RecallClass = '1' GROUP BY FirmName) t)
ORDER BY COUNT(*) DESC, FirmName;

PRINT '== Q10 Comments with author role and visibility (customers may see only IsInternal = 0)';
SELECT r.Name AS Review, u.DisplayName, CASE WHEN u.CustomerId IS NULL THEN 'Employee' ELSE 'Customer' END AS Role, c.IsInternal, LEFT(c.Body, 30) AS Body
FROM Comments c JOIN Reviews r ON r.ReviewId = c.ReviewId JOIN AspNetUsers u ON u.Id = c.AuthorId ORDER BY c.CommentId;
