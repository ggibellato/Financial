# Google Finance selectors

What to do when Google changes its page and the price, name or time can't be read.

Change only `GoogleFinanceSelectors.cs`: it holds every class name, `jsname` and pattern. `GoogleFinance.cs` and
`GoogleFinanceParsing.cs` normally stay as they are.

## 1. Find what broke

Run the live tests from a normal connection. Google blocks GitHub's machines, so they fail in the nightly run:

```powershell
dotnet test src/Tests/Financial.WebPageParser.Tests --filter "FullyQualifiedName~GoogleFinanceVerificationTests"
```

| Error | Cause | Change |
|---|---|---|
| "answered with its verification page" (`GoogleVerificationRequiredException`) | Google sent the request to `/sgsync` | Nothing: not a selector problem. Prices come from the fallback provider |
| "main data node not found" | The main container changed | `MainContainer.PrimaryClass`, or `PriceJsName` |
| "Asset name not found" | The name element changed | `AssetName.PrimaryClass` |
| "Price not found" | The price element changed | `Price.PrimaryJsName` and `MainContainer.PriceJsName` |
| Every value fails | A major redesign, or a new address | Check the address in `GoogleFinance.cs`, then update one selector at a time, testing after each |
| No error, but the quote time is always now | The time element changed | `Timestamp.PrimaryClass`, then `DatePattern`. Only the verifier shows this |
| Wrong values | The structure around them changed | Check the parent and child elements |

`GoogleFinanceVerifier.VerifyMultipleUrls()` gives more detail. For each test address it prints the values and which
strategy found each one, for example `Price: Strategy 1: PrimaryJsName` or `Price: FAILED: No strategy worked`.
Nothing in the app calls it: call it from a small console program or LINQPad. Run the live tests first, because the verifier
doesn't recognise Google's verification page and reports it as a selector failure.

## 2. Find the new selector

1. Open the failing address, for example `https://www.google.com/finance/quote/BBAS3:BVMF`.
2. Right-click the element and choose Inspect.
3. Prefer `jsname` (rarely changes), then `id` (rarely present), then `class` (changes more often).

Current structure:

```html
<div class="KycIzb">
    <div class="YTGvuc">
        <div class="gO24Ff">Banco do Brasil SA</div>            <!-- name -->
    </div>
    <div class="N6SYTe">
        <span jsname="Pdsbrc"><span>R$19.17</span></span>       <!-- price -->
    </div>
    <div class="jZZ2de">Jun 5, 10:44:17 PM UTC-3 · BRL</div>    <!-- time -->
</div>
```

## 3. Update and test

Change the constant. To accept the old and the new `jsname` during a transition, add the new one to
`Price.AlternativeJsNames` and `MainContainer.AlternativePriceJsNames`.

Then run the live tests again and the whole project (`dotnet test src/Tests/Financial.WebPageParser.Tests`). The live tests
cover only Brazil and the US, so check by hand the UK (`BP:LON`) and a cryptocurrency, which uses another address,
`/finance/beta/quote/BTC-GBP`, with the same selectors. If only one of the two addresses breaks, give each its own selectors.

## How each value is found

Each value has several strategies, from the most specific to the most general:

| Value | 1 | 2 | 3 |
|---|---|---|---|
| Main container | `MainContainer.PrimaryClass` | Find the price by `jsname`, then go up to the element that holds the name | The `<main>` tag |
| Name | `AssetName.PrimaryClass` | First `div` inside `AssetName.ContainerClass` | Text of 6 to 99 characters in the first 10 `div`s |
| Price | `Price.PrimaryJsName`, then the alternatives | First `span` inside `Price.ContainerClass` | `Price.PricePattern` |
| Time | `Timestamp.PrimaryClass` | `Timestamp.DatePattern` | Empty: the current time is used |
