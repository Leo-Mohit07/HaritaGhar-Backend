using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Partners;

// One document that one type of partner must have approved before going live.
public sealed class KycRequirement : AggregateRoot
{
    public KycRequirement(PartnerCapabilities capability, DocumentType documentType)
        : base(Guid.CreateVersion7())
    {
        Capability = capability;
        DocumentType = documentType;
    }

    private KycRequirement()
    {
    }

    public PartnerCapabilities Capability { get; private set; }

    public DocumentType DocumentType { get; private set; }
}

// The KYC rules in force, for every type of partner.
public sealed class KycPolicy(IEnumerable<KycRequirement> requirements)
{
    // Applies to any partner type without rules of its own, so a missing row can only ever make the
    // checks stricter and never lets someone through without documents.
    public static readonly IReadOnlyList<DocumentType> StandardDocuments =
        [DocumentType.Aadhaar, DocumentType.Pan, DocumentType.BankAccount, DocumentType.Selfie];

    public static readonly KycPolicy Standard = new([]);

    public static readonly IReadOnlyList<PartnerCapabilities> PartnerTypes =
        [.. Enum.GetValues<PartnerCapabilities>().Where(capability => capability != PartnerCapabilities.None)];

    private readonly ILookup<PartnerCapabilities, DocumentType> _documents =
        requirements.ToLookup(requirement => requirement.Capability, requirement => requirement.DocumentType);

    // Someone who is both a nursery and a gardener needs the documents of both.
    public IReadOnlyList<DocumentType> RequiredFor(PartnerCapabilities capabilities) =>
        [.. PartnerTypes
            .Where(type => capabilities.HasFlag(type))
            .SelectMany(type => _documents.Contains(type) ? _documents[type] : StandardDocuments)
            .Distinct()
            .Order()];
}

public interface IKycRequirementRepository
{
    Task<KycPolicy> GetPolicyAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<KycRequirement>> ListAsync(PartnerCapabilities capability, CancellationToken cancellationToken = default);

    void Add(KycRequirement requirement);

    void Remove(KycRequirement requirement);
}
