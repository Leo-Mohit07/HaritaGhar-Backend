using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Partners;

// One uploaded KYC document. The file itself is encrypted in IKycFileStore under this document's id and can
// never be replaced, so what an admin approved is what stays on record.
public sealed class PartnerDocument : Entity
{
    public const int MaxFileBytes = 5 * 1024 * 1024;
    public const int ContentTypeMaxLength = 50;
    public const int RejectionReasonMaxLength = 500;

    internal PartnerDocument(Guid partnerId, DocumentType documentType, string contentType, int sizeBytes, DateTime nowUtc)
        : base(Guid.CreateVersion7())
    {
        PartnerId = partnerId;
        DocumentType = documentType;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        Status = DocumentStatus.Pending;
        SubmittedAtUtc = nowUtc;
    }

    private PartnerDocument()
    {
    }

    public Guid PartnerId { get; private set; }

    public DocumentType DocumentType { get; private set; }

    public string ContentType { get; private set; } = string.Empty;

    public int SizeBytes { get; private set; }

    public DocumentStatus Status { get; private set; }

    public string? RejectionReason { get; private set; }

    public Guid? ReviewedBy { get; private set; }

    public DateTime? ReviewedAtUtc { get; private set; }

    public DateTime SubmittedAtUtc { get; private set; }

    // Decided from the first bytes of the file. The name and type the app sends are only claims, and staff
    // open these files.
    public static string? DetectContentType(ReadOnlySpan<byte> content) => content switch
    {
        [0xFF, 0xD8, 0xFF, ..] => "image/jpeg",
        [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, ..] => "image/png",
        [(byte)'%', (byte)'P', (byte)'D', (byte)'F', (byte)'-', ..] => "application/pdf",
        _ => null
    };

    internal void Approve(Guid reviewedBy, DateTime nowUtc)
    {
        Status = DocumentStatus.Approved;
        RejectionReason = null;
        ReviewedBy = reviewedBy;
        ReviewedAtUtc = nowUtc;
    }

    internal void Reject(string reason, Guid reviewedBy, DateTime nowUtc)
    {
        Status = DocumentStatus.Rejected;
        RejectionReason = reason;
        ReviewedBy = reviewedBy;
        ReviewedAtUtc = nowUtc;
    }
}
