using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Users;

// One OTP challenge sent to one phone number. It is its own aggregate rather than part of User
// because the user may not exist yet when the code is requested (first-time sign up).
public sealed class OtpRequest : AggregateRoot
{
    public const int MaxAttempts = 3;
    public const int CodeLength = 6;
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private OtpRequest(Guid id, PhoneNumber phoneNumber, HashedSecret codeHash, OtpPurpose purpose, OtpChannel channel, string ipAddress, DateTime nowUtc)
        : base(id)
    {
        PhoneNumber = phoneNumber;
        CodeHash = codeHash;
        Purpose = purpose;
        Channel = channel;
        IpAddress = ipAddress;
        CreatedAtUtc = nowUtc;
        ExpiresAtUtc = nowUtc.Add(Lifetime);
    }

    private OtpRequest()
    {
    }

    public PhoneNumber PhoneNumber { get; private set; } = null!;

    public HashedSecret CodeHash { get; private set; } = null!;

    public OtpPurpose Purpose { get; private set; }

    public OtpChannel Channel { get; private set; }

    public int AttemptCount { get; private set; }

    public string IpAddress { get; private set; } = string.Empty;

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime ExpiresAtUtc { get; private set; }

    public DateTime? VerifiedAtUtc { get; private set; }

    public bool IsVerified => VerifiedAtUtc.HasValue;

    public bool IsExhausted => AttemptCount >= MaxAttempts;

    public bool IsExpiredAt(DateTime nowUtc) => nowUtc > ExpiresAtUtc;

    public static OtpRequest Create(
        PhoneNumber phoneNumber,
        string rawCode,
        string pepper,
        OtpPurpose purpose,
        OtpChannel channel,
        string ipAddress,
        DateTime nowUtc)
    {
        var request = new OtpRequest(Guid.CreateVersion7(), phoneNumber, HashedSecret.Create(rawCode, pepper), purpose, channel, ipAddress, nowUtc);
        request.RaiseDomainEvent(new OtpRequestedDomainEvent(request.Id, purpose, channel));
        return request;
    }

    // Every call counts as an attempt, including the successful one, so the attempt counter cannot be
    // reset by alternating right and wrong guesses.
    public Result Verify(string submittedCode, string pepper, DateTime nowUtc)
    {
        if (IsVerified)
        {
            return UserErrors.OtpAlreadyUsed;
        }

        if (IsExpiredAt(nowUtc))
        {
            return UserErrors.OtpExpired;
        }

        if (IsExhausted)
        {
            return UserErrors.OtpMaxAttemptsExceeded;
        }

        AttemptCount++;

        if (!CodeHash.Matches(submittedCode, pepper))
        {
            return IsExhausted ? UserErrors.OtpMaxAttemptsExceeded : UserErrors.InvalidOtp;
        }

        VerifiedAtUtc = nowUtc;
        return Result.Success();
    }
}
