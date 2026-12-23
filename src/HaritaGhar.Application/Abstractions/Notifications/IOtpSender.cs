using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Abstractions.Notifications;

// Delivers a one time code to a phone. OTPs are sent directly instead of through the outbox: the code
// is only useful for five minutes, the user is waiting on the screen, and putting the raw code in the
// outbox table would store it in plain text.
// Returns the channel that actually delivered the code, which can differ from the one requested when
// the preferred channel is down and the fallback was used.
public interface IOtpSender
{
    Task<Result<OtpChannel>> SendAsync(PhoneNumber phoneNumber, string code, OtpChannel channel, CancellationToken cancellationToken = default);
}
