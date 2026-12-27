using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Partners;

// Supply-side profile for anyone who sells or serves on HaritaGhar. Ported from the ZigoNow partner
// model, with vehicle and cluster concepts swapped for a base location and service radius, which is
// how nurseries and gardeners describe where they can deliver or work.
public sealed class Partner : AggregateRoot
{
    public const int NameMaxLength = 100;
    public const int BusinessNameMaxLength = 150;
    public const int DescriptionMaxLength = 1000;

    // These are what an admin must see before money can flow to the partner. Business specific papers
    // such as a nursery licence are accepted but not mandatory for activation.
    public static readonly IReadOnlyCollection<DocumentType> RequiredDocuments =
        [DocumentType.Aadhaar, DocumentType.Pan, DocumentType.BankAccount, DocumentType.Selfie];

    // Two blocks a day (morning and evening) across a week is plenty; the cap stops a buggy client from
    // writing thousands of entries into the JSON column.
    public const int MaxWorkingHourBlocks = 21;

    private readonly List<PartnerDocument> _documents = [];
    private List<WorkingHours> _workingHours = [];

    private Partner(Guid id, Guid userId, PhoneNumber phoneNumber, string fullName, PartnerCapabilities capabilities, DateTime nowUtc)
        : base(id)
    {
        UserId = userId;
        PhoneNumber = phoneNumber;
        FullName = fullName;
        Capabilities = capabilities;
        Status = PartnerStatus.PendingVerification;
        CreatedAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    private Partner()
    {
    }

    public Guid UserId { get; private set; }

    public PhoneNumber PhoneNumber { get; private set; } = null!;

    public string FullName { get; private set; } = string.Empty;

    public string? BusinessName { get; private set; }

    public string? Description { get; private set; }

    public Email? Email { get; private set; }

    public string? ProfilePhotoUrl { get; private set; }

    public PartnerCapabilities Capabilities { get; private set; }

    public GeoCoordinate? BaseLocation { get; private set; }

    // How far the partner is willing to deliver or travel, in kilometres.
    public decimal? ServiceRadiusKm { get; private set; }

    public Guid? CityId { get; private set; }

    public PartnerStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    // Whether the partner is taking new bookings right now, for example switched off during holidays.
    public bool IsAcceptingWork { get; private set; }

    public IReadOnlyCollection<PartnerDocument> Documents => _documents.AsReadOnly();

    public IReadOnlyList<WorkingHours> WorkingHours => _workingHours.AsReadOnly();

    // A document type counts as done when its most recent submission is approved, so a later rejected
    // re-upload correctly pulls the partner back out of "verified".
    public bool IsKycComplete => RequiredDocuments.All(type =>
        _documents.Where(d => d.DocumentType == type)
            .OrderByDescending(d => d.SubmittedAtUtc)
            .FirstOrDefault()?.Status == DocumentStatus.Approved);

    // What customers see: the nursery's name when there is one, otherwise the person's.
    public string DisplayName => string.IsNullOrWhiteSpace(BusinessName) ? FullName : BusinessName;

    // City decides the GST split, location and radius decide who can order, so plants cannot be sold
    // until all three are known.
    private bool HasDeliveryArea => BaseLocation is not null && ServiceRadiusKm is not null && CityId is not null;

    // PlantQueries.OpenSellers repeats this rule in SQL for browsing; change both together. Whether the
    // login behind the partner is suspended lives in the Users module and is checked by PlaceOrder.
    public bool IsTakingPlantOrders =>
        Status == PartnerStatus.Active && IsAcceptingWork && Capabilities.HasFlag(PartnerCapabilities.PlantSeller) && HasDeliveryArea;

    public static Result<Partner> Register(Guid userId, PhoneNumber phoneNumber, string fullName, PartnerCapabilities capabilities, DateTime nowUtc)
    {
        if (capabilities == PartnerCapabilities.None)
        {
            return PartnerErrors.NoCapabilities;
        }

        var partner = new Partner(Guid.CreateVersion7(), userId, phoneNumber, fullName.Trim(), capabilities, nowUtc);
        partner.RaiseDomainEvent(new PartnerRegisteredDomainEvent(partner.Id, userId, capabilities));
        return partner;
    }

    public Result UpdateProfile(
        string fullName,
        string? businessName,
        string? description,
        Email? email,
        string? profilePhotoUrl,
        PartnerCapabilities capabilities,
        GeoCoordinate? baseLocation,
        decimal? serviceRadiusKm,
        Guid? cityId,
        DateTime nowUtc)
    {
        if (Status == PartnerStatus.Suspended)
        {
            return PartnerErrors.Suspended;
        }

        if (capabilities == PartnerCapabilities.None)
        {
            return PartnerErrors.NoCapabilities;
        }

        FullName = fullName.Trim();
        BusinessName = businessName?.Trim();
        Description = description?.Trim();
        Email = email;
        ProfilePhotoUrl = profilePhotoUrl;
        Capabilities = capabilities;
        BaseLocation = baseLocation;
        ServiceRadiusKm = serviceRadiusKm;
        CityId = cityId;
        UpdatedAtUtc = nowUtc;
        return Result.Success();
    }

    // Re-uploading the same document type is allowed (for example after a rejection); the history is
    // kept so admins can compare versions.
    public Result<PartnerDocument> SubmitDocument(DocumentType documentType, string fileUrl, DateTime nowUtc)
    {
        if (Status == PartnerStatus.Suspended)
        {
            return PartnerErrors.Suspended;
        }

        var document = new PartnerDocument(Id, documentType, fileUrl, nowUtc);
        _documents.Add(document);
        UpdatedAtUtc = nowUtc;
        RaiseDomainEvent(new PartnerDocumentSubmittedDomainEvent(Id, document.Id, documentType));
        return document;
    }

    public Result ApproveDocument(Guid documentId, Guid reviewedBy, DateTime nowUtc)
    {
        var document = _documents.FirstOrDefault(d => d.Id == documentId);
        if (document is null)
        {
            return PartnerErrors.DocumentNotFound;
        }

        if (document.Status != DocumentStatus.Pending)
        {
            return PartnerErrors.DocumentAlreadyReviewed;
        }

        document.Approve(reviewedBy, nowUtc);
        UpdatedAtUtc = nowUtc;
        RaiseDomainEvent(new PartnerDocumentReviewedDomainEvent(Id, documentId, DocumentStatus.Approved, null));
        return Result.Success();
    }

    public Result RejectDocument(Guid documentId, string reason, Guid reviewedBy, DateTime nowUtc)
    {
        var document = _documents.FirstOrDefault(d => d.Id == documentId);
        if (document is null)
        {
            return PartnerErrors.DocumentNotFound;
        }

        if (document.Status != DocumentStatus.Pending)
        {
            return PartnerErrors.DocumentAlreadyReviewed;
        }

        document.Reject(reason, reviewedBy, nowUtc);
        UpdatedAtUtc = nowUtc;
        RaiseDomainEvent(new PartnerDocumentReviewedDomainEvent(Id, documentId, DocumentStatus.Rejected, reason));
        return Result.Success();
    }

    // Activation is an explicit admin decision on top of complete KYC, so the platform can still hold
    // back a partner whose papers are fine but whose listings need a look first.
    public Result Activate(Guid activatedBy, DateTime nowUtc)
    {
        if (Status == PartnerStatus.Active)
        {
            return Result.Success();
        }

        if (!IsKycComplete)
        {
            return PartnerErrors.KycIncomplete;
        }

        Status = PartnerStatus.Active;
        UpdatedAtUtc = nowUtc;
        RaiseDomainEvent(new PartnerActivatedDomainEvent(Id, activatedBy));
        return Result.Success();
    }

    // Drafting is open to unverified sellers so they can prepare their shop while KYC is under review.
    public Result EnsureCanListPlants()
    {
        if (Status == PartnerStatus.Suspended)
        {
            return PartnerErrors.Suspended;
        }

        return Capabilities.HasFlag(PartnerCapabilities.PlantSeller) ? Result.Success() : PartnerErrors.NotPlantSeller;
    }

    public Result EnsureCanPublishPlants()
    {
        var canList = EnsureCanListPlants();
        if (canList.IsFailure)
        {
            return canList;
        }

        if (Status != PartnerStatus.Active)
        {
            return PartnerErrors.NotVerified;
        }

        return HasDeliveryArea ? Result.Success() : PartnerErrors.DeliveryAreaMissing;
    }

    public bool DeliversTo(GeoCoordinate destination) =>
        BaseLocation is not null
        && ServiceRadiusKm is not null
        && BaseLocation.DistanceInKilometresTo(destination) <= (double)ServiceRadiusKm.Value;

    // Replaces the whole weekly timetable in one go, which is how the app edits it, and keeps it sorted
    // so responses are stable.
    public Result SetWorkingHours(IReadOnlyCollection<WorkingHours> workingHours, DateTime nowUtc)
    {
        if (Status == PartnerStatus.Suspended)
        {
            return PartnerErrors.Suspended;
        }

        if (workingHours.Count > MaxWorkingHourBlocks)
        {
            return PartnerErrors.TooManyWorkingHours;
        }

        List<WorkingHours> ordered = [.. workingHours.OrderBy(block => block.Day).ThenBy(block => block.Start)];
        for (var i = 1; i < ordered.Count; i++)
        {
            if (ordered[i].Overlaps(ordered[i - 1]))
            {
                return PartnerErrors.OverlappingWorkingHours;
            }
        }

        _workingHours = ordered;
        UpdatedAtUtc = nowUtc;
        return Result.Success();
    }

    // Unverified partners cannot advertise themselves as available, otherwise customers could book
    // someone whose KYC has not been checked.
    public Result SetAcceptingWork(bool isAcceptingWork, DateTime nowUtc)
    {
        if (isAcceptingWork && Status != PartnerStatus.Active)
        {
            return PartnerErrors.NotActiveForWork;
        }

        if (IsAcceptingWork == isAcceptingWork)
        {
            return Result.Success();
        }

        IsAcceptingWork = isAcceptingWork;
        UpdatedAtUtc = nowUtc;
        RaiseDomainEvent(new PartnerAvailabilityChangedDomainEvent(Id, isAcceptingWork));
        return Result.Success();
    }

    public void Suspend(string reason, DateTime nowUtc)
    {
        IsAcceptingWork = false;
        Status = PartnerStatus.Suspended;
        UpdatedAtUtc = nowUtc;
        RaiseDomainEvent(new PartnerSuspendedDomainEvent(Id, reason));
    }

    // Lifting a suspension sends the partner back through verification unless their KYC is still
    // complete, so a suspension cannot be used to skip document checks.
    public Result Reinstate(DateTime nowUtc)
    {
        if (Status != PartnerStatus.Suspended)
        {
            return PartnerErrors.NotSuspended;
        }

        Status = IsKycComplete ? PartnerStatus.Active : PartnerStatus.PendingVerification;
        UpdatedAtUtc = nowUtc;
        return Result.Success();
    }
}
