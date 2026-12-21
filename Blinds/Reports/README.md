# Sales and quote analysis

Apply the SalesQuoteAnalysis EF migration to the sandbox before starting the updated web app and Functions worker. The standalone migration script expects QuoteNotification to be installed. Back up the database first. Existing quotes receive an estimated creation date of December 15, 2026 at noon UTC. The worker records actual UTC creation times going forward. Historical payment dates remain blank if unknown.

Open Admin → Reports at /admin/reports. Choose an inclusive UTC quote creation date range, a currency and a payment status. The web app renders PDF and Excel locally from the same RDL used by SSRS.

For standalone SSRS, open SalesQuoteAnalysis.rdl in Report Builder. The default connection uses your Windows account and LocalDB. For a report server, change the data source to a SQL instance reachable by the server and grant its reporting identity EXECUTE on dbo.SalesQuoteAnalysis. Upload the RDL through the SSRS portal and verify the connection.

Each paid quote counts once even after a refund. Average order value uses pre-tax subtotals for those orders. Net collections subtract refunds from tax-inclusive payments. Quotes without a currency are excluded. The report groups payments by the original quote date, so it cannot serve as a daily cash reconciliation.

Verify in SQL after applying the migration.

```sql
SELECT CreationDateEstimated, COUNT(*) AS Quotes, MIN(CreatedAtUtc) AS Earliest
FROM dbo.QuoteDocuments GROUP BY CreationDateEstimated;

EXEC dbo.SalesQuoteAnalysis '20261215', '20261231', 'USD', 'All';
```
