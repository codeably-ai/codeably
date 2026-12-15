using System.Data;
using System.Data.Common;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-15-1de8e: one set's files read with their bytes STREAMED (CommandBehavior.SequentialAccess and GetStream), in
/// one query. Microsoft.Data.SqlClient reads a large varbinary(max) handed back whole by an async read in time that grows
/// with the square of its packets: a 32 MB PoC upload took 30 s on a local SQL Server and 172 s in the intake of a remote
/// one, against 0.16 s streamed. The table and column names come from the EF model and are quoted by the provider, so the
/// same text runs on SQL Server, PostgreSQL and SQLite.
/// </summary>
internal static class ReferenceFileStream
{
    public static async Task<IReadOnlyList<(string Path, byte[] Content)>> SetAsync(
        DbSet<ReferenceFile> files, string sessionId, string setId, CancellationToken ct)
    {
        var db = files.GetService<ICurrentDbContext>().Context;
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var command = Command(db, sessionId, setId);
            await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, ct);
            var read = new List<(string, byte[])>();
            while (await reader.ReadAsync(ct))
            {
                var path = reader.GetString(0); // sequential: the path before the bytes
                using var buffer = new MemoryStream();
                await using (var stream = reader.GetStream(1)) await stream.CopyToAsync(buffer, ct);
                read.Add((path, buffer.ToArray()));
            }
            return read;
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private static DbCommand Command(DbContext db, string sessionId, string setId)
    {
        var entity = db.Model.FindEntityType(typeof(ReferenceFile))!;
        var table = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
        var sql = db.GetService<ISqlGenerationHelper>();
        string Column(string property) => sql.DelimitIdentifier(entity.FindProperty(property)!.GetColumnName(table)!);
        var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        if (db.Database.GetCommandTimeout() is { } timeout) command.CommandTimeout = timeout;
        command.CommandText = $"SELECT {Column(nameof(ReferenceFile.RelativePath))}, {Column(nameof(ReferenceFile.Content))} "
            + $"FROM {sql.DelimitIdentifier(table.Name, table.Schema)} WHERE {Column(nameof(ReferenceFile.SessionId))} = @session "
            + $"AND {Column(nameof(ReferenceFile.SetId))} = @set AND {Column(nameof(ReferenceFile.Kind))} = @kind "
            + $"ORDER BY {Column(nameof(ReferenceFile.RelativePath))}";
        Add(command, "@session", sessionId);
        Add(command, "@set", setId);
        Add(command, "@kind", ReferenceFileKind.Site);
        return command;
    }

    private static void Add(DbCommand command, string name, string value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
