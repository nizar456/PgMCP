# PgMcp

A small [MCP](https://modelcontextprotocol.io) server, written in .NET, that lets an AI agent explore a PostgreSQL database and run read-only queries on it.

## How it works

The agent starts the server as a local process and talks to it over standard input/output (stdio). The model never connects to the database itself: it asks for a tool call, the server runs it, and the result goes back to the model.

```
You → Agent / model → PgMcp → PostgreSQL
```

## Tools

| Tool | Parameters | What it does |
|---|---|---|
| `ListTables` | none | Lists tables and views (up to 500) |
| `DescribeTable` | `table`, `schema` (default `public`) | Lists columns, types and nullability |
| `RunQuery` | `sql` | Runs one read-only query and returns up to 100 rows |

Your agent may show these names in a slightly different format.

## Requirements

- .NET SDK (10 recommended)
- A PostgreSQL database
- An agent that supports local (stdio) MCP servers
- Node.js, only for testing with MCP Inspector

## Setup

### 1. Create a read-only database user

Run this as the owner of the tables, replacing `mydb` and the password:

```sql
CREATE ROLE mcp_reader LOGIN PASSWORD 'change-me';
GRANT CONNECT ON DATABASE mydb TO mcp_reader;
GRANT USAGE ON SCHEMA public TO mcp_reader;
GRANT SELECT ON ALL TABLES IN SCHEMA public TO mcp_reader;
ALTER ROLE mcp_reader SET statement_timeout = '10s';
```

Tables created later need their own `GRANT`.

### 2. Set the connection string

Create a user environment variable named `PG_CONNECTION`:

```
Host=localhost;Port=5432;Database=mydb;Username=mcp_reader;Password=change-me
```

Never commit the real value to Git.

### 3. Build

From the project folder:

```bash
dotnet publish -c Release -o out
```

Add `bin/`, `obj/` and `out/` to `.gitignore`.

### 4. Test without an agent (optional)

```bash
npx @modelcontextprotocol/inspector dotnet out/PgMcp.dll
```

Add `PG_CONNECTION` in the Inspector page, connect, and try the tools.

### 5. Connect your agent

Register a stdio server with these values in your agent's MCP configuration:

| Setting | Value |
|---|---|
| Name | `mypg` |
| Command | `dotnet` |
| Arguments | `/full/path/to/PgMcp/out/PgMcp.dll` |
| Environment variable | `PG_CONNECTION` = your connection string |

Many agents use a JSON format like this:

```json
{
  "mcpServers": {
    "mypg": {
      "command": "dotnet",
      "args": ["/full/path/to/PgMcp/out/PgMcp.dll"],
      "env": {
        "PG_CONNECTION": "Host=localhost;Port=5432;Database=mydb;Username=mcp_reader;Password=change-me"
      }
    }
  }
}
```

The file location and key names differ between agents, so check your agent's documentation. Do not commit a file that contains a real password. Restart the agent after saving.

## Usage

Ask the agent in plain language:

- "Using mypg, list the tables."
- "What columns does the customers table have?"
- "Show the 10 newest customers from Casablanca."

## Switching databases

Change `PG_CONNECTION` wherever you set it (your agent's configuration or your environment variables), then restart the agent. The new database needs its own grants for the read-only user.

## Security

- The read-only database user is the main protection. Do not connect with an owner or superuser account.
- Each query runs in a read-only transaction with a 10-second timeout, and the transaction is never committed.
- Semicolons inside a query are rejected to block multiple statements. This also rejects a semicolon inside a text value.
- Query results are sent to the AI model. Avoid databases containing sensitive or real customer data.

## Troubleshooting

| Problem | What to check |
|---|---|
| `PG_CONNECTION is not set` | The variable exists, and the agent was restarted after you set it |
| `permission denied` | The `GRANT` statements for that schema and table |
| Tools don't appear | The DLL path and the syntax of the configuration file |
| Code changes have no effect | Quit the agent, publish again, reopen it |
