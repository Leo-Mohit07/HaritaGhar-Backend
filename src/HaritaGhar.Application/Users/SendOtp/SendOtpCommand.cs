using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Users.SendOtp;

// IpAddress is filled in by the API from the connection, never from the request body.
public sealed record SendOtpCommand(string PhoneNumber, OtpChannel? Channel, string IpAddress) : ICommand<SendOtpResponse>;

public sealed record SendOtpResponse(Guid OtpRequestId, string MaskedPhoneNumber, string Channel, int ExpiresInSeconds);
