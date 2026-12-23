using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.UnitTests;

public sealed class ValueObjectTests
{
    [Theory]
    [InlineData("9876543210", "+919876543210")]
    [InlineData("+91 98765-43210", "+919876543210")]
    [InlineData("919876543210", "+919876543210")]
    [InlineData("+14155552671", "+14155552671")]
    public void PhoneNumber_normalises_common_input_shapes(string raw, string expected) =>
        PhoneNumber.Create(raw).Value.Value.ShouldBe(expected);

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("+0123456789")]
    [InlineData("phone")]
    public void PhoneNumber_rejects_invalid_input(string raw) =>
        PhoneNumber.Create(raw).IsFailure.ShouldBeTrue();

    [Fact]
    public void PhoneNumber_masks_all_but_country_code_and_last_four_digits() =>
        PhoneNumber.Create("+919876543210").Value.Masked().ShouldBe("+91******3210");

    [Fact]
    public void Same_phone_typed_differently_is_equal() =>
        PhoneNumber.Create("98765 43210").Value.ShouldBe(PhoneNumber.Create("+919876543210").Value);

    [Fact]
    public void Money_is_exact_in_paise_and_rejects_negative_input()
    {
        var total = Money.Create(19_999).Value + Money.Create(1).Value;

        total.AmountInPaise.ShouldBe(20_000);
        total.ToRupees().ShouldBe(200m);
        Money.Create(-1).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Money_refuses_to_mix_currencies() =>
        Should.Throw<InvalidOperationException>(() => Money.Create(100, "INR").Value + Money.Create(100, "USD").Value);

    [Fact]
    public void GeoCoordinate_keeps_six_decimal_places_and_validates_range()
    {
        var pune = GeoCoordinate.Create(18.5204303m, 73.8567437m).Value;

        pune.Latitude.ShouldBe(18.520430m);
        pune.Longitude.ShouldBe(73.856744m);
        GeoCoordinate.Create(91m, 0m).IsFailure.ShouldBeTrue();
        GeoCoordinate.Create(0m, 181m).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void GeoCoordinate_distance_is_in_kilometres()
    {
        var pune = GeoCoordinate.Create(18.5204m, 73.8567m).Value;
        var mumbai = GeoCoordinate.Create(19.0760m, 72.8777m).Value;

        // Straight-line Pune to Mumbai is roughly 120 km.
        pune.DistanceInKilometresTo(mumbai).ShouldBeInRange(115, 125);
    }

    [Fact]
    public void Result_cannot_read_value_of_a_failure()
    {
        Result<int> failure = Error.NotFound("Test.Missing", "Missing");

        Should.Throw<InvalidOperationException>(() => _ = failure.Value);
    }
}
