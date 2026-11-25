/* Creates the database if it does not exist. Run against master.
   $(DbName) is a sqlcmd variable supplied by init-db.sh (default RoofingClaims). */
IF DB_ID(N'$(DbName)') IS NULL
BEGIN
    DECLARE @sql NVARCHAR(400) = N'CREATE DATABASE ' + QUOTENAME(N'$(DbName)');
    EXEC (@sql);
    PRINT 'Created database $(DbName)';
END
GO
