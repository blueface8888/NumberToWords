using System.ComponentModel.DataAnnotations;
using NumberToWords.Services;

namespace NumberToWords.Models;

public class ConvertViewModel
{
    [StringLength(64)]
    public string? Input { get; set; }

    public string? Output { get; set; }

    public string? Error { get; set; }

    public ConversionTrace? Trace { get; set; }

    public string FormAction { get; set; } = "App";

    public bool ShowTrace { get; set; }
}
