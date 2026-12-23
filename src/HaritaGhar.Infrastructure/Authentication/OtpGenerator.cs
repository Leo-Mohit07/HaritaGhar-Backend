using System.Security.Cryptography;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Infrastructure.Authentication;

// Uses the cryptographic RNG, never System.Random, whose output can be predicted from earlier values.
internal sealed class OtpGenerator : IOtpGenerator
{
    private static readonly int Upper = (int)Math.Pow(10, OtpRequest.CodeLength);

    public string Generate() => RandomNumberGenerator.GetInt32(0, Upper).ToString($"D{OtpRequest.CodeLength}");
}
