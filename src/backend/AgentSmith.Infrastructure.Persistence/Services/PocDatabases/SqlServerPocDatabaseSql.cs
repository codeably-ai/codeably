namespace AgentSmith.Infrastructure.Persistence.Services.PocDatabases;

/// <summary>
/// 2026-12-07-77d3b: the T-SQL of <see cref="SqlServerPocDatabaseProvisioner"/>, each a batch over @schema, @login and
/// @password. A login-based user on SQL Server; a contained user on Azure SQL Database (engine edition 5) and in a
/// partially contained database, where a server login cannot be created from the database.
/// </summary>
internal static class SqlServerPocDatabaseSql
{
    internal const string Version = "SELECT @@VERSION";

    internal const string Ensure = """
        DECLARE @contained bit = CASE WHEN CAST(SERVERPROPERTY('EngineEdition') AS int) = 5
            OR (SELECT containment FROM sys.databases WHERE name = DB_NAME()) = 1 THEN 1 ELSE 0 END;
        DECLARE @s nvarchar(300) = QUOTENAME(@schema), @l nvarchar(300) = QUOTENAME(@login),
            @p nvarchar(300) = QUOTENAME(@password, ''''), @db nvarchar(300) = QUOTENAME(DB_NAME()), @sql nvarchar(max);
        IF SCHEMA_ID(@schema) IS NULL BEGIN SET @sql = N'CREATE SCHEMA ' + @s; EXEC sp_executesql @sql; END
        IF @contained = 0
        BEGIN
            IF SUSER_ID(@login) IS NULL SET @sql = N'CREATE LOGIN ' + @l + N' WITH PASSWORD = ' + @p + N', CHECK_POLICY = OFF, DEFAULT_DATABASE = ' + @db;
            ELSE SET @sql = N'ALTER LOGIN ' + @l + N' WITH PASSWORD = ' + @p;
            EXEC sp_executesql @sql;
            IF USER_ID(@login) IS NULL BEGIN SET @sql = N'CREATE USER ' + @l + N' FOR LOGIN ' + @l + N' WITH DEFAULT_SCHEMA = ' + @s; EXEC sp_executesql @sql; END
        END
        ELSE
        BEGIN
            IF USER_ID(@login) IS NULL SET @sql = N'CREATE USER ' + @l + N' WITH PASSWORD = ' + @p + N', DEFAULT_SCHEMA = ' + @s;
            ELSE SET @sql = N'ALTER USER ' + @l + N' WITH PASSWORD = ' + @p;
            EXEC sp_executesql @sql;
        END
        SET @sql = N'ALTER AUTHORIZATION ON SCHEMA::' + @s + N' TO ' + @l; EXEC sp_executesql @sql;
        SET @sql = N'GRANT CREATE TABLE, CREATE VIEW, CREATE PROCEDURE, CREATE FUNCTION TO ' + @l; EXEC sp_executesql @sql;
        """;

    internal const string Drop = """
        DECLARE @sql nvarchar(max);
        IF SCHEMA_ID(@schema) IS NOT NULL
        BEGIN
            SELECT @sql = STRING_AGG(CONVERT(nvarchar(max), N'ALTER TABLE ' + QUOTENAME(OBJECT_SCHEMA_NAME(fk.parent_object_id))
                + N'.' + QUOTENAME(OBJECT_NAME(fk.parent_object_id)) + N' DROP CONSTRAINT ' + QUOTENAME(fk.name)), N';')
                FROM sys.foreign_keys fk
                WHERE fk.schema_id = SCHEMA_ID(@schema) OR OBJECT_SCHEMA_NAME(fk.referenced_object_id) = @schema;
            IF @sql IS NOT NULL EXEC sp_executesql @sql;
            SELECT @sql = STRING_AGG(CONVERT(nvarchar(max), N'DROP ' + CASE o.type WHEN 'V' THEN N'VIEW' WHEN 'P' THEN N'PROCEDURE'
                WHEN 'U' THEN N'TABLE' WHEN 'SO' THEN N'SEQUENCE' ELSE N'FUNCTION' END + N' ' + QUOTENAME(@schema) + N'.' + QUOTENAME(o.name)), N';')
                WITHIN GROUP (ORDER BY CASE o.type WHEN 'V' THEN 0 WHEN 'P' THEN 1 WHEN 'U' THEN 3 WHEN 'SO' THEN 4 ELSE 2 END)
                FROM sys.objects o WHERE o.schema_id = SCHEMA_ID(@schema) AND o.type IN ('U', 'V', 'P', 'FN', 'IF', 'TF', 'SO');
            IF @sql IS NOT NULL EXEC sp_executesql @sql;
            SET @sql = N'DROP SCHEMA ' + QUOTENAME(@schema); EXEC sp_executesql @sql;
        END
        IF USER_ID(@login) IS NOT NULL BEGIN SET @sql = N'DROP USER ' + QUOTENAME(@login); EXEC sp_executesql @sql; END
        IF SUSER_ID(@login) IS NOT NULL AND CAST(SERVERPROPERTY('EngineEdition') AS int) <> 5
        BEGIN SET @sql = N'DROP LOGIN ' + QUOTENAME(@login); EXEC sp_executesql @sql; END
        """;
}
