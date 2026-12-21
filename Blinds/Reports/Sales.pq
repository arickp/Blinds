let
    Source = Sql.Database("YOUR_SERVER", "YOUR_DATABASE"),
    FirstDay = #date(2020, 1, 1),
    LastDay = Date.From(DateTimeZone.RemoveZone(DateTimeZone.FixedUtcNow())),
    Sales = Value.NativeQuery(Source,
        "EXEC dbo.SalesQuoteAnalysis @StartDate=@first, @EndDate=@last, @Currency=@code, @Status=N'All'",
        [first=FirstDay, last=LastDay, code="USD"]),
    Dates = Table.TransformColumnTypes(Sales, {{"QuoteDate", type date}, {"PaidDate", type date}})
in
    Dates
