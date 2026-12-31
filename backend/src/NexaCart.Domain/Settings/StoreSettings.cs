namespace NexaCart.Domain.Settings;

/// <summary>The rules of the store that employees can change. There is exactly one record.</summary>
public sealed class StoreSettings
{
    public const int SingleId = 1;

    public int Id { get; init; } = SingleId;

    /// <summary>In percent. Prices already include the tax, so this only says how much of a price it is.</summary>
    public required decimal TaxRate { get; set; }

    /// <summary>Orders of at least this amount are delivered for free. Null when there is no such offer.</summary>
    public decimal? FreeShippingThreshold { get; set; }

    /// <summary>How long the stock of an order waits for its online payment.</summary>
    public required int PaymentWindowMinutes { get; set; }

    /// <summary>How long after the delivery a customer can ask to return something.</summary>
    public required int ReturnWindowDays { get; set; }
}
