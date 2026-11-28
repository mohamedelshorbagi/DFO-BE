using System.Text.Json;
using System.Text.Json.Serialization;
using Dfo.Domain;
using Xunit;

public class ProfileAndPurposeTests
{
    [Theory]
    [InlineData("01012345678", "+201012345678")]
    [InlineData("+20 101 234 5678", "+201012345678")]
    [InlineData("0020 101 234 5678", "+201012345678")]
    [InlineData("201012345678", "+201012345678")]
    public void Egyptian_phone_numbers_are_normalized(string raw, string expected) =>
        Assert.Equal(expected, ProfileRules.NormalizeEgyptianPhone(raw));

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("01312345678")]   // 013 is not a mobile prefix
    [InlineData("abc")]
    public void Invalid_phone_numbers_are_rejected(string raw) =>
        Assert.Null(ProfileRules.NormalizeEgyptianPhone(raw));

    [Theory]
    [InlineData("sale", Purpose.Sale)]
    [InlineData("RENT", Purpose.Rent)]
    [InlineData("struggling_to_repay", Purpose.StrugglingToRepay)]
    [InlineData("strugglingToRepay", Purpose.StrugglingToRepay)]
    public void Purpose_codes_parse(string raw, Purpose expected) => Assert.Equal(expected, PurposeCodes.Parse(raw));

    [Fact]
    public void Unknown_purpose_does_not_parse() => Assert.Null(PurposeCodes.Parse("lease"));

    [Fact]
    public void Purpose_round_trips_through_its_code()
    {
        foreach (var p in Enum.GetValues<Purpose>()) Assert.Equal(p, PurposeCodes.Parse(p.ToCode()));
    }

    [Fact]
    public void Json_uses_snake_case_for_struggling_to_repay_and_camel_case_elsewhere()
    {
        var o = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter(new DfoEnumNaming()) } };
        Assert.Equal("\"struggling_to_repay\"", JsonSerializer.Serialize(Purpose.StrugglingToRepay, o));
        Assert.Equal("\"sale\"", JsonSerializer.Serialize(Purpose.Sale, o));
        Assert.Equal(Purpose.StrugglingToRepay, JsonSerializer.Deserialize<Purpose>("\"struggling_to_repay\"", o));
        Assert.Equal("\"pendingVerification\"", JsonSerializer.Serialize(ListingStatus.PendingVerification, o));
    }
}
