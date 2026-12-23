using Microsoft.Extensions.Configuration;

namespace Notadesigner.Approximato.Data;

public static class Database
{
    public static string? GetConnectionString(IConfiguration configuration) => configuration.GetConnectionString("PrimaryStorage");

    public static void InitializeDatabase(this IServiceProvider services)
    {
    }
}
