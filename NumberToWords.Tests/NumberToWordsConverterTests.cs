using NumberToWords.Services;
using Xunit;

namespace NumberToWords.Tests;

public class NumberToWordsConverterTests
{
    private readonly INumberToWordsConverter _converter = new NumberToWordsConverter();

    [Fact]
    public void Brief_Example_Matches_Exactly()
    {
        var result = _converter.Convert("123.45");
        Assert.Equal("ONE HUNDRED AND TWENTY-THREE DOLLARS AND FORTY-FIVE CENTS", result);
    }

    [Theory]
    // Zero / tiny values.
    [InlineData("0",        "ZERO DOLLARS")]
    [InlineData("0.00",     "ZERO DOLLARS")]
    [InlineData("0.05",     "ZERO DOLLARS AND FIVE CENTS")]
    [InlineData("0.5",      "ZERO DOLLARS AND FIFTY CENTS")]
    [InlineData("1",        "ONE DOLLAR")]
    [InlineData("1.00",     "ONE DOLLAR")]
    [InlineData("1.01",     "ONE DOLLAR AND ONE CENT")]
    [InlineData("1.5",      "ONE DOLLAR AND FIFTY CENTS")]
    [InlineData("1.50",     "ONE DOLLAR AND FIFTY CENTS")]
    [InlineData("2.01",     "TWO DOLLARS AND ONE CENT")]
    // 1-19 lookup edge cases.
    [InlineData("11",       "ELEVEN DOLLARS")]
    [InlineData("15",       "FIFTEEN DOLLARS")]
    [InlineData("19",       "NINETEEN DOLLARS")]
    [InlineData("20",       "TWENTY DOLLARS")]
    [InlineData("21",       "TWENTY-ONE DOLLARS")]
    [InlineData("99",       "NINETY-NINE DOLLARS")]
    // Hundreds.
    [InlineData("100",      "ONE HUNDRED DOLLARS")]
    [InlineData("101",      "ONE HUNDRED AND ONE DOLLARS")]
    [InlineData("119",      "ONE HUNDRED AND NINETEEN DOLLARS")]
    [InlineData("120",      "ONE HUNDRED AND TWENTY DOLLARS")]
    [InlineData("999",      "NINE HUNDRED AND NINETY-NINE DOLLARS")]
    // Thousands.
    [InlineData("1000",     "ONE THOUSAND DOLLARS")]
    [InlineData("1001",     "ONE THOUSAND ONE DOLLARS")]
    [InlineData("1100",     "ONE THOUSAND ONE HUNDRED DOLLARS")]
    [InlineData("10000",    "TEN THOUSAND DOLLARS")]
    [InlineData("100000",   "ONE HUNDRED THOUSAND DOLLARS")]
    // Millions / billions / trillions — skipped middle chunks.
    [InlineData("1000000",  "ONE MILLION DOLLARS")]
    [InlineData("1000500",  "ONE MILLION FIVE HUNDRED DOLLARS")]
    [InlineData("1000000000","ONE BILLION DOLLARS")]
    [InlineData("1000000000000","ONE TRILLION DOLLARS")]
    // Comma + whitespace cleansing.
    [InlineData("1,234",    "ONE THOUSAND TWO HUNDRED AND THIRTY-FOUR DOLLARS")]
    [InlineData(" 1,234 ",  "ONE THOUSAND TWO HUNDRED AND THIRTY-FOUR DOLLARS")]
    [InlineData("234,123,465.01",
        "TWO HUNDRED AND THIRTY-FOUR MILLION ONE HUNDRED AND TWENTY-THREE THOUSAND FOUR HUNDRED AND SIXTY-FIVE DOLLARS AND ONE CENT")]
    // No decimal / trailing dot / leading zeros.
    [InlineData("42",       "FORTY-TWO DOLLARS")]
    [InlineData("42.",      "FORTY-TWO DOLLARS")]
    [InlineData("007",      "SEVEN DOLLARS")]
    // Negatives.
    [InlineData("-1",       "NEGATIVE ONE DOLLAR")]
    [InlineData("-1.00",    "NEGATIVE ONE DOLLAR")]
    [InlineData("-1.50",    "NEGATIVE ONE DOLLAR AND FIFTY CENTS")]
    [InlineData("-2",       "NEGATIVE TWO DOLLARS")]
    [InlineData("-0.05",    "NEGATIVE ZERO DOLLARS AND FIVE CENTS")]
    [InlineData("-0.00",    "ZERO DOLLARS")]
    [InlineData("-0",       "ZERO DOLLARS")]
    [InlineData("-234,123,465.01",
        "NEGATIVE TWO HUNDRED AND THIRTY-FOUR MILLION ONE HUNDRED AND TWENTY-THREE THOUSAND FOUR HUNDRED AND SIXTY-FIVE DOLLARS AND ONE CENT")]
    public void Converts_Known_Inputs(string input, string expected)
    {
        Assert.Equal(expected, _converter.Convert(input));
    }

