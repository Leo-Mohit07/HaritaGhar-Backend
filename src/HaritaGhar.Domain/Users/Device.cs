using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Users;

// A phone or browser the user signed in from. We keep the push token here so order, rental and
// maintenance reminders can reach the right devices, and so a lost phone can be signed out remotely.
public sealed class Device : Entity
{
    public const int FingerprintMaxLength = 255;

    internal Device(Guid userId, string fingerprint, DevicePlatform platform, string? pushToken, string? appVersion, DateTime nowUtc)
        : base(Guid.CreateVersion7())
    {
        UserId = userId;
        Fingerprint = fingerprint;
        Platform = platform;
        PushToken = pushToken;
        AppVersion = appVersion;
        IsActive = true;
        CreatedAtUtc = nowUtc;
        LastSeenAtUtc = nowUtc;
    }

    private Device()
    {
    }

    public Guid UserId { get; private set; }

    public string Fingerprint { get; private set; } = string.Empty;

    public DevicePlatform Platform { get; private set; }

    public string? PushToken { get; private set; }

    public string? AppVersion { get; private set; }

    public bool IsActive { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime LastSeenAtUtc { get; private set; }

    internal void RecordSignIn(DevicePlatform platform, string? pushToken, string? appVersion, DateTime nowUtc)
    {
        Platform = platform;
        PushToken = pushToken ?? PushToken;
        AppVersion = appVersion ?? AppVersion;
        IsActive = true;
        LastSeenAtUtc = nowUtc;
    }

    internal void Deactivate() => IsActive = false;
}
