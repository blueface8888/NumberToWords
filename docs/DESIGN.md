# Design notes

## Brief recap

> Input: `"123.45"` → Output: `"ONE HUNDRED AND TWENTY-THREE DOLLARS AND FORTY-FIVE CENTS"`

Deliver a web page with a server routine that performs this conversion, plus tests, documentation, and a test plan. C# preferable.

## Chosen approach

**ASP.NET Core 8 MVC** with a single injected service `INumberToWordsConverter` that implements a **stack-based chunking algorithm**:

1. **Cleanse** — strip commas and whitespace from the raw input.
2. **Split** on `.` into integer and cents parts. Validate digits, cap cents at 2 digits, require the integer to fit in `long`.
3. **Pad** the integer part so its length is a multiple of 3 (zero-padding on the left).
4. **Push** each 3-digit chunk onto a `Stack<(chunk, scaleIndex)>`, walking the padded string from right to left. This means the most-significant chunk is pushed last and therefore popped first — the natural reading order.
5. **Pop** and render each chunk: `OnesDK[hundredsDigit] + " HUNDRED"` plus a two-digit tail from `OnesDK` (< 20) or `TensDK` with an optional `-OnesDK` suffix. Append the scale word (`ScaleDK[scaleIndex]`: `""`, `THOUSAND`, `MILLION`, `BILLION`, `TRILLION`, `QUADRILLION`, `QUINTILLION`). Skip all-zero chunks.
6. **Suffix** with ` DOLLAR(S)`, and if cents are non-zero, ` AND {two-digit words} CENT(S)`. Singular `DOLLAR`/`CENT` iff the respective amount equals 1.
7. **Sign** — a single leading `-` is extracted before cleansing; if the absolute value is non-zero the output is prefixed with `NEGATIVE `. `-0.00` collapses to plain `ZERO DOLLARS`.

### Why a stack?

The conversion naturally flows most-significant → least-significant (we say "two hundred thirty-four million" before "one hundred twenty-three thousand"). The digits, however, arrive as a left-to-right character array, and the positional scale (thousand/million/…) depends on distance from the *right* end. Walking right-to-left lets us trivially compute each chunk's scale index as `chunkCount - 1 - leftOffset`, and a LIFO stack reverses that traversal back into reading order for free — no array reversal, no index arithmetic at emit time.

It also matches the user's algorithm description directly, and the LIFO gives the Advance page a clean pop-order trace for UI display.

### Two shared-partial pages ("user control")

`Views/Shared/_ConverterForm.cshtml` is the reusable input/result fragment consumed by both pages:

- **App** (`HomeController.App`) — traditional form submit. The controller calls `converter.Convert(input)` and re-renders the view with the result card.
- **Advance** (`HomeController.Advance`) — the same partial, but the form carries `data-async="true"`. `wwwroot/assets/scripts/numbertowords.js` intercepts submit, POSTs JSON to `/api/convert` (with `IncludeTrace: true`), and injects the result + per-chunk trace in place — no page reload. The MVC POST handler remains as a no-JavaScript fallback.

The `ShowTrace` boolean on `ConvertViewModel` is the only difference the partial sees, so the UI genuinely is shared while the backing service method (`Convert` vs `ConvertWithTrace`) and the submission flow (full-page vs AJAX) differ.

### Client-side input handling

The same script (`numbertowords.js`) also:

- **Sanitises keystrokes** — allows only digits, one decimal point, up to two digits after it, and a single leading `-`. Everything else is stripped on the `input` event, caret position preserved.
- **Autoformats thousands commas** on the integer portion as the user types.
- **Validates before submit** — runs a regex mirroring the server rules, shows an inline error if the input is bad, and skips the network call.

The server accepts commas/whitespace anyway, so the JS is strictly UX; turning JavaScript off leaves the traditional form flow intact.

## Alternatives considered (and why they were rejected)

### 1. Recursion over the whole number

