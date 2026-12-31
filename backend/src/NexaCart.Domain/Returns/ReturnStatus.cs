namespace NexaCart.Domain.Returns;

/// <summary>Where a return is. The names are stored, so never rename one.</summary>
public enum ReturnStatus
{
    /// <summary>The customer asked, and waits for an answer.</summary>
    Requested,

    /// <summary>The customer can send the items.</summary>
    Approved,

    /// <summary>The store doesn't take them back.</summary>
    Rejected,

    /// <summary>The store has the items. Money can go back now.</summary>
    Received,

    /// <summary>The customer keeps them after all.</summary>
    Cancelled
}
