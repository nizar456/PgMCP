using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

var builder = Host.CreateApplicationBuilder(args);

// stdout is reserved for MCP messages, so log to stderr
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

var cs = Environment.GetEnvironmentVariable("PG_CONNECTION")
    ?? throw new InvalidOperationException("PG_CONNECTION is not set");
builder.Services.AddSingleton(NpgsqlDataSource.Create(cs));

builder.Services.AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

await builder.Build().RunAsync();