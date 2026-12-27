using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Partners;

namespace HaritaGhar.Domain.Commissions;

// HaritaGhar's share of a sale for one type of partner, from a given moment on. A change of rate is a new
// row and never an edit, so what was charged on an old order can always be explained.
public sealed class CommissionRate : AggregateRoot
{
    public const int MaxRateBasisPoints = 10_000;

    private CommissionRate(Guid id, PartnerCapabilities capability, int rateBasisPoints, DateTime effectiveFromUtc, Guid createdBy, DateTime nowUtc)
        : base(id)
    {
        Capability = capability;
        RateBasisPoints = rateBasisPoints;
        EffectiveFromUtc = effectiveFromUtc;
        CreatedBy = createdBy;
        CreatedAtUtc = nowUtc;
    }

    private CommissionRate()
    {
    }

    public PartnerCapabilities Capability { get; private set; }

    // In basis points (1 percent = 100), like GST rates.
    public int RateBasisPoints { get; private set; }

    public DateTime EffectiveFromUtc { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    // Without a start the rate applies from now. A start in the past is refused because orders may
    // already have been settled at the old rate.
    public static Result<CommissionRate> Create(
        PartnerCapabilities capability, int rateBasisPoints, DateTime? effectiveFromUtc, Guid createdBy, DateTime nowUtc)
    {
        if (!KycPolicy.PartnerTypes.Contains(capability))
        {
            return CommissionErrors.InvalidPartnerType;
        }

        if (rateBasisPoints is < 0 or > MaxRateBasisPoints)
        {
            return CommissionErrors.InvalidRate;
        }

        if (effectiveFromUtc < nowUtc)
        {
            return CommissionErrors.StartsInPast;
        }

        return new CommissionRate(Guid.CreateVersion7(), capability, rateBasisPoints, effectiveFromUtc ?? nowUtc, createdBy, nowUtc);
    }

    public Result EnsureCanWithdraw(DateTime nowUtc) =>
        EffectiveFromUtc > nowUtc ? Result.Success() : CommissionErrors.AlreadyStarted;
}

public static class CommissionErrors
{
    public static readonly Error NotFound = Error.NotFound("Commission.NotFound", "Commission rate not found.");

    public static readonly Error InvalidPartnerType = Error.Validation("Commission.InvalidPartnerType", "Choose exactly one partner type.");

    public static readonly Error InvalidRate = Error.Validation("Commission.InvalidRate", "Commission must be between 0 and 100 percent.");

    public static readonly Error StartsInPast = Error.Validation("Commission.StartsInPast", "A commission rate cannot start in the past.");

    public static readonly Error AlreadyStarted = Error.Conflict(
        "Commission.AlreadyStarted", "This rate has already started, so it can only be replaced by a new one.");

    public static readonly Error StartTaken = Error.Conflict(
        "Commission.StartTaken", "This partner type already has a rate starting at that moment.");
}

public interface ICommissionRateRepository
{
    Task<CommissionRate?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    // Null when no rate has been decided yet. Callers must stop and say so instead of assuming zero.
    Task<CommissionRate?> GetInForceAsync(PartnerCapabilities capability, DateTime atUtc, CancellationToken cancellationToken = default);

    Task<bool> StartExistsAsync(PartnerCapabilities capability, DateTime effectiveFromUtc, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CommissionRate>> ListAsync(CancellationToken cancellationToken = default);

    void Add(CommissionRate rate);

    void Remove(CommissionRate rate);
}
