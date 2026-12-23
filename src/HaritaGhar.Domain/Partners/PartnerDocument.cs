using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Partners;

// One uploaded KYC document. The file itself lives in object storage; we only keep its URL and the
// review trail, so admins can see who approved what and why something was rejected.
public sealed class PartnerDocument : Entity
{
    public const int UrlMaxLength = 1000;
    public const int RejectionReasonMaxLength = 500;

    internal PartnerDocument(Guid partnerId, DocumentType documentType, string fileUrl, DateTime nowUtc)
        : base(Guid.CreateVersion7())
    {
        PartnerId = partnerId;
        DocumentType = documentType;
        FileUrl = fileUrl;
        Status = DocumentStatus.Pending;
        SubmittedAtUtc = nowUtc;
    }

    private PartnerDocument()
    {
    }

    public Guid PartnerId { get; private set; }

    public DocumentType DocumentType { get; private set; }

    public string FileUrl { get; private set; } = string.Empty;

    public DocumentStatus Status { get; private set; }

    public string? RejectionReason { get; private set; }

    public Guid? ReviewedBy { get; private set; }

    public DateTime? ReviewedAtUtc { get; private set; }

    public DateTime SubmittedAtUtc { get; private set; }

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
