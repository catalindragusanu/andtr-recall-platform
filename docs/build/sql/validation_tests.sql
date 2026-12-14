-- ANDtr constraint validation. Every test runs inside a transaction that is ALWAYS rolled back, whether the
-- database rejected the change (expected) or wrongly accepted it. A test passes only if the expected SQL Server
-- error number is raised. Error numbers: 2601/2627 duplicate key, 547 constraint or foreign key, 515 NULL.
-- Run: sqlcmd -S "(localdb)\MSSQLLocalDB" -d AndtrRecall -E -C -W -I -i validation_tests.sql
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;   -- required by the filtered index test, so sqlcmd needs no -I switch

DECLARE @rid int = (SELECT TOP 1 ReviewId FROM Reviews ORDER BY ReviewId);
DECLARE @cid int = (SELECT TOP 1 CustomerId FROM Customers ORDER BY CustomerId);
DECLARE @pid int = (SELECT TOP 1 ProjectId FROM Projects ORDER BY ProjectId);
DECLARE @nid int = (SELECT TOP 1 NoticeId FROM ReviewNotices WHERE ReviewId = @rid);
DECLARE @uid nvarchar(450) = (SELECT TOP 1 Id FROM AspNetUsers);
DECLARE @key nvarchar(80) = (SELECT TOP 1 SourceKey FROM Notices);
DECLARE @cname nvarchar(200) = (SELECT TOP 1 Name FROM Customers WHERE CustomerId = @cid);

IF @rid IS NULL OR @cid IS NULL OR @pid IS NULL OR @nid IS NULL OR @uid IS NULL OR @key IS NULL
BEGIN
    PRINT 'PREREQUISITES MISSING: the database needs at least one customer, project, review with a notice, user and notice (run the application in Development first).';
    RETURN;
END;

DECLARE @n int, @msg nvarchar(200);

-- N1 duplicate SourceKey
BEGIN TRAN; SET @n = 0;
BEGIN TRY INSERT Notices(SourceKey,RecallNumber,ImportedAt) VALUES(@key,'X',SYSUTCDATETIME()); END TRY
BEGIN CATCH SET @n = ERROR_NUMBER(); SET @msg = LEFT(ERROR_MESSAGE(),80); END CATCH;
ROLLBACK;
PRINT 'N1 ' + CASE WHEN @n IN (2601,2627) THEN 'PASS' WHEN @n = 0 THEN 'FAIL (accepted)' ELSE 'FAIL (unexpected error ' + CAST(@n AS varchar(10)) + ')' END + ' duplicate SourceKey. ' + ISNULL(@msg,'');

-- N2 invalid review status
BEGIN TRAN; SET @n = 0; SET @msg = NULL;
BEGIN TRY UPDATE Reviews SET Status = 'Finished' WHERE ReviewId = @rid; END TRY
BEGIN CATCH SET @n = ERROR_NUMBER(); SET @msg = LEFT(ERROR_MESSAGE(),80); END CATCH;
ROLLBACK;
PRINT 'N2 ' + CASE WHEN @n = 547 THEN 'PASS' WHEN @n = 0 THEN 'FAIL (accepted)' ELSE 'FAIL (unexpected error ' + CAST(@n AS varchar(10)) + ')' END + ' invalid review status. ' + ISNULL(@msg,'');

-- N3 duplicate review-notice pair
BEGIN TRAN; SET @n = 0; SET @msg = NULL;
BEGIN TRY INSERT ReviewNotices(ReviewId,NoticeId,AddedAt,AddedByUserId) VALUES(@rid,@nid,SYSUTCDATETIME(),@uid); END TRY
BEGIN CATCH SET @n = ERROR_NUMBER(); SET @msg = LEFT(ERROR_MESSAGE(),80); END CATCH;
ROLLBACK;
PRINT 'N3 ' + CASE WHEN @n IN (2601,2627) THEN 'PASS' WHEN @n = 0 THEN 'FAIL (accepted)' ELSE 'FAIL (unexpected error ' + CAST(@n AS varchar(10)) + ')' END + ' duplicate review-notice pair. ' + ISNULL(@msg,'');

-- N4 project for an unknown customer (foreign key)
BEGIN TRAN; SET @n = 0; SET @msg = NULL;
BEGIN TRY INSERT Projects(CustomerId,Name,CreatedByUserId,CreatedAt) VALUES(-1,'Orphan',@uid,SYSUTCDATETIME()); END TRY
BEGIN CATCH SET @n = ERROR_NUMBER(); SET @msg = LEFT(ERROR_MESSAGE(),80); END CATCH;
ROLLBACK;
PRINT 'N4 ' + CASE WHEN @n = 547 THEN 'PASS' WHEN @n = 0 THEN 'FAIL (accepted)' ELSE 'FAIL (unexpected error ' + CAST(@n AS varchar(10)) + ')' END + ' project for unknown customer. ' + ISNULL(@msg,'');

-- N5 two ACTIVE shares for the same review and customer (filtered unique index; needs SET QUOTED_IDENTIFIER ON, i.e. sqlcmd -I)
BEGIN TRAN; SET @n = 0; SET @msg = NULL;
BEGIN TRY
    INSERT ReviewShares(ReviewId,CustomerId,GrantedByUserId,GrantedAt) VALUES(@rid,@cid,@uid,SYSUTCDATETIME());
    INSERT ReviewShares(ReviewId,CustomerId,GrantedByUserId,GrantedAt) VALUES(@rid,@cid,@uid,SYSUTCDATETIME());
