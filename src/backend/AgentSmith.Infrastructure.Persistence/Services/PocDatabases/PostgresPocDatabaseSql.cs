namespace AgentSmith.Infrastructure.Persistence.Services.PocDatabases;

/// <summary>
/// 2026-12-07-77d3b: the statements of <see cref="PostgresPocDatabaseProvisioner"/>. Identifiers cannot be bound, so
/// the names come only from PocDatabaseNames ([a-z0-9_]) and the password only from letters and digits; {0} is the
/// schema, {1} the login, {2} the password, {3} the database, each already quoted.
/// </summary>
internal static class PostgresPocDatabaseSql
{
    internal const string Version = "SELECT version()";

    internal const string RoleExists = "SELECT count(*) FROM pg_roles WHERE rolname = @login";

    internal const string Database = "SELECT current_database()";

    internal const string CreateRole = "CREATE ROLE {1} LOGIN PASSWORD {2}";

    internal const string AlterRole = "ALTER ROLE {1} WITH LOGIN PASSWORD {2}";

    /// <summary>The admin joins the role, so it may hand the role a schema and later drop what the role owns.</summary>
    internal const string Ensure = """
        GRANT {1} TO CURRENT_USER;
        CREATE SCHEMA IF NOT EXISTS {0} AUTHORIZATION {1};
        ALTER SCHEMA {0} OWNER TO {1};
        ALTER ROLE {1} SET search_path = {0};
        REVOKE CREATE ON SCHEMA public FROM PUBLIC;
        REVOKE CONNECT, TEMPORARY ON DATABASE {3} FROM PUBLIC;
        GRANT CONNECT ON DATABASE {3} TO {1};
        """;

    internal const string DropOwned = "DROP OWNED BY {1}; DROP SCHEMA IF EXISTS {0} CASCADE; DROP ROLE IF EXISTS {1};";

    internal const string DropSchema = "DROP SCHEMA IF EXISTS {0} CASCADE;";
}
