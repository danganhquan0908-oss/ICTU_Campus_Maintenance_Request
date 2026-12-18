using CampusMaintenance.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CampusMaintenance.IntegrationTests.Infrastructure;

public sealed class CampusMaintenanceApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"cmr_test_{Guid.NewGuid():N}.db");
    private readonly string _attachmentsDir = Path.Combine(Path.GetTempPath(), $"cmr_att_{Guid.NewGuid():N}");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DatabaseProvider"] = "Sqlite",
                ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}",
                ["Seed:EnableDemoData"] = "true",
                ["Jwt:SecretKey"] = "CampusMaintenanceIntegrationTestSecretKey_Minimum32Bytes!",
                ["EmergencyGuardrail:Hotline"] = "0208-3846-999",
                ["Storage:AttachmentsPath"] = _attachmentsDir,
                ["Email:LogOnlyMode"] = "true"
            });
        });
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        try { if (File.Exists(_dbPath)) File.Delete(_dbPath); } catch { }
        try { if (Directory.Exists(_attachmentsDir)) Directory.Delete(_attachmentsDir, true); } catch { }
    }
}