    [Fact]
    public void Handles_Long_MaxValue()
    {
        var result = _converter.Convert("9223372036854775807");
        Assert.Equal(
            "NINE QUINTILLION TWO HUNDRED AND TWENTY-THREE QUADRILLION " +
            "THREE HUNDRED AND SEVENTY-TWO TRILLION THIRTY-SIX BILLION " +
            "EIGHT HUNDRED AND FIFTY-FOUR MILLION SEVEN HUNDRED AND SEVENTY-FIVE THOUSAND " +
            "EIGHT HUNDRED AND SEVEN DOLLARS",
            result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("1.2.3")]
    [InlineData("1.234")]   // >2 decimal places
    [InlineData("1-2")]     // '-' in the middle
    [InlineData("--5")]     // double minus
    [InlineData("5-")]      // trailing minus
    [InlineData("-")]       // minus only
    [InlineData("9999999999999999999")] // 19 nines — overflows long
    public void Rejects_Invalid_Inputs(string? input)
    {
        Assert.Throws<ArgumentException>(() => _converter.Convert(input!));
    }

    [Fact]
    public void Trace_Captures_Chunks_In_Pop_Order()
    {
        var trace = _converter.ConvertWithTrace("234,123,465.01");

        Assert.Equal("234123465.01", trace.Cleansed);
        Assert.Equal("234123465", trace.IntegerPart);
        Assert.Equal("01", trace.CentsPart);

        Assert.Equal(3, trace.Chunks.Count);
        Assert.Equal(("234", 2, "MILLION"),    (trace.Chunks[0].Chunk, trace.Chunks[0].ScaleIndex, trace.Chunks[0].ScaleWord));
        Assert.Equal(("123", 1, "THOUSAND"),   (trace.Chunks[1].Chunk, trace.Chunks[1].ScaleIndex, trace.Chunks[1].ScaleWord));
        Assert.Equal(("465", 0, ""),           (trace.Chunks[2].Chunk, trace.Chunks[2].ScaleIndex, trace.Chunks[2].ScaleWord));
    }

    [Fact]
    public void Trace_Records_Skipped_Middle_Chunk()
    {
        var trace = _converter.ConvertWithTrace("1000500");

        Assert.Collection(trace.Chunks,
            s => Assert.Equal(("001", 2, "MILLION",  "ONE"),               (s.Chunk, s.ScaleIndex, s.ScaleWord, s.ChunkWords)),
            s => Assert.Equal(("000", 1, "THOUSAND", ""),                  (s.Chunk, s.ScaleIndex, s.ScaleWord, s.ChunkWords)),
            s => Assert.Equal(("500", 0, "",         "FIVE HUNDRED"),      (s.Chunk, s.ScaleIndex, s.ScaleWord, s.ChunkWords)));
    }

    [Fact]
    public void Trace_Preserves_Sign_In_Cleansed()
    {
        var trace = _converter.ConvertWithTrace("-1.50");

        Assert.Equal("-1.50", trace.Cleansed);
        Assert.Equal("1", trace.IntegerPart);
        Assert.Equal("50", trace.CentsPart);
        Assert.Equal("NEGATIVE ONE DOLLAR AND FIFTY CENTS", trace.Output);
    }
}
