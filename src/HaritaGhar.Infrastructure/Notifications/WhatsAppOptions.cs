namespace HaritaGhar.Infrastructure.Notifications;

// Meta WhatsApp Cloud API settings. OTPs must go through a pre-approved "authentication" template;
// free-form text messages are not allowed to start a conversation with a user.
public sealed class WhatsAppOptions
{
    public const string SectionName = "WhatsApp";

    public string ApiToken { get; set; } = string.Empty;

    public string PhoneNumberId { get; set; } = string.Empty;

    // Number that receives operational alerts such as new orders. Not used by OTP delivery.
    public string OwnerPhone { get; set; } = string.Empty;

    public string ApiBaseUrl { get; set; } = "https://graph.facebook.com";

    public string ApiVersion { get; set; } = "v23.0";

    public string OtpTemplateName { get; set; } = "haritaghar_otp";

    public string OtpTemplateLanguage { get; set; } = "en";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiToken) && !string.IsNullOrWhiteSpace(PhoneNumberId);
}
