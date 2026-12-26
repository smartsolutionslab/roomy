using System.Buffers.Text;
using System.Text;
using Shouldly;
using SmartSolutionsLab.Roomy.SharedKernel.Pagination;

namespace SmartSolutionsLab.Roomy.SharedKernel.Tests.Pagination;

public class CursorCodecTests
{
    private sealed record SampleKey(string Name, Guid Id);

    private sealed record NullableKey(string? Name, int Rank);

    [Fact]
    public void Encode_then_decode_round_trips_the_key()
    {
        var key = new SampleKey("Ada", Guid.Parse("0193b9b0-0000-7000-8000-000000000001"));

        var cursor = CursorCodec.Encode(key);
        var decoded = CursorCodec.TryDecode<SampleKey>(cursor, out var result);

        decoded.ShouldBeTrue();
        result.ShouldBe(key);
    }

    [Fact]
    public void Encoded_cursor_is_url_safe_and_unpadded()
    {
        var cursor = CursorCodec.Encode(new SampleKey("a name with spaces & symbols", Guid.NewGuid()));

        cursor.ShouldNotContain('+');
        cursor.ShouldNotContain('/');
        cursor.ShouldNotContain('=');
    }

    [Fact]
    public void TryDecode_returns_false_on_a_non_base64_cursor()
    {
        CursorCodec.TryDecode<SampleKey>("not a cursor!!", out _).ShouldBeFalse();
    }

    [Fact]
    public void TryDecode_returns_false_on_base64_that_is_not_the_expected_shape()
    {
        var garbage = CursorCodec.Encode("just a string, not a SampleKey");

        CursorCodec.TryDecode<SampleKey>(garbage, out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("""{"Name":"Ada","Id":"0193b9b0-0000-7000-8000-000000000001","Role":"administrator"}""")]
    [InlineData("""{"Name":"Ada"}""")]
    [InlineData("""{"Id":"0193b9b0-0000-7000-8000-000000000001"}""")]
    [InlineData("""{"Name":null,"Id":"0193b9b0-0000-7000-8000-000000000001"}""")]
    [InlineData("""{"Name":7,"Id":"0193b9b0-0000-7000-8000-000000000001"}""")]
    [InlineData("""{"Name":"Ada","Name":"Ben","Id":"0193b9b0-0000-7000-8000-000000000001"}""")]
    [InlineData("""{"Name":"Ada\u0000","Id":"0193b9b0-0000-7000-8000-000000000001"}""")]
    [InlineData("""{"Name":"Ada\uD800","Id":"0193b9b0-0000-7000-8000-000000000001"}""")]
    [InlineData("null")]
    public void TryDecode_returns_false_on_a_tampered_key(string cursorJson)
    {
        CursorCodec.TryDecode<SampleKey>(CursorFrom(cursorJson), out _).ShouldBeFalse();
    }

    [Fact]
    public void TryDecode_accepts_a_null_for_a_member_that_may_be_null()
    {
        CursorCodec.TryDecode<NullableKey>(CursorCodec.Encode(new NullableKey(null, 7)), out var key).ShouldBeTrue();

        key.ShouldBe(new NullableKey(null, 7));
    }

    private static string CursorFrom(string json) => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(json));
}
