using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Abstractions.Notifications;

// Delivers a one time code to a phone. OTPs are sent directly instead of through the outbox: the code
// is only useful for five minutes, the user is waiting on the screen, and putting the raw code in the
// outbox table would store it in plain text.
public interface IOtpSender
{
    Task<Result> SendAsync(PhoneNumber phoneNumber, string code, OtpChannel channel, CancellationToken cancellationToken = default);
}
