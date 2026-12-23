using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Notadesigner.Approximato.Data;
using Notadesigner.Approximato.Data.Models;

namespace Notadesigner.Approximato.Tests;

public sealed class DatabaseTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    private string DatabasePath => Path.Combine(_folder, "Cadence", "program.db");

    [Fact]
    public void IsCreatedOnAFreshInstallation()
    {
        using var provider = CreateProvider();

        provider.InitializeDatabase();

        Assert.True(File.Exists(DatabasePath));
        Assert.Equal(0, CountPomodoros(provider));
    }

    [Fact]
    public void KeepsItsHistoryWhenTheApplicationStartsAgain()
    {
        using (var provider = CreateProvider())
        {
            provider.InitializeDatabase();
            using var scope = provider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApproximatoDbContext>();
            dbContext.Add(new Pomodoro { StartedAt = DateTime.UtcNow });
            dbContext.SaveChanges();
        }

        using var restarted = CreateProvider();
        restarted.InitializeDatabase();

        Assert.Equal(1, CountPomodoros(restarted));
    }

    [Fact]
    public void IsKeptInTheUsersLocalApplicationData()
    {
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"))
            .Build();

        var connectionString = Database.GetConnectionString(configuration);

        var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Cadence", "program.db");
        Assert.Equal(expected, new SqliteConnectionStringBuilder(connectionString).DataSource, ignoreCase: true);
    }

    [Fact]
    public void IsNotShippedWithTheApplication()
    {
        Assert.False(File.Exists(Path.Combine(AppContext.BaseDirectory, "program.db")));
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private ServiceProvider CreateProvider() => new ServiceCollection()
        .AddDbContext<ApproximatoDbContext>(options => options.UseSqlite($"Data Source={DatabasePath};Pooling=False"))
        .BuildServiceProvider();

    private static int CountPomodoros(IServiceProvider provider)
    {
        using var scope = provider.CreateScope();

        return scope.ServiceProvider.GetRequiredService<ApproximatoDbContext>().Pomodoros.Count();
    }
}
