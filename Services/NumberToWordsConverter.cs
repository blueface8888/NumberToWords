using System.Text;

namespace NumberToWords.Services;

/// <summary>
/// Converts a numeric string (e.g. "123.45") into its English word form using
/// a stack-based chunking algorithm. Supports a single leading '-' for negatives.
/// </summary>
public class NumberToWordsConverter : INumberToWordsConverter
{
    private static readonly Dictionary<int, string> OnesDK = new()
    {
        { 0,  "" },
        { 1,  "ONE" },     { 2,  "TWO" },      { 3,  "THREE" },    { 4,  "FOUR" },
        { 5,  "FIVE" },    { 6,  "SIX" },      { 7,  "SEVEN" },    { 8,  "EIGHT" },
        { 9,  "NINE" },    { 10, "TEN" },      { 11, "ELEVEN" },   { 12, "TWELVE" },
        { 13, "THIRTEEN" },{ 14, "FOURTEEN" }, { 15, "FIFTEEN" },  { 16, "SIXTEEN" },
        { 17, "SEVENTEEN" },{ 18, "EIGHTEEN" },{ 19, "NINETEEN" },
    };

    private static readonly Dictionary<int, string> TensDK = new()
    {
        { 2, "TWENTY" }, { 3, "THIRTY" },  { 4, "FORTY" },  { 5, "FIFTY" },
        { 6, "SIXTY" },  { 7, "SEVENTY" }, { 8, "EIGHTY" }, { 9, "NINETY" },
    };

    private static readonly Dictionary<int, string> ScaleDK = new()
    {
        { 0, "" },
        { 1, "THOUSAND" },
        { 2, "MILLION" },
        { 3, "BILLION" },
        { 4, "TRILLION" },
        { 5, "QUADRILLION" },
        { 6, "QUINTILLION" },
    };

    private record ParsedInput(bool IsNegative, string Cleansed, string IntegerPart, string CentsPart, bool HadDecimal);

    public string Convert(string input)
    {
        var parsed = Parse(input);
        var sb = new StringBuilder();
        Emit(parsed, sb, steps: null);
        return sb.ToString();
    }

    public ConversionTrace ConvertWithTrace(string input)
    {
        var parsed = Parse(input);
        var sb = new StringBuilder();
        var steps = new List<ChunkStep>();
        Emit(parsed, sb, steps);

        return new ConversionTrace(
            Input: input,
            Cleansed: parsed.Cleansed,
            IntegerPart: parsed.IntegerPart,
            CentsPart: parsed.HadDecimal ? parsed.CentsPart : "",
            Chunks: steps,
            Output: sb.ToString());
    }

    private static ParsedInput Parse(string input)
    {
        if (input is null) throw new ArgumentException("Input is required.");

        var cleansed = new string(input.Where(c => c != ',' && !char.IsWhiteSpace(c)).ToArray());
        if (cleansed.Length == 0) throw new ArgumentException("Input is required.");

        var work = cleansed;
        var isNegative = false;
        if (work[0] == '-')
        {
            isNegative = true;
            work = work[1..];
            if (work.Length == 0) throw new ArgumentException("Input must be numeric.");
        }
        if (work.Contains('-')) throw new ArgumentException("Input must be numeric.");

        var parts = work.Split('.');
        if (parts.Length > 2) throw new ArgumentException("Input may contain at most one decimal point.");

        var integerPart = parts[0];
        var centsPart = parts.Length == 2 ? parts[1] : "";
        var hadDecimal = parts.Length == 2;

        if (integerPart.Length == 0) integerPart = "0";
        if (!integerPart.All(char.IsDigit)) throw new ArgumentException("Input must be numeric.");
        if (!centsPart.All(char.IsDigit)) throw new ArgumentException("Cents must be numeric.");
        if (centsPart.Length > 2) throw new ArgumentException("Cents must be at most 2 digits.");

        integerPart = integerPart.TrimStart('0');
        if (integerPart.Length == 0) integerPart = "0";
        if (centsPart.Length == 1) centsPart += "0";

        if (!long.TryParse(integerPart, out _))
            throw new ArgumentException("Integer portion exceeds the maximum long value.");

        return new ParsedInput(isNegative, cleansed, integerPart, centsPart, hadDecimal);
    }

    private static void Emit(ParsedInput p, StringBuilder sb, List<ChunkStep>? steps)
    {
        var integerIsZero = p.IntegerPart == "0";
        var centsIsZero = p.CentsPart.Length == 0 || p.CentsPart == "00";
        var absIsZero = integerIsZero && centsIsZero;

        if (p.IsNegative && !absIsZero) sb.Append("NEGATIVE ");

        if (integerIsZero)
        {
            sb.Append("ZERO");
            steps?.Add(new ChunkStep("000", 0, "", "ZERO"));
        }
        else
        {
            AppendIntegerWords(p.IntegerPart, sb, steps);
        }

        sb.Append(p.IntegerPart == "1" ? " DOLLAR" : " DOLLARS");

        if (p.CentsPart.Length == 2 && p.CentsPart != "00")
        {
            var centWords = ConvertTwoDigit(p.CentsPart[0] - '0', p.CentsPart[1] - '0');
            if (centWords.Length > 0)
            {
                sb.Append(" AND ");
                sb.Append(centWords);
                sb.Append(p.CentsPart == "01" ? " CENT" : " CENTS");
            }
        }
    }

    private static void AppendIntegerWords(string integerPart, StringBuilder sb, List<ChunkStep>? steps)
    {
        var pad = (3 - integerPart.Length % 3) % 3;
        var padded = new string('0', pad) + integerPart;
        var chunkCount = padded.Length / 3;

        var stack = new Stack<(string Chunk, int ScaleIdx)>();
        for (var i = chunkCount - 1; i >= 0; i--)
        {
            var chunk = padded.Substring(i * 3, 3);
            var scaleIdx = chunkCount - 1 - i;
            stack.Push((chunk, scaleIdx));
        }

        var first = true;
        while (stack.Count > 0)
        {
            var (chunk, scaleIdx) = stack.Pop();
            var chunkWords = ConvertChunk(chunk);

            if (chunkWords.Length == 0)
            {
                steps?.Add(new ChunkStep(chunk, scaleIdx, ScaleDK[scaleIdx], ""));
                continue;
            }

            if (!first) sb.Append(' ');
            sb.Append(chunkWords);

            if (scaleIdx > 0)
            {
                sb.Append(' ');
                sb.Append(ScaleDK[scaleIdx]);
            }

            steps?.Add(new ChunkStep(chunk, scaleIdx, ScaleDK[scaleIdx], chunkWords));
            first = false;
        }
    }

    private static string ConvertChunk(string chunk)
    {
        var a = chunk[0] - '0';
        var b = chunk[1] - '0';
        var c = chunk[2] - '0';

        var sb = new StringBuilder();

        if (a > 0)
        {
            sb.Append(OnesDK[a]);
            sb.Append(" HUNDRED");
        }

        var tail = ConvertTwoDigit(b, c);
        if (tail.Length > 0)
        {
            if (a > 0) sb.Append(" AND ");
            sb.Append(tail);
        }

        return sb.ToString();
    }

    private static string ConvertTwoDigit(int b, int c)
    {
        var value = b * 10 + c;
        if (value == 0) return "";
        if (value < 20) return OnesDK[value];
        if (c == 0) return TensDK[b];
        return $"{TensDK[b]}-{OnesDK[c]}";
    }
}
