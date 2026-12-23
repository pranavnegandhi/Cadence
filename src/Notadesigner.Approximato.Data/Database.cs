using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Notadesigner.Approximato.Data;

public static class Database
{
    /// <summary>
    /// Returns the configured connection string with environment variables such as %LocalAppData% expanded.
    /// </summary>
    public static string GetConnectionString(IConfiguration configuration) =>
        Environment.ExpandEnvironmentVariables(configuration.GetConnectionString("PrimaryStorage")
            ?? throw new InvalidOperationException("The PrimaryStorage connection string is missing from the configuration."));

    /// <summary>
    /// Creates the database if it does not exist, or brings an existing one up to date without losing its contents.
    /// </summary>
    public static void InitializeDatabase(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApproximatoDbContext>().Database;

        /// SQLite creates a missing file, but not the folder that contains it
        var path = new SqliteConnectionStringBuilder(database.GetConnectionString()).DataSource;
        var folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        database.Migrate();
    }
}
