namespace NexaCart.Infrastructure.Persistence.Configurations;

/// <summary>The ids of the built-in roles. Other tables store them, so never change or reuse one.</summary>
internal static class RoleIds
{
    public static readonly Guid SuperAdmin = new("9ebd2254-330a-4feb-baa1-9d99e009aede");
    public static readonly Guid StoreManager = new("74b3a7e2-9841-40ed-8433-ca7c58bf9dbd");
    public static readonly Guid ProductManager = new("b1299118-c45d-4203-8a39-04f7acc20a19");
    public static readonly Guid OrderManager = new("10736577-3ca9-4621-bd47-3af45d2f277a");
    public static readonly Guid InventoryManager = new("8ec45784-2202-4079-a1b3-9623b9ffe340");
    public static readonly Guid Customer = new("5d96cf66-eedd-423e-8a72-fa8f5411eb49");

    /// <summary>In the order they are listed. Employees added the other roles.</summary>
    public static readonly List<Guid> BuiltIn =
        [SuperAdmin, StoreManager, ProductManager, OrderManager, InventoryManager, Customer];
}
