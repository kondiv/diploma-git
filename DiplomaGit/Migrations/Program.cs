using DbUp;
using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);

var connectionString =
    builder.Configuration.GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine(
        "Connection string 'DefaultConnection' is not configured.");

    return 1;
}

Console.WriteLine("Starting database migrations...");
Console.WriteLine($"Connection: {MaskPassword(connectionString)}");

var upgrader = DeployChanges
    .To
    .PostgresqlDatabase(connectionString)
    .WithScriptsEmbeddedInAssembly(
        Assembly.GetExecutingAssembly(),
        script => script.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
    .LogToConsole()
    .Build();

if (!upgrader.TryConnect(out var connectionError))
{
    Console.Error.WriteLine("Could not connect to the database.");
    Console.Error.WriteLine(connectionError);

    return 1;
}

var scriptsToExecute = upgrader.GetScriptsToExecute();

if (scriptsToExecute.Count == 0)
{
    Console.WriteLine("Database is already up to date.");
    return 0;
}

Console.WriteLine(
    $"Found {scriptsToExecute.Count} migration(s) to execute:");

foreach (var script in scriptsToExecute)
{
    Console.WriteLine($"  - {script.Name}");
}

var result = upgrader.PerformUpgrade();

if (!result.Successful)
{
    Console.Error.WriteLine("Database migration failed.");
    Console.Error.WriteLine(result.Error);

    return 1;
}

Console.WriteLine("Database migration completed successfully.");

return 0;


static string MaskPassword(string connectionString)
{
    var builder = new Npgsql.NpgsqlConnectionStringBuilder(connectionString);

    if (!string.IsNullOrEmpty(builder.Password))
    {
        builder.Password = "***";
    }

    return builder.ConnectionString;
}