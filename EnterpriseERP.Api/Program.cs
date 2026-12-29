using EnterpriseERP.Api.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var configuredConnectionString =
    builder.Configuration.GetConnectionString("Neon")
    ?? builder.Configuration["NEON_DATABASE_URL"];

if (string.IsNullOrWhiteSpace(configuredConnectionString))
{
    throw new InvalidOperationException(
        "Database configuration is missing. Set ConnectionStrings:Neon or NEON_DATABASE_URL.");
}

// Accept either an ADO.NET connection string or the postgresql:// URL copied
// from Neon. Never log this value; it contains credentials.
var connectionString = NormalizePostgresConnectionString(configuredConnectionString);

builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));

// Reuse DbContext instances and Npgsql's built-in connection pool.
// No connection is opened during startup and no schema is modified.
builder.Services.AddDbContextPool<AppDbContext>((services, options) =>
{
    options.UseNpgsql(
        services.GetRequiredService<NpgsqlDataSource>(),
        npgsql => npgsql.EnableRetryOnFailure(
            maxRetryCount: 3,
            maxRetryDelay: TimeSpan.FromSeconds(5),
            errorCodesToAdd: null));
}, poolSize: 128);

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/", () => Results.Ok(new
{
    application = "EnterpriseERP",
    status = "Running"
})).WithName("GetApiStatus");

app.MapGet("/health/live", () => Results.Ok(new
{
    status = "Healthy"
})).WithName("Liveness");

app.MapGet("/health/ready", async (
    NpgsqlDataSource dataSource,
    ILogger<Program> logger,
    CancellationToken cancellationToken) =>
{
    try
    {
        await using var connection =
            await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1";
        command.CommandTimeout = 5;

        var result = await command.ExecuteScalarAsync(cancellationToken);

        if (result is not int value || value != 1)
        {
            throw new InvalidOperationException("Unexpected database health-check result.");
        }

        return Results.Ok(new
        {
            status = "Ready",
            database = "Neon PostgreSQL"
        });
    }
    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
    {
        throw;
    }
    catch (Exception exception)
    {
        logger.LogError(exception, "Neon PostgreSQL readiness check failed.");

        return Results.Problem(
            title: "Database unavailable",
            detail: "The API cannot reach its configured PostgreSQL database.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}).WithName("Readiness");

app.Run();

static string NormalizePostgresConnectionString(string value)
{
    if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
        (uri.Scheme != "postgres" && uri.Scheme != "postgresql"))
    {
        var builder = new NpgsqlConnectionStringBuilder(value);
        builder.Pooling = true;
        builder.MinPoolSize = 0;
        builder.MaxPoolSize = builder.MaxPoolSize is > 0 and <= 30
            ? builder.MaxPoolSize
            : 20;
        builder.Timeout = 15;
        builder.CommandTimeout = 30;
        builder.KeepAlive = 30;
        builder.SslMode = SslMode.Require;
        return builder.ConnectionString;
    }

    var userInfo = uri.UserInfo.Split(':', 2);
    if (userInfo.Length != 2)
    {
        throw new InvalidOperationException("The PostgreSQL URL must include a username and password.");
    }

    var database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
    if (string.IsNullOrWhiteSpace(uri.Host) || string.IsNullOrWhiteSpace(database))
    {
        throw new InvalidOperationException("The PostgreSQL URL must include a host and database name.");
    }

    var uriBuilder = new NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.IsDefaultPort ? 5432 : uri.Port,
        Database = database,
        Username = Uri.UnescapeDataString(userInfo[0]),
        Password = Uri.UnescapeDataString(userInfo[1]),
        SslMode = SslMode.Require,
        Pooling = true,
        MinPoolSize = 0,
        MaxPoolSize = 20,
        Timeout = 15,
        CommandTimeout = 30,
        KeepAlive = 30
    };

    return uriBuilder.ConnectionString;
}
