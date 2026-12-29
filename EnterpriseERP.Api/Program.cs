
using EnterpriseERP.Api.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString =
    builder.Configuration.GetConnectionString("Neon");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Neon PostgreSQL connection string is missing."
    );
}

builder.Services.AddDbContext<AppDbContext>(options =>
{
    options.UseNpgsql(connectionString);
});

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    application = "EnterpriseERP",
    version = "1.0.0",
    status = "Running"
}));

app.MapGet("/api/health/database", async (
    AppDbContext db,
    ILogger<Program> logger) =>
{
    try
    {
        var result = await db.Database
            .SqlQuery<int>($"SELECT 1 AS \"Value\"")
            .SingleAsync();

        return Results.Ok(new
        {
            status = "Connected",
            database = "Neon PostgreSQL",
            test = result
        });
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Neon PostgreSQL connection failed.");

        return Results.Problem(
            title: "Database connection failed",
            statusCode: 503
        );
    }
});

app.Run();
