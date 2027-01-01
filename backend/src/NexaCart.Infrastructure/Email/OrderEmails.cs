using Microsoft.Extensions.Options;
using NexaCart.Application.Users;
using NexaCart.Domain.Notifications;

namespace NexaCart.Infrastructure.Email;

/// <summary>What an email about an order needs to know.</summary>
internal sealed record OrderEmail(
    NotificationType Type,
    string To,
    string Language,
    Guid OrderId,
    string OrderNumber,
    string? CarrierName,
    string? TrackingNumber);

/// <summary>
/// Writes the emails about orders, in the user's language. They have nothing private, such as the products or the
/// address, because the email of a new account can be wrong.
/// </summary>
internal sealed class OrderEmails(IOptions<EmailOptions> options)
{
    private const string EnglishButton = "View the order";
    private const string ArabicButton = "عرض الطلب";

    public EmailMessage Create(OrderEmail email)
    {
        var isArabic = email.Language == Languages.Arabic;
        var (subject, body) = isArabic
            ? InArabic(email.Type, email.OrderNumber)
            : InEnglish(email.Type, email.OrderNumber);
        List<string> paragraphs = [body];
        if (email is { Type: NotificationType.OrderShipped, CarrierName: { } carrier })
        {
            paragraphs.Add(isArabic ? $"شركة الشحن: {carrier}" : $"Carrier: {carrier}");
            if (email.TrackingNumber is { } number)
            {
                paragraphs.Add(isArabic ? $"رقم التتبع: {number}" : $"Tracking number: {number}");
            }
        }

        return EmailTemplate.Create(
            $"order-{email.Type}",
            email.To,
            email.Language,
            new EmailContent(subject, paragraphs, isArabic ? ArabicButton : EnglishButton),
            $"{options.Value.WebBaseUrl.TrimEnd('/')}/account/orders/{email.OrderId}");
    }

    private static (string Subject, string Body) InEnglish(NotificationType type, string number) => type switch
    {
        NotificationType.OrderConfirmed => (
            $"Your order {number} is confirmed", "Thank you for your order. We start preparing it soon."),
        NotificationType.OrderProcessing => (
            $"We are preparing your order {number}", "We tell you when it is on its way."),
        NotificationType.OrderShipped => (
            $"Your order {number} is on its way", "The carrier has your order and brings it to your address."),
        NotificationType.OrderDelivered => (
            $"Your order {number} was delivered",
            "We hope you like it. You can rate the products on the page of the order."),
        NotificationType.OrderCancelled => (
            $"Your order {number} was cancelled", "If you already paid for it, you get your money back."),
        NotificationType.OrderNotPaid => (
            $"Your order {number} was cancelled",
            "We didn't get the payment in time. If you still want the products, you can order them again."),
        NotificationType.OrderReturned => (
            $"Your order {number} came back to us",
            "The carrier couldn't hand it over. If you already paid for it, you get your money back."),
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "There is no email for it.")
    };

    private static (string Subject, string Body) InArabic(NotificationType type, string number) => type switch
    {
        NotificationType.OrderConfirmed => (
            $"تم تأكيد طلبك {number}", "شكرًا لطلبك. سنبدأ في تجهيزه قريبًا."),
        NotificationType.OrderProcessing => (
            $"نجهّز طلبك {number}", "سنخبرك عندما يكون في الطريق إليك."),
        NotificationType.OrderShipped => (
            $"طلبك {number} في الطريق", "استلمت شركة الشحن طلبك وستوصله إلى عنوانك."),
        NotificationType.OrderDelivered => (
            $"تم تسليم طلبك {number}", "نتمنى أن ينال إعجابك. يمكنك تقييم المنتجات من صفحة الطلب."),
        NotificationType.OrderCancelled => (
            $"تم إلغاء طلبك {number}", "إذا كنت قد دفعت ثمنه، فسنعيد إليك المبلغ."),
        NotificationType.OrderNotPaid => (
            $"تم إلغاء طلبك {number}",
            "لم يصلنا الدفع في الوقت المحدد. إذا كنت ما زلت تريد المنتجات، فيمكنك طلبها مرة أخرى."),
        NotificationType.OrderReturned => (
            $"عاد طلبك {number} إلينا", "لم تتمكن شركة الشحن من تسليمه. إذا كنت قد دفعت ثمنه، فسنعيد إليك المبلغ."),
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "There is no email for it.")
    };
}
