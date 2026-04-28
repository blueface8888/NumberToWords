namespace NumberToWords.Services;

public interface INumberToWordsConverter
{
    string Convert(string input);

    ConversionTrace ConvertWithTrace(string input);
}

public record ConversionTrace(
    string Input,
    string Cleansed,
    string IntegerPart,
    string CentsPart,
    IReadOnlyList<ChunkStep> Chunks,
    string Output);

public record ChunkStep(string Chunk, int ScaleIndex, string ScaleWord, string ChunkWords);
