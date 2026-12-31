namespace NexaCart.Domain.Payments;

/// <summary>What became of a payment. The names are stored, so never rename one.</summary>
public enum PaymentStatus
{
    /// <summary>The customer hasn't paid yet, or the provider hasn't told us.</summary>
    Pending,

    /// <summary>The provider confirmed that the money arrived.</summary>
    Paid,

    /// <summary>It was refused, or its order was cancelled. If the money comes anyway, it becomes Paid.</summary>
    Failed
}
