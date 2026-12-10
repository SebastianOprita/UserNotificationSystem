using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace UserNotificationSystem.Infrastructure.Sql;

internal sealed class SqlScriptStartupService : IHostedService
{
    private static readonly string[] StartupScripts =
    [
        "CreateTables.sql",
        "SetLatestRowversionProcessed.sql",
        "GetRowVersionThreshold.sql",
        "GetUserRowVersionBatches.sql",
        "GetUserRowVersionRangePage.sql"
    ];

    private static readonly Regex GoSeparator = new(
        @"^[ \t]*GO[ \t]*(?:--.*)?(?:\r?\n|$)",
        RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.Compiled);

    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<SqlScriptStartupService> _logger;

    public SqlScriptStartupService(
        IConfiguration configuration,
        IHostEnvironment environment,
        ILogger<SqlScriptStartupService> logger)
    {
        _configuration = configuration;
        _environment = environment;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var connectionString = _configuration.GetConnectionString("RecordsDb")
            ?? throw new InvalidOperationException(
                "The 'RecordsDb' connection string is not configured.");

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        foreach (var scriptName in StartupScripts)
            await ExecuteScriptAsync(connection, scriptName, cancellationToken);

        if (_environment.IsDevelopment())
            await ExecuteScriptAsync(connection, "SeedDevelopment.sql", cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task ExecuteScriptAsync(
        SqlConnection connection,
        string scriptName,
        CancellationToken cancellationToken)
    {
        var assembly = typeof(SqlScriptStartupService).Assembly;
        var resourceName = assembly.GetManifestResourceNames().SingleOrDefault(name =>
            name.EndsWith($".SqlScripts.{scriptName}", StringComparison.OrdinalIgnoreCase));

        if (resourceName is null)
            throw new InvalidOperationException(
                $"Embedded SQL script '{scriptName}' was not found.");

        await using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(
                $"Could not open embedded SQL script '{scriptName}'.");
        using var reader = new StreamReader(stream);
        var script = await reader.ReadToEndAsync(cancellationToken);

        foreach (var batch in GoSeparator.Split(script).Where(batch => !string.IsNullOrWhiteSpace(batch)))
        {
            await using var command = new SqlCommand(batch, connection)
            {
                CommandTimeout = 120
            };
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        _logger.LogInformation("Executed SQL startup script {ScriptName}", scriptName);
    }
}
