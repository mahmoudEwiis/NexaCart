namespace NexaCart.Application.Auditing;

/// <summary>The names of the audited actions. They are stored, so never rename one.</summary>
public static class AuditActions
{
    public const string BrandDeleted = "brand.deleted";
    public const string CategoryDeleted = "category.deleted";
    public const string CouponChanged = "coupon.changed";
    public const string CouponCreated = "coupon.created";
    public const string CouponDeleted = "coupon.deleted";
    public const string CustomerActivated = "customer.activated";
    public const string CustomerDeactivated = "customer.deactivated";
    public const string EmployeeActivated = "employee.activated";
    public const string EmployeeCreated = "employee.created";
    public const string EmployeeDeactivated = "employee.deactivated";
    public const string EmployeeRolesChanged = "employee.roles-changed";
    public const string OrderCashCollected = "order.cash-collected";
    public const string OrderShipmentChanged = "order.shipment-changed";
    public const string PasswordChanged = "password.changed";
    public const string PaymentRefunded = "payment.refunded";
    public const string PasswordReset = "password.reset";
    public const string ProductDeleted = "product.deleted";
    public const string ReportExported = "report.exported";
    public const string ReturnApproved = "return.approved";
    public const string ReturnReceived = "return.received";
    public const string ReturnRejected = "return.rejected";
    public const string ReviewApproved = "review.approved";
    public const string ReviewRejected = "review.rejected";
    public const string RoleChanged = "role.changed";
    public const string RoleCreated = "role.created";
    public const string RoleDeleted = "role.deleted";
    public const string SettingsChanged = "settings.changed";
    public const string ShippingRatesChanged = "shipping-rates.changed";
}
