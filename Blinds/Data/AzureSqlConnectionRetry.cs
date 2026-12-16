using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Blinds.Data;

/// <summary>Allow a paused Azure SQL database time to resume. Retry only the connection,
/// never the admin action, a checkout transaction or a payment request.</summary>
public sealed class AzureSqlConnectionRetry : DbConnectionInterceptor
{
    private static readonly SqlRetryLogicBaseProvider Resume = SqlConfigurableRetryFactory.CreateFixedRetryProvider(
        new SqlRetryLogicOption
        {
            NumberOfTries = 4,
            DeltaTime = TimeSpan.FromSeconds(6),
            TransientErrors = new[] { 40613 }
        });

    public override DbConnection ConnectionCreated(ConnectionCreatedEventData eventData, DbConnection connection)
    {
        if (connection is SqlConnection sql &&
            sql.DataSource.Split(',')[0].EndsWith(".database.windows.net", StringComparison.OrdinalIgnoreCase))
            sql.RetryLogicProvider = Resume;
        return connection;
    }
}
