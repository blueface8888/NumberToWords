using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using NumberToWords.Models;
using NumberToWords.Services;

namespace NumberToWords.Controllers;

public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;
    private readonly INumberToWordsConverter _converter;

    public HomeController(ILogger<HomeController> logger, INumberToWordsConverter converter)
    {
        _logger = logger;
        _converter = converter;
    }

    [HttpGet]
    public IActionResult App() => View(new ConvertViewModel
    {
        FormAction = nameof(App),
        ShowTrace = false,
    });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult App(ConvertViewModel model)
    {
        model.FormAction = nameof(App);
        model.ShowTrace = false;

        try { model.Output = _converter.Convert(model.Input ?? ""); }
        catch (ArgumentException ex) { model.Error = ex.Message; }

        return View(model);
    }

    [HttpGet]
    public IActionResult Advance() => View(new ConvertViewModel
    {
        FormAction = nameof(Advance),
        ShowTrace = true,
    });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Advance(ConvertViewModel model)
    {
        model.FormAction = nameof(Advance);
        model.ShowTrace = true;

        try
        {
            var trace = _converter.ConvertWithTrace(model.Input ?? "");
            model.Output = trace.Output;
            model.Trace = trace;
        }
        catch (ArgumentException ex)
        {
            model.Error = ex.Message;
        }

        return View(model);
    }

    public record ConvertRequest(string? Input, bool IncludeTrace);

    [HttpPost("api/convert")]
    [ValidateAntiForgeryToken]
    public IActionResult ConvertApi([FromBody] ConvertRequest req)
    {
        try
        {
            if (req.IncludeTrace)
            {
                var trace = _converter.ConvertWithTrace(req.Input ?? "");
                return Json(new { output = trace.Output, trace });
            }
            return Json(new { output = _converter.Convert(req.Input ?? "") });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
