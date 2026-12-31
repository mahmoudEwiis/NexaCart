namespace NexaCart.Application.Users;

/// <summary>
/// Everything an employee can be allowed to do. The keys are stored in the database and used by the web
/// application, so never rename one.
/// </summary>
public static class Permissions
{
    public const string DashboardRead = "dashboard.read";

    public const string ProductsRead = "products.read";
    public const string ProductsCreate = "products.create";
    public const string ProductsUpdate = "products.update";
    public const string ProductsDelete = "products.delete";
    public const string CategoriesManage = "categories.manage";
    public const string BrandsManage = "brands.manage";

    public const string InventoryRead = "inventory.read";
    public const string InventoryAdjust = "inventory.adjust";

    public const string OrdersRead = "orders.read";
    public const string OrdersUpdateStatus = "orders.update-status";
    public const string ReturnsManage = "returns.manage";
    public const string PaymentsRefund = "payments.refund";

    public const string CustomersRead = "customers.read";
    public const string CustomersManage = "customers.manage";
    public const string CouponsManage = "coupons.manage";
    public const string ReviewsManage = "reviews.manage";

    public const string SalesReportsRead = "reports.sales";
    public const string ProductReportsRead = "reports.products";
    public const string InventoryReportsRead = "reports.inventory";

    public const string UsersRead = "users.read";
    public const string UsersManage = "users.manage";
    public const string RolesManage = "roles.manage";
    public const string SettingsManage = "settings.manage";
    public const string AuditRead = "audit.read";

    public static IReadOnlyList<string> All { get; } =
    [
        DashboardRead,
        ProductsRead, ProductsCreate, ProductsUpdate, ProductsDelete, CategoriesManage, BrandsManage,
        InventoryRead, InventoryAdjust,
        OrdersRead, OrdersUpdateStatus, ReturnsManage, PaymentsRefund,
        CustomersRead, CustomersManage, CouponsManage, ReviewsManage,
        SalesReportsRead, ProductReportsRead, InventoryReportsRead,
        UsersRead, UsersManage, RolesManage, SettingsManage, AuditRead
    ];

    /// <summary>What a permission is useless without: nobody can change what they can't open.</summary>
    private static readonly Dictionary<string, string> _required = new()
    {
        [ProductsCreate] = ProductsRead,
        [ProductsUpdate] = ProductsRead,
        [ProductsDelete] = ProductsRead,
        [InventoryAdjust] = InventoryRead,
        [OrdersUpdateStatus] = OrdersRead,
        [PaymentsRefund] = OrdersRead,
        [CustomersManage] = CustomersRead,
        [UsersManage] = UsersRead
    };

    /// <summary>
    /// Adds what the chosen permissions need. All employees can read the dashboard, because it opens the admin area.
    /// </summary>
    public static IReadOnlyList<string> WithRequired(IEnumerable<string> permissions)
    {
        var chosen = permissions.ToHashSet();
        chosen.UnionWith(chosen.Where(_required.ContainsKey).Select(permission => _required[permission]).ToList());
        chosen.Add(DashboardRead);
        return [.. All.Where(chosen.Contains)];
    }
}
