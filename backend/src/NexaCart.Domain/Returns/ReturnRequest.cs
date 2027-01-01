using NexaCart.Domain.Common;

namespace NexaCart.Domain.Returns;

/// <summary>
/// A customer wants to give back something that was delivered. The order itself stays delivered. An order has at most
/// one that is open.
/// </summary>
public sealed class ReturnRequest : IAuditable
{
    private readonly List<ReturnItem> _items = [];

    private ReturnRequest()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private init; }
    public ReturnStatus Status { get; private set; }
    public ReturnReason Reason { get; private init; }

    /// <summary>What the customer wrote.</summary>
    public string? Comment { get; private init; }

    /// <summary>What the store answered. The customer reads it.</summary>
    public string? Answer { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    /// <summary>Changes with every save, so two people can't change it at the same moment.</summary>
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyList<ReturnItem> Items => _items;

    public static ReturnRequest Open(
        Guid orderId, ReturnReason reason, string? comment, IReadOnlyCollection<ReturnItem> items)
    {
        ArgumentOutOfRangeException.ThrowIfZero(items.Count, nameof(items));
        var request = new ReturnRequest
        {
            OrderId = orderId,
            Status = ReturnStatus.Requested,
            Reason = reason,
            Comment = comment
        };
        request._items.AddRange(items);
        return request;
    }

    public void Approve(string? answer) => Move(ReturnStatus.Approved, answer, ReturnStatus.Requested);

    /// <summary>Also possible after the approval, when the items never came or are not what was agreed.</summary>
    public void Reject(string answer) =>
        Move(ReturnStatus.Rejected, answer, ReturnStatus.Requested, ReturnStatus.Approved);

    /// <summary>The customer changed their mind before the items arrived.</summary>
    public void Cancel() => Move(ReturnStatus.Cancelled, Answer, ReturnStatus.Requested, ReturnStatus.Approved);

    /// <param name="restocked">How many pieces of each item can be sold again, by its id. Zero for the others.</param>
    public void Receive(IReadOnlyDictionary<Guid, int> restocked)
    {
        Move(ReturnStatus.Received, Answer, ReturnStatus.Approved);
        foreach (var item in _items)
        {
            var quantity = restocked.GetValueOrDefault(item.Id);
            if (quantity < 0 || quantity > item.Quantity)
            {
                throw new BusinessRuleException(
                    "restock_too_high", "More pieces can't be sold again than the customer returned");
            }

            item.RestockedQuantity = quantity;
        }
    }

    private void Move(ReturnStatus status, string? answer, params ReadOnlySpan<ReturnStatus> from)
    {
        if (!from.Contains(Status))
        {
            throw new InvalidStateException(
                "return_status_not_allowed", $"The return is {Status} and can't become {status}");
        }

        Status = status;
        Answer = answer;
    }
}
