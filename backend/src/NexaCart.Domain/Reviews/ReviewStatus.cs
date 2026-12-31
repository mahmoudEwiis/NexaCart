namespace NexaCart.Domain.Reviews;

/// <summary>Whether everybody can read a review. The names are stored, so never rename one.</summary>
public enum ReviewStatus
{
    /// <summary>New or changed. Waits for an employee.</summary>
    Pending,

    /// <summary>In the store, and a part of the product's rating.</summary>
    Approved,

    /// <summary>Not in the store, or taken out of it again.</summary>
    Rejected
}
