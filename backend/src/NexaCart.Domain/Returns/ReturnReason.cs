namespace NexaCart.Domain.Returns;

/// <summary>Why a customer returns something. The names are stored, so never rename one.</summary>
public enum ReturnReason
{
    Damaged,
    WrongItem,
    NotAsDescribed,
    ChangedMind,

    /// <summary>The customer has to explain it.</summary>
    Other
}
