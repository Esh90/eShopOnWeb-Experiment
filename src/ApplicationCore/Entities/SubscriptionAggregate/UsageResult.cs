namespace Microsoft.eShopWeb.ApplicationCore.Entities.SubscriptionAggregate;

/// <summary>
/// The outcome of recording metered usage (UC2): what was recorded plus the running
/// period-to-date balance read back from the provider. When the read-back fails the
/// usage still stands and <see cref="PeriodToDateTotalAvailable"/> is <c>false</c>.
/// </summary>
public class UsageResult
{
    public UsageResult(int subscriptionId, int recordedQuantity, string? memo, int? periodToDateTotal, bool periodToDateTotalAvailable)
    {
        SubscriptionId = subscriptionId;
        RecordedQuantity = recordedQuantity;
        Memo = memo;
        PeriodToDateTotal = periodToDateTotal;
        PeriodToDateTotalAvailable = periodToDateTotalAvailable;
    }

    public int SubscriptionId { get; }
    public int RecordedQuantity { get; }
    public string? Memo { get; }

    /// <summary>The running usage balance for the current period, if it could be read back.</summary>
    public int? PeriodToDateTotal { get; }

    /// <summary>False when the read-back of the running total failed (the usage still stands).</summary>
    public bool PeriodToDateTotalAvailable { get; }
}
