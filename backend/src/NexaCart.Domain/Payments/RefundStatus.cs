namespace NexaCart.Domain.Payments;

/// <summary>What became of a refund. The names are stored, so never rename one.</summary>
public enum RefundStatus
{
    /// <summary>On its way. The provider hasn't answered yet, so it is asked again.</summary>
    Pending,

    /// <summary>The customer has the money, or the provider sends it.</summary>
    Completed,

    /// <summary>The provider refused it, so nothing went back.</summary>
    Failed
}