A straightforward recursive `Convert(n)` that peels off the largest scale (`n / 1_000_000_000_000L`, recurse, emit "TRILLION", remainder, recurse, …).

- **Pros:** elegant, few lines.
- **Rejected because:** it obscures the chunking structure the brief rewards in its example format (grouped by thousands), it couples scale selection to hard-coded divisor constants, and it makes the per-chunk trace in the Advance page harder to surface. The stack version is more explicit without being longer.

### 2. A hand-rolled switch/if-ladder per digit position

Classic "if length == 1 then … else if length == 2 then … else if length == 3 then …" style.

- **Rejected because:** it doesn't scale past a few million without copy-paste, and the `long` ceiling (19 digits) would produce an unmanageable ladder. Two small dictionaries plus one loop handle the whole range.

### 3. Using `Humanizer` or another NuGet package

`Humanizer.NumberToWords()` would return "one hundred twenty-three" in one call.

- **Rejected because:** (a) the brief is an exercise whose point is the algorithm, (b) the required output format (ALL CAPS, explicit `AND`, `DOLLARS`/`CENTS` suffixes, hyphenation) doesn't match Humanizer's default, so a transformation layer would be needed anyway, and (c) taking a dependency for a 100-line problem is unjustified.

### 4. Parsing to `decimal` or `double` first

Converting the string to a numeric type before processing.

- **Rejected because:** `double` loses precision for large integers, `decimal` handles the range but the algorithm still operates on digit positions — parsing just forces a round-trip back to digits, with added risk of culture/locale parsing surprises. String-first is simpler and culture-neutral.

### 5. Client-side JS conversion

Doing the conversion in the browser.

- **Rejected because:** the brief explicitly asks for a server-side routine.

### 6. Minimal API (`MapPost("/convert", …)`) instead of MVC

- **Partly adopted:** the Advance page and external JSON consumers hit an MVC action at `POST /api/convert` returning `{ output, trace? }` (or `{ error }` on 400). MVC still hosts the App/Advance pages and the shared partial. A pure minimal-API solution was rejected for the UI layer because it would re-invent the view plumbing.

### 7. Full-page form submit on Advance

Keeping the Advance page as a traditional POST (like App) was the original shape.

- **Rejected because:** the Advance page's value is the per-chunk trace; a full-page round-trip made the flow feel heavy relative to the content. Intercepting with jQuery AJAX and injecting the result + trace in place tightened the UX. The server action is retained as a no-JS fallback; both paths go through the same service.

## Trade-offs in the current implementation

- **Grammatical singular/plural**. `ONE DOLLAR` and `ONE CENT` are singular; all other amounts are plural. Chosen to pair cleanly with negatives (`NEGATIVE ONE DOLLARS` read worse than `NEGATIVE ONE DOLLAR`).
- **Negative sign placement**. The `-` must be the single leading character (before commas/whitespace after cleansing). Any other placement is rejected. `-0.00` collapses to `ZERO DOLLARS` because "NEGATIVE ZERO" is not meaningful currency; non-zero values like `-0.05` keep the `NEGATIVE ZERO DOLLARS AND FIVE CENTS` form so the sign survives.
- **`long` ceiling (19 digits)**. `BigInteger` would extend the range indefinitely, but `ScaleDK` would need entries for sextillion+ and the input UX implies currency, where `long` is already overkill.
- **AJAX antiforgery via header**. The AJAX flow reads the `__RequestVerificationToken` from the form's hidden input and sends it as a `RequestVerificationToken` HTTP header — this is what ASP.NET Core's default antiforgery validator looks for on non-form requests. No second token is issued; the form tag helper's auto-inserted token is the single source.
- **`DefaultItemExcludes` in the web csproj**. Because the test project lives inside the web project folder, the Web SDK's default glob was pulling test files into the web build. The exclude keeps the two projects cleanly separate without restructuring the directory tree.

---

*Documentation authored by Claude and Tyrell Runez.*
