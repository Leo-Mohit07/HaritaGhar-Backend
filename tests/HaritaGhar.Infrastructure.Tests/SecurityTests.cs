using System.Security.Cryptography;
using System.Text;
using HaritaGhar.Infrastructure.Authentication;
using HaritaGhar.Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace HaritaGhar.Infrastructure.Tests;

public sealed class SecurityTests
{
    private static AesDataProtector Protector(char key = 'k') => new(Options.Create(new EncryptionOptions { Key = new string(key, 48) }));

    // The published RFC 6238 examples, cut to six digits. Matching them is what makes any authenticator app work.
    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(1234567890, "005924")]
    [InlineData(20000000000, "353130")]
    public void Codes_match_the_standard(long unixSeconds, string expected) =>
        TotpService.ComputeCode(Encoding.ASCII.GetBytes("12345678901234567890"), unixSeconds / 30).ShouldBe(expected);

    [Fact]
    public void Protected_data_comes_back_only_with_the_same_key_and_purpose()
    {
        var data = "Aadhaar"u8.ToArray();
        var stored = Protector().Protect(data, "kyc:1");

        Protector().Unprotect(stored, "kyc:1").ShouldBe(data);
        Should.Throw<CryptographicException>(() => Protector().Unprotect(stored, "kyc:2"));
        Should.Throw<CryptographicException>(() => Protector('z').Unprotect(stored, "kyc:1"));

        stored[^1] ^= 1;
        Should.Throw<CryptographicException>(() => Protector().Unprotect(stored, "kyc:1"));
    }
}
