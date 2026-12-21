# Published paginated report

BlindsSales runs in the reporting account’s private My workspace. The admin link uses PowerBI__Paginated=true and PowerBI__SalesReportId to open the report in a new tab. Sign in with the workspace owner account. The published RDL uses SQLAZURE with the BlindsDb Azure SQL connection and OAuth2. The database user has EXECUTE on dbo.SalesQuoteAnalysis. The firewall permits individual observed Power BI addresses, which can rotate.

For updates, copy SalesQuoteAnalysis.rdl, switch SQL to SQLAZURE, replace LocalDB with the Azure SQL hostname, remove IntegratedSecurity, and replace BlindsSales.rdl in My workspace. Check credentials and rendered totals after upload. Local edits do not sync automatically.

## Optional interactive report

Set PowerBI__Paginated=false for a separate interactive report and use its report ID.


1. Use a Blinds database with the SalesQuoteAnalysis migration applied. Grant the refresh identity EXECUTE on dbo.SalesQuoteAnalysis. Keep sandbox and production reports separate.
2. In Power BI Desktop create a blank query named Sales. Paste Sales.pq into Advanced Editor. Replace the server and database, adjust FirstDay and choose one currency (USD, CAD or EUR). Authenticate through the connector and review the native query. This imports data through today UTC on each refresh.
3. Add each measure separately.

```dax
Quotes = COUNTROWS(Sales)
Paid orders = SUM(Sales[Converted])
Conversion = DIVIDE([Paid orders], [Quotes])
Average order = AVERAGE(Sales[OrderValue])
Net collections = SUM(Sales[Net])
```

4. Use cards for the measures, a line chart for net collections by QuoteDate and slicers for QuoteDate and PaymentStatus. Format conversion as a percentage and monetary values in the selected currency. Label the currency and data environment. Compare totals with Admin Reports using the same dates and currency. Estimated = 1 indicates an approximate quote date.
5. Publish privately, configure refresh credentials and schedule, and grant report access only to intended viewers. Use a gateway if needed. Verify viewer licensing. Blinds admin access controls the page only. Power BI permissions control the report.
6. Copy the reportId GUID from the secure Website or portal embed URL into the Blinds environment setting PowerBI__SalesReportId. Restart the app. Visit /admin/reports/power-bi and test with an authorized account. Filters on the original report are independent.

