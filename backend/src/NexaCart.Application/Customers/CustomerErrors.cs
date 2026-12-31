using NexaCart.Application.Common.Exceptions;
using NexaCart.Domain.Common;

namespace NexaCart.Application.Customers;

public static class CustomerErrors
{
    public static NotFoundException NotFound() => new("customer_not_found", "The customer was not found");

    public static BusinessRuleException IsEmployee() =>
        new("customer_is_employee", "The accounts of employees aren't managed with the customers");
}