END TRY
BEGIN CATCH SET @n = ERROR_NUMBER(); SET @msg = LEFT(ERROR_MESSAGE(),80); END CATCH;
ROLLBACK;
PRINT 'N5 ' + CASE WHEN @n IN (2601,2627) THEN 'PASS' WHEN @n = 0 THEN 'FAIL (accepted)' ELSE 'FAIL (unexpected error ' + CAST(@n AS varchar(10)) + ')' END + ' second active share. ' + ISNULL(@msg,'');

-- N5b a REVOKED share plus a new active one is allowed (history kept)
BEGIN TRAN; SET @n = 0; SET @msg = NULL;
BEGIN TRY
    INSERT ReviewShares(ReviewId,CustomerId,GrantedByUserId,GrantedAt,RevokedAt) VALUES(@rid,@cid,@uid,SYSUTCDATETIME(),SYSUTCDATETIME());
    INSERT ReviewShares(ReviewId,CustomerId,GrantedByUserId,GrantedAt) VALUES(@rid,@cid,@uid,SYSUTCDATETIME());
END TRY
BEGIN CATCH SET @n = ERROR_NUMBER(); SET @msg = LEFT(ERROR_MESSAGE(),80); END CATCH;
ROLLBACK;
PRINT 'N5b ' + CASE WHEN @n = 0 THEN 'PASS' ELSE 'FAIL (error ' + CAST(@n AS varchar(10)) + ')' END + ' revoked plus new active share is allowed. ' + ISNULL(@msg,'');

-- N6 duplicate customer name
BEGIN TRAN; SET @n = 0; SET @msg = NULL;
BEGIN TRY INSERT Customers(Name,CreatedAt) VALUES(@cname,SYSUTCDATETIME()); END TRY
BEGIN CATCH SET @n = ERROR_NUMBER(); SET @msg = LEFT(ERROR_MESSAGE(),80); END CATCH;
ROLLBACK;
PRINT 'N6 ' + CASE WHEN @n IN (2601,2627) THEN 'PASS' WHEN @n = 0 THEN 'FAIL (accepted)' ELSE 'FAIL (unexpected error ' + CAST(@n AS varchar(10)) + ')' END + ' duplicate customer name. ' + ISNULL(@msg,'');

-- N7 deleting a customer that still has projects and users (Restrict)
BEGIN TRAN; SET @n = 0; SET @msg = NULL;
BEGIN TRY DELETE FROM Customers WHERE CustomerId = @cid; END TRY
BEGIN CATCH SET @n = ERROR_NUMBER(); SET @msg = LEFT(ERROR_MESSAGE(),80); END CATCH;
ROLLBACK;
PRINT 'N7 ' + CASE WHEN @n = 547 THEN 'PASS' WHEN @n = 0 THEN 'FAIL (accepted)' ELSE 'FAIL (unexpected error ' + CAST(@n AS varchar(10)) + ')' END + ' delete customer in use (Restrict). ' + ISNULL(@msg,'');

-- N8 NULL recall number
BEGIN TRAN; SET @n = 0; SET @msg = NULL;
BEGIN TRY INSERT Notices(SourceKey,RecallNumber,ImportedAt) VALUES('X|1',NULL,SYSUTCDATETIME()); END TRY
BEGIN CATCH SET @n = ERROR_NUMBER(); SET @msg = LEFT(ERROR_MESSAGE(),80); END CATCH;
ROLLBACK;
PRINT 'N8 ' + CASE WHEN @n = 515 THEN 'PASS' WHEN @n = 0 THEN 'FAIL (accepted)' ELSE 'FAIL (unexpected error ' + CAST(@n AS varchar(10)) + ')' END + ' NULL recall number. ' + ISNULL(@msg,'');

-- P1 cascade: deleting a project removes its reviews and their notice links (original review ids are captured first)
DECLARE @ids TABLE (ReviewId int);
INSERT @ids SELECT ReviewId FROM Reviews WHERE ProjectId = @pid;
DECLARE @before int = (SELECT COUNT(*) FROM @ids) + (SELECT COUNT(*) FROM ReviewNotices WHERE ReviewId IN (SELECT ReviewId FROM @ids));
BEGIN TRAN;
DELETE FROM Projects WHERE ProjectId = @pid;
DECLARE @after int = (SELECT COUNT(*) FROM Reviews WHERE ReviewId IN (SELECT ReviewId FROM @ids)) + (SELECT COUNT(*) FROM ReviewNotices WHERE ReviewId IN (SELECT ReviewId FROM @ids));
ROLLBACK;
PRINT 'P1 ' + CASE WHEN @before > 0 AND @after = 0 THEN 'PASS' ELSE 'FAIL' END + ' project delete cascades to reviews and links (rows before=' + CAST(@before AS varchar(10)) + ', after=' + CAST(@after AS varchar(10)) + ')';

DECLARE @left int = (SELECT COUNT(*) FROM Notices);
PRINT 'Notices present after all tests (rollbacks worked): ' + CAST(@left AS varchar(10));
