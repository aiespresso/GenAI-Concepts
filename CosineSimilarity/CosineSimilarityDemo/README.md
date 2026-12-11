# AI Espresso — Cosine Similarity Demo

[![Cosine Similarity — From Vector Angles to Text Similarity][hero-image]][cosine-video]

This project contains the C# sample code for
[Cosine Similarity — From Vector Angles to Text Similarity][https://youtu.be/E1zZfSWsuWI?si=DaRKKgrnAi4Affk3]
on [AI Espresso (@aiespresso)](https://www.youtube.com/@aiespresso).

Explore vector directions, dot products, and vector lengths with a small
.NET 10 Console app. Then compare a query with four helpdesk documents using
live text embeddings and an interactive HTML report.

## Requirements

- .NET 10 SDK
- A browser to open the generated HTML reports
- For the live Helpdesk mode, an OpenAI API key with access to the configured
  embedding model and available API usage, plus internet access to `https://api.openai.com`

The project uses `HttpClient` and `System.Text.Json` from .NET. It has no external
NuGet package dependencies. Model selection is in `appsettings.json`.

Open a terminal inside `CosineSimilarity/CosineSimilarityDemo`, the folder
containing `CosineSimilarityDemo.csproj`.

## 1. Run the small vector example offline

```powershell
dotnet run
```

The program runs `RunVectorDemo()` with the reference vector `a = (1, 0)`.

| Comparison vector b | Angle to a | Cosine similarity |
| --- | ---: | ---: |
| (2, 0) | 0° | 1.000 |
| (0, 1) | 90° | 0.000 |
| (-1, 0) | 180° | -1.000 |

`CosineSimilarity` multiplies matching components and adds the products to
calculate the dot product. It then divides by the product of the two vector
lengths. The method checks for matching dimensions and rejects empty or zero
vectors. It uses `Math.Clamp` to correct small floating-point overshoots at
-1 and 1.

This mode runs locally without an API key.

## 2. Run the live Helpdesk search

Set `OPENAI_API_KEY` in the environment of the terminal running the app.

```powershell
$env:OPENAI_API_KEY = "YOUR_API_KEY"
dotnet run -- --helpdesk
Invoke-Item .\helpdesk-live.html
```

On bash/zsh, set the key with `export OPENAI_API_KEY="YOUR_API_KEY"`, then run
`dotnet run -- --helpdesk` and open `helpdesk-live.html` in your browser.

The default query is `My laptop won't turn on.` The documents are:

| ID | Document text |
| --- | --- |
| A | A computer fails to start when the power button is pressed. |
| B | The best laptop sleeves for international travel. |
| C | How to reset your account password. |
| D | A guide to configuring wireless printers. |

Each live run:

1. Shows the documents containing the literal word `laptop` as a simple baseline.
2. Requests embeddings for all four documents in one batch.
3. Requests the query embedding separately, using the same model and settings.
4. Uses `CosineSimilarity` to compare every component of each query/document pair.
5. Sorts the documents by descending, unrounded cosine similarity score.
6. Displays the scores and angles, then writes `helpdesk-live.html`.

The terminal prints the report's absolute path. The file is written to the
terminal's current working directory and replaced on each successful live run.
Refresh an already-open report to view the new results.

Each run makes two Embeddings API requests and regenerates the document vectors.
The report records the model, dimension count, and UTC time of the run.

For the default query, A is the intended relevant document. Inspect the actual
scores and ranking from your run. Scores are displayed to three decimal places,
while angles are calculated from the unrounded scores.

## 3. Change the query and compare the ranking

In `Program.cs`, change `Query` to:

```csharp
private const string Query = "How do I protect my laptop while I go abroad?";
```

Run the live mode again, then reopen or refresh the report:

```powershell
dotnet run -- --helpdesk
Invoke-Item .\helpdesk-live.html
```

The travel-sleeve document B is now the intended relevant result. Compare its
score, angle, and position with the previous run. The four document texts stay
the same while the query changes.

Use the same embedding model and compatible settings for all compared vectors.
Matching dimension counts alone do not make vectors from different models
comparable. The program uses the actual array length when calculating scores.

## Read the visual report

Select A, B, C, or D to compare that document with the current query.

- The cyan arrow represents the query direction.
- The purple arrow represents the selected document direction.
- Both arrows are scaled to length 1, and the query points horizontally right.
- `acos(score)` gives the pair's angle in radians, which is converted to degrees.
- The gold segment shows the document arrow's signed projection onto the query
  direction. For unit arrows, its signed length equals the cosine score.
- A smaller query/document angle corresponds to a higher cosine score.

Each selection reconstructs an equivalent 2D plane that preserves the angle
between that query and document. The score was calculated from their complete
embedding vectors. Comparing two documents with each other requires their own
cosine calculation.

Scores provide a relative reading order for the query and this document set.
Read the original document to decide whether it addresses the problem.

## Optional offline report with fixed example scores

The package includes `helpdesk-example.html`, which can be opened directly.
To regenerate it, run:

```powershell
dotnet run -- --example
Invoke-Item .\helpdesk-example.html
```

This mode uses fixed scores from the original query, `My laptop won't turn on.`
Restore `Query` to that text before using `--example` if you changed it in the
live test. The program also reads `Query` when labeling the offline report.

| Document | Fixed score | Approximate angle to query |
| --- | ---: | ---: |
| A | 0.516 | 58.9° |
| B | 0.238 | 76.2° |
| C | 0.210 | 77.9° |
| D | 0.171 | 80.2° |

This mode makes no API requests. Its angles are approximate because the fixed
scores are rounded to three decimal places.

## Project files

| File | Purpose |
| --- | --- |
| `Program.cs` | Query, documents, command-line modes, API requests, cosine calculation, and ranking |
| `SimilarityReport.cs` | Converts scores to angles and writes the HTML report |
| `SimilarityReport.html` | Report template embedded in the compiled app at build time |
| `appsettings.json` | Embedding model configuration |
| `helpdesk-example.html` | Offline report using the fixed example scores |
| `assets/` | Hero images used by this README |

The generated reports contain HTML, CSS, SVG, and JavaScript and open directly
from disk.

## Troubleshooting

- Missing key. Set `OPENAI_API_KEY` in the terminal running the application.
  If you changed a persistent environment variable, reopen the terminal.
- Missing live report. Run `dotnet run -- --helpdesk` successfully first, then
  use the absolute path printed by the app.
- Unchanged browser view. Refresh the page after rerunning the program.
- Missing configuration. Keep `appsettings.json` in the project. The build copies
  it to the output directory.

## Related resources

- [Previous episode — Embeddings - From Text to Vector](https://youtu.be/ID4Flt5HvrA)
- [Previous C# sample](../../Embeddings/EmbeddingDemo)
- [OpenAI vector embeddings guide](https://developers.openai.com/api/docs/guides/embeddings)
- [Create embeddings API reference](https://developers.openai.com/api/reference/resources/embeddings/methods/create)

[hero-image]: ./assets/Cosine%20similarity_%20luminous%20vectors%20meet%20text.webp

<!-- TODO: Replace the cosine-video URL below with the published Cosine Similarity video URL. -->
<!-- Temporary placeholder supplied by the creator: the previous Embeddings video. -->
[cosine-video]: https://youtu.be/ID4Flt5HvrA
