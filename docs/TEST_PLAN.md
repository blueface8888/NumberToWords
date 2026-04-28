# Test plan

## Scope

Validate that `NumberToWords.Services.NumberToWordsConverter` produces correct English-word output for every supported input shape, rejects every unsupported one, and that the two web pages (App, Advance) correctly surface the result and — on Advance — the per-chunk trace.

## Test pyramid

| Layer           | Tooling                           | Location                                   |
|-----------------|-----------------------------------|--------------------------------------------|
| Unit            | xUnit `[Theory]`/`[Fact]`         | `NumberToWords.Tests/NumberToWordsConverterTests.cs` |
| Manual web      | Browser or `curl`                 | see "Manual test cases" below              |
| Build / regression | `dotnet build` + `dotnet test` | CI or local                                |

## Running the tests

```bash
dotnet test NumberToWords.sln
```

Expected: **60 passed, 0 failed**.

Single test:

```bash
dotnet test --filter "FullyQualifiedName~Brief_Example_Matches_Exactly"
```

## Automated test coverage

`NumberToWordsConverterTests` covers:

### Brief example (1 test)
- `123.45` → exact literal from the brief.

### Value buckets (46 theory rows)
- **Zero / tiny:** `0`, `0.00`, `0.05`, `0.5`, `1`, `1.00`, `1.01`, `1.5`, `1.50`, `2.01`.
- **1–19 lookup edges:** `11`, `15`, `19`, `20`, `21`, `99`.
- **Hundreds:** `100`, `101`, `119`, `120`, `999`.
- **Thousands incl. skipped chunks:** `1000`, `1001`, `1100`, `10000`, `100000`.
- **Millions, billions, trillions incl. skipped middle chunks:** `1000000`, `1000500`, `1000000000`, `1000000000000`.
- **Cleansing:** `1,234`, ` 1,234 ` (whitespace + commas), `234,123,465.01` (full brief example 2, now ends in `ONE CENT` singular).
- **Cent normalisation:** `1.5` (single digit becomes tens), `1.50`.
- **Decimal handling:** `42` (no cents clause), `42.` (trailing dot, no cents clause).
- **Leading-zero stripping:** `007` → `SEVEN DOLLARS`.
- **Negatives:** `-1`, `-1.00`, `-1.50`, `-2`, `-0.05` (NEGATIVE kept), `-0.00` + `-0` (NEGATIVE suppressed), `-234,123,465.01`.

### Boundary (1 fact)
- `long.MaxValue` = `9223372036854775807` renders correctly up to the QUINTILLION scale.

### Rejection cases (11 theory rows)
- `null`, empty, whitespace-only.
- Non-numeric (`abc`).
- Two decimal points (`1.2.3`).
- More than 2 cent digits (`1.234`).
- Misplaced minus (`1-2`, `--5`, `5-`, `-` alone).
- Overflow (`9999999999999999999` — 19 nines, exceeds `long`).

All assert `ArgumentException`.

### Trace structure (3 facts)
- `ConvertWithTrace("234,123,465.01")` exposes cleansed/integer/cents fields and three chunk steps in pop order (`234/MILLION`, `123/THOUSAND`, `465/""`).
- `ConvertWithTrace("1000500")` records the middle-chunk skip (`001/MILLION`, `000/THOUSAND blank`, `500/""`) so the Advance UI can render it.
- `ConvertWithTrace("-1.50")` keeps the leading `-` in `Cleansed` while `IntegerPart` stays unsigned (`1`).

## Manual test cases (web UI)

| # | Page    | Input                 | Expected result / UI                                                                                                                                                       |
|---|---------|-----------------------|---------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| M1| App     | `123.45`              | Result card: `ONE HUNDRED AND TWENTY-THREE DOLLARS AND FORTY-FIVE CENTS`                                                                                                   |
| M2| App     | *(empty submit)*      | Red error alert: "Input is required."                                                                                                                                      |
| M3| App     | `abc`                 | Red error alert: "Input must be numeric."                                                                                                                                  |
| M4| App     | `1.234`               | Red error alert: "Cents must be at most 2 digits."                                                                                                                         |
| M5| App     | `234,123,465.01`      | Result card: `TWO HUNDRED AND THIRTY-FOUR MILLION ONE HUNDRED AND TWENTY-THREE THOUSAND FOUR HUNDRED AND SIXTY-FIVE DOLLARS AND ONE CENT`                                  |
| M6| Advance | `234,123,465.01`      | Same result card **plus** a "Conversion trace" card. DevTools Network tab shows exactly one `POST /api/convert` (JSON, 200), **no page navigation**.                       |
| M7| Advance | `1000500`             | Trace table shows `001 MILLION ONE`, `000 THOUSAND (skipped)`, `500 — FIVE HUNDRED`                                                                                        |
| M8| Nav     | Click "App", "Advance"| Both links route correctly; brand link returns to App                                                                                                                      |
| M9| Nav     | Direct `/`            | Redirects to `/Home/App` (default route)                                                                                                                                  |
| M10| App    | Type `1234567`        | Field visually autoformats to `1,234,567` as you type.                                                                                                                     |
| M11| App    | Type `abc$%`          | None of those characters enter the field (sanitiser blocks).                                                                                                               |
| M12| App    | Type `-1.50`          | Leading `-` is retained; result: `NEGATIVE ONE DOLLAR AND FIFTY CENTS`.                                                                                                     |

### Reproducing manual cases via curl

```bash
# GET the form first (needed for the antiforgery cookie + token)
curl -s -c cj.txt http://localhost:5023/Home/App > get.html
TOKEN=$(grep -oE 'name="__RequestVerificationToken"[^>]*value="[^"]+"' get.html \
        | head -1 | grep -oE 'value="[^"]+"' | sed 's/value="//; s/"$//')

# POST M1
curl -s -b cj.txt -X POST http://localhost:5023/Home/App \
  -d "Input=123.45&__RequestVerificationToken=${TOKEN}" \
  | grep "card-text fs-5"
```

## Exit criteria

- `dotnet build NumberToWords.sln` succeeds with 0 warnings, 0 errors.
- `dotnet test NumberToWords.sln` reports 60 passed.
- Manual cases M1–M12 observed to pass in a browser against `dotnet run` (or `./publish/NumberToWords.exe`).

---

*Documentation authored by Claude and Tyrell Runez.*
