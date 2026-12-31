namespace NexaCart.Application.Auditing;

/// <summary>The names of the audited actions. They are stored, so never rename one.</summary>
public static class AuditActions
{
    public const string BrandDeleted = "brand.deleted";
    public const string CategoryDeleted = "category.deleted";
    public const string CouponChanged = "coupon.changed";
    public const string CouponCreated = "coupon.created";
    public const string EmployeeCreated = "employee.created";
    public const string OrderCashCollected = "order.cash-collected";
    public const string OrderShipmentChanged = "order.shipment-changed";
    public const string PasswordChanged = "password.changed";
    public const string PasswordReset = "password.reset";
    public const string ProductDeleted = "product.deleted";
    public const string SettingsChanged = "settings.changed";
    public const string ShippingRatesChanged = "shipping-rates.changed";
}
