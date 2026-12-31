namespace NexaCart.Infrastructure.Persistence.Configurations;

/// <summary>The ids of the built-in roles. Other tables store them, so never change or reuse one.</summary>
internal static class RoleIds
{
    public const int SuperAdmin = 1;
    public const int StoreManager = 2;
    public const int ProductManager = 3;
    public const int OrderManager = 4;
    public const int InventoryManager = 5;
    public const int Customer = 6;

    /// <summary>Roles with a higher id were added by employees.</summary>
    public const int LastBuiltIn = Customer;
}
