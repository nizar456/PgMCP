using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using Npgsql;

[McpServerToolType]
public static class DbTools
{
    [McpServerTool, Description("Lists all tables and views with their schema.")]
    public static Task<string> ListTables(NpgsqlDataSource db) => Run(db,
        "select table_schema, table_name from information_schema.tables " +
        "where table_schema not in ('pg_catalog', 'information_schema') " +
        "order by 1, 2", 500);

    [McpServerTool, Description("Lists the columns and types of a table.")]
    public static Task<string> DescribeTable(NpgsqlDataSource db,
        string table, string schema = "public") => Run(db,
        "select column_name, data_type, is_nullable from information_schema.columns " +
        "where table_schema = @schema and table_name = @table " +
        "order by ordinal_position", 500,
        new NpgsqlParameter("schema", schema),
        new NpgsqlParameter("table", table));

    [McpServerTool, Description("Runs one read-only PostgreSQL SELECT query. Returns up to 100 rows.")]
    public static Task<string> RunQuery(NpgsqlDataSource db,
        [Description("A single SELECT statement without semicolons")] string sql)
    {
        if (sql.Trim().TrimEnd(';').Contains(';'))
            throw new McpException("Only one statement is allowed.");
        return Run(db, sql, 100);
    }

    private static async Task<string> Run(NpgsqlDataSource db, string sql,
        int maxRows, params NpgsqlParameter[] parameters)
    {
        try
        {
            await using var conn = await db.OpenConnectionAsync();
            await using var tx = await conn.BeginTransactionAsync();

            await using (var setup = new NpgsqlCommand(
                "set transaction read only; set local statement_timeout = '10s'", conn, tx))
                await setup.ExecuteNonQueryAsync();

            await using var cmd = new NpgsqlCommand(sql, conn, tx);
            cmd.Parameters.AddRange(parameters);
            cmd.AllResultTypesAreUnknown = true; // return every value as text

            await using var reader = await cmd.ExecuteReaderAsync();
            var columns = Enumerable.Range(0, reader.FieldCount)
                .Select(reader.GetName).ToArray();
            var rows = new List<string?[]>();
            var truncated = false;

            while (await reader.ReadAsync())
            {
                if (rows.Count == maxRows) { truncated = true; break; }
                rows.Add(Enumerable.Range(0, reader.FieldCount)
                    .Select(i => reader.IsDBNull(i) ? null : reader.GetString(i))
                    .ToArray());
            }

            return JsonSerializer.Serialize(new { columns, rows, truncated });
        }
        catch (PostgresException ex)
        {
            // send the database error to the model so it can fix its query
            throw new McpException(ex.MessageText);
        }
    }
}