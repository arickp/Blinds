CREATE OR ALTER PROCEDURE dbo.SalesQuoteAnalysis
    @StartDate date,
    @EndDate date,
    @Currency varchar(3),
    @Status nvarchar(30) = N'All'
AS
BEGIN
    SET NOCOUNT ON;
    IF @StartDate IS NULL OR @EndDate IS NULL OR @StartDate > @EndDate OR @EndDate >= '99991231'
        THROW 50001, 'Choose a valid inclusive UTC date range.', 1;
    IF @Currency IS NULL OR UPPER(@Currency) NOT IN ('USD','EUR','CAD')
        THROW 50002, 'Select one supported currency.', 1;

    -- One row per quote. No customer details, payment identifiers or PDF blobs.
    -- Keep pre-tax quote values distinct from payments including tax.
    WITH Amounts AS (
        SELECT LEFT(CONVERT(varchar(36), Id), 8) AS Reference,
            CAST(SWITCHOFFSET(CreatedAtUtc, '+00:00') AS date) AS QuoteDate,
            CAST(SWITCHOFFSET(PaidAtUtc, '+00:00') AS date) AS PaidDate,
            CAST(CreationDateEstimated AS int) AS Estimated,
            COALESCE(PaymentState, N'Unpaid') AS PaymentStatus,
            CAST(Subtotal / 100.0 AS decimal(19,2)) AS Quoted,
            CAST(TotalPaid / 100.0 AS decimal(19,2)) AS Collected,
            CAST(Refunded / 100.0 AS decimal(19,2)) AS Refunds,
            CASE WHEN TotalPaid > 0 THEN 1 ELSE 0 END AS Converted
        FROM dbo.QuoteDocuments
        WHERE CreatedAtUtc >= TODATETIMEOFFSET(CAST(@StartDate AS datetime2), '+00:00')
          AND CreatedAtUtc < TODATETIMEOFFSET(CAST(DATEADD(day, 1, @EndDate) AS datetime2), '+00:00')
          AND Currency = LOWER(@Currency)
    )
    SELECT *, Collected - Refunds AS Net,
        CASE WHEN Converted = 1 THEN Quoted END AS OrderValue
    FROM Amounts
    WHERE @Status = N'All' OR PaymentStatus = @Status
    ORDER BY QuoteDate DESC, Reference;
END;
