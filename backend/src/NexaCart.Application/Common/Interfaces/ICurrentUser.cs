namespace NexaCart.Application.Common.Interfaces;

public interface ICurrentUser
{
    /// <summary>Id of the signed-in user. Throws when the request is anonymous.</summary>
    int Id { get; }

    /// <summary>Id of the signed-in user, or null when the request is anonymous or there is no request.</summary>
    int? OptionalId { get; }

    /// <summary>The session that the access token belongs to.</summary>
    Guid SessionId { get; }
}
