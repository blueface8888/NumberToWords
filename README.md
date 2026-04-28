# NumberToWords — public drop

This folder contains the NumberToWords deliverable: a self-hosted ASP.NET Core 8 web app that converts a numeric string into its English word form.

```
123.45  →  ONE HUNDRED AND TWENTY-THREE DOLLARS AND FORTY-FIVE CENTS
```

Supports grouping commas, up to 2 decimal places, grammatical singular/plural (`ONE DOLLAR`, `ONE CENT`), and a single leading `-` for negatives (refunds). The integer portion is accepted up to `long.MaxValue` (19 digits, QUINTILLION scale).

## What's in this drop

| Item                               | Purpose                                                                                      |
|------------------------------------|----------------------------------------------------------------------------------------------|
| `publish.zip`                      | **Framework-dependent** Windows build (~2 MB compressed / ~9 MB unzipped). Needs .NET 8 runtime. |
| `publish-selfcontained.zip`        | **Self-contained** Windows build (~41 MB compressed / ~100 MB unzipped). Runs on any 64-bit Windows machine — nothing to install. |
| `docs/`                            | Design rationale (`DESIGN.md`), test plan (`TEST_PLAN.md`), and an index (`README(public).md`). |
| `README(public).md`                | This file.                                                                                    |

**Zip password: `atj08`** (AES-256). Both archives are encrypted; recipients must supply the password when unzipping (Windows Explorer, 7-Zip, and WinRAR all prompt for it).

## Which zip should I pick?

- **Most people:** `publish-selfcontained.zip`. Download, unzip, run — no prerequisites.
- **Have .NET 8 already installed:** `publish.zip`. Smaller and extracts faster; `dotnet --list-runtimes` should show `Microsoft.AspNetCore.App 8.x`.

After unzipping, each bundle is self-documenting:

- `INSTRUCTIONS.txt` — plain-text quick start.
- `README(public).md` — markdown version of the same with tables and the JSON API reference.
- `run.ps1` — right-click → *Run with PowerShell* to start the server and open the browser.
- `NumberToWords.exe` — the server binary (double-clickable alternative).
- `tests/` — the test assembly, source, and a frozen log showing **60 passed, 0 failed**.

## How to run it (once unzipped)

1. Right-click `run.ps1` → *Run with PowerShell*. (If Windows blocks it: right-click → *Properties* → tick **Unblock** → OK.)
2. The server starts on `http://localhost:5023` and your default browser opens automatically.
3. Close the window or press **Ctrl+C** to stop.

## Where to start reading

If you want to **review the project**:

1. **`docs/DESIGN.md`** — algorithm, why a stack, six alternatives considered and rejected, and the current trade-offs.
2. **`docs/TEST_PLAN.md`** — automated coverage (60 xUnit tests) and 12 manual UI cases, with exit criteria.
3. Unzip one of the bundles and run it — the `tests/` folder lets you verify the claimed test outcome, either by reading the frozen log or (with the .NET 8 SDK) by executing `dotnet test NumberToWords.Tests.dll`.

If you just want to **use the app**: download a zip, unzip with password `atj08`, run `run.ps1`.

## Project scope at a glance

- **Stack-based chunking algorithm** in `Services/NumberToWordsConverter.cs`, driven by three small dictionaries (`OnesDK`, `TensDK`, `ScaleDK`).
- **Two MVC pages** sharing one input partial ("user control"): **App** uses a classic full-page submit; **Advance** uses jQuery AJAX against `POST /api/convert` and renders a per-chunk trace in place.
- **Client-side UX**: `wwwroot/assets/scripts/numbertowords.js` sanitises keystrokes, autoformats thousands commas, and runs client-side validation before submitting.
- **Antiforgery** on both MVC and JSON endpoints; the AJAX path sends the token as a `RequestVerificationToken` header.
- **60 xUnit tests** covering the brief's example, every digit-length bucket up to `long.MaxValue`, singular/plural, negatives, cleansing, skipped middle chunks, trace shape, and 11 invalid-input rejections.

---

*Documentation authored by Claude and Tyrell Runez.*
