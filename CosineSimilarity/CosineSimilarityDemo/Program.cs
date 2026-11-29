using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

/// <summary>Demonstrates cosine similarity with 2D vectors and helpdesk embeddings.</summary>
internal static class Program
{
    private const string Query = "How do I protect my laptop while I go abroad?";
    //"How do I protect my laptop while I go abroad?";//"My laptop won't turn on.";
    private static readonly string[] Documents =
    [
        "A computer fails to start when the power button is pressed.",
        "The best laptop sleeves for international travel.",
        "How to reset your account password.",
        "A guide to configuring wireless printers."
    ];

    /// <summary>Runs the offline examples or the live Helpdesk search.</summary>
    /// <param name="args">Pass --helpdesk for live embeddings or --example to visualize the supplied scores offline.</param>
    /// <returns>Zero on success, or one if the command or demo fails.</returns>
    private static async Task<int> Main(string[] args)
    {
        try
        {
            switch (args)
            {
                case []:
                    RunVectorDemo();
                    return 0;
                case ["--helpdesk"]:
                    await RunHelpdeskDemoAsync();
                    return 0;
                case ["--example"]:
                    double[] exampleScores = [0.516, 0.238, 0.210, 0.171];
                    await ShowResultsAsync(
                        Documents.Select((text, index) => new SimilarityResult(
                            (char)('A' + index), text,
                            exampleScores[index])).ToArray(),
                        "Supplied example scores, rounded to three decimals. Angles are approximate.",
                        "helpdesk-example.html");
                    return 0;
                default:
                    Console.Error.WriteLine("Usage: dotnet run [-- --helpdesk | --example]");
                    return 1;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
            or IOException or JsonException or InvalidOperationException or ArgumentException
            or KeyNotFoundException or FormatException)
        {
            Console.Error.WriteLine($"Demo could not finish: {ex.Message}");
            return 1;
        }
    }

    /// <summary>Compares a fixed vector with three hand-written vectors.</summary>
    private static void RunVectorDemo()
    {
        float[] a = [1, 0];
        (string Direction, float[] Vector)[] examples =
        [
            ("Same direction", [2, 0]),
            ("Perpendicular", [0, 1]),
            ("Opposite directions", [-1, 0])
        ];

        Console.WriteLine("Cosine similarity | Hand-written 2D vectors");
        Console.WriteLine("Reference vector a = (1, 0)\n");
        foreach (var (direction, b) in examples)
        {
            double score = CosineSimilarity(a, b);
            Console.WriteLine(FormattableString.Invariant(
                $"{direction,-20} | b = ({b[0],2}, {b[1]}) | cosine = {score,6:F3}"));
        }
    }

    /// <summary>Ranks the original four Helpdesk documents using live embeddings.</summary>
    private static async Task RunHelpdeskDemoAsync()
    {
        string settingsPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        AppSettings settings = JsonSerializer.Deserialize<AppSettings>(
            await File.ReadAllTextAsync(settingsPath))
            ?? throw new InvalidOperationException("Configuration is missing.");

        if (string.IsNullOrWhiteSpace(settings.EmbeddingModel))
            throw new InvalidOperationException("Set EmbeddingModel in appsettings.json.");

        string? apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Set the OPENAI_API_KEY environment variable.");

        Console.WriteLine($"Query: {Query}");
        Console.WriteLine("\nExact keyword filter: laptop");
        for (int i = 0; i < Documents.Length; i++)
        {
            if (Documents[i].Contains("laptop", StringComparison.OrdinalIgnoreCase))
                Console.WriteLine($"{(char)('A' + i)} | {Documents[i]}");
        }

        // Embed documents in one batch and the query separately, using the same model.
        using HttpClient http = new() { Timeout = TimeSpan.FromSeconds(60) };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        Console.WriteLine($"\nEmbedding model: {settings.EmbeddingModel}");
        float[][] documentVectors = await GenerateEmbeddingsAsync(
            http, settings.EmbeddingModel, Documents);
        float[] queryVector = (await GenerateEmbeddingsAsync(
            http, settings.EmbeddingModel, [Query]))[0];

        Console.WriteLine($"Vector dimensions: {queryVector.Length}");
        // Console.WriteLine($"Vector dimensions: {documentVectors[0].Length}");

        // Use the same helper from the 2D demo, then sort by the unrounded scores.
        SimilarityResult[] results = Documents.Select((text, index) => new SimilarityResult(
            (char)('A' + index), text,
            CosineSimilarity(queryVector, documentVectors[index]))).ToArray();

        await ShowResultsAsync(results,
            $"Live embeddings | {settings.EmbeddingModel} | {queryVector.Length} dimensions | {DateTimeOffset.UtcNow:O}",
            "helpdesk-live.html");
    }

    /// <summary>Shows each query/document angle and writes a visual report in the terminal's working directory.</summary>
    /// <param name="results">One cosine score for each document.</param>
    /// <param name="source">The origin of the scores displayed in the report.</param>
    /// <param name="fileName">The report filename in the current working directory.</param>
    private static async Task ShowResultsAsync(
        SimilarityResult[] results, string source, string fileName)
    {
        SimilarityResult[] ranked = results.OrderByDescending(result => result.Score).ToArray();
        Console.WriteLine($"\nQuery: {Query}");
        Console.WriteLine(source);
        Console.WriteLine("\nCosine | Angle to query | Document (highest score first)");
        foreach (var result in ranked)
            Console.WriteLine(FormattableString.Invariant(
                $"{result.Score:F3} | {result.AngleDegrees,6:F1} degrees | {result.Id} | {result.Text}"));

        string reportPath = await SimilarityReport.WriteAsync(Query, ranked, source, fileName);
        Console.WriteLine($"\nOpen this file in your browser:\n{reportPath}");
        Console.WriteLine("The report shows each query/document pair as unit arrows with the same angle.");
        Console.WriteLine("\nRead the original document to see whether it solves the problem.");
    }

    /// <summary>Calls the Embeddings API and restores vectors to input order using each index.</summary>
    /// <param name="http">The reusable HTTP client with bearer authentication.</param>
    /// <param name="model">The embedding model selected in configuration.</param>
    /// <param name="inputs">The nonempty texts to embed in one request.</param>
    /// <returns>One floating-point vector for each input text.</returns>
    private static async Task<float[][]> GenerateEmbeddingsAsync(
        HttpClient http, string model, string[] inputs)
    {
        using HttpResponseMessage response = await http.PostAsJsonAsync(
            "https://api.openai.com/v1/embeddings",
            new { model, input = inputs, encoding_format = "float" });

        response.EnsureSuccessStatusCode();
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement data = json.RootElement.GetProperty("data");
        if (data.GetArrayLength() != inputs.Length)
            throw new InvalidOperationException("Unexpected number of returned embeddings.");

        float[][] vectors = new float[inputs.Length][];
        foreach (JsonElement item in data.EnumerateArray())
        {
            int index = item.GetProperty("index").GetInt32();
            if (index < 0 || index >= inputs.Length || vectors[index] is not null)
                throw new InvalidOperationException("Invalid or duplicate embedding index.");

            vectors[index] = item.GetProperty("embedding").EnumerateArray()
                .Select(value => value.GetSingle()).ToArray();
        }

        if (vectors.Any(vector => vector is null || vector.Length == 0))
            throw new InvalidOperationException("An embedding is missing or empty.");

        return vectors;
    }

    /// <summary>Calculates cosine similarity using every component of both vectors.</summary>
    /// <param name="a">The first vector.</param>
    /// <param name="b">The second vector with the same number of components.</param>
    /// <returns>A score between -1 and 1.</returns>
    /// <exception cref="ArgumentException">The vectors have different dimensions, are empty, or have zero length.</exception>
    private static double CosineSimilarity(float[] a, float[] b)
    {
        if (a.Length == 0 || a.Length != b.Length)
            throw new ArgumentException("Vectors must have matching, nonzero dimensions.");

        double dot = 0;
        double squaredLengthA = 0;
        double squaredLengthB = 0;

        // Accumulate the dot product and both squared lengths in one pass.
        for (int i = 0; i < a.Length; i++)
        {
            dot += (double)a[i] * b[i];
            squaredLengthA += (double)a[i] * a[i];
            squaredLengthB += (double)b[i] * b[i];
        }

        if (squaredLengthA == 0 || squaredLengthB == 0)
            throw new ArgumentException("Cosine similarity requires nonzero vectors.");

        double lengthA = Math.Sqrt(squaredLengthA);
        double lengthB = Math.Sqrt(squaredLengthB);

        // Clamp only to correct floating-point drift at the endpoints.
        return Math.Clamp(dot / (lengthA * lengthB), -1.0, 1.0);
    }
}

/// <summary>Contains the model setting without storing an API key.</summary>
internal sealed class AppSettings
{
    /// <summary>Gets or sets the embedding model used for both documents and queries.</summary>
    public string EmbeddingModel { get; set; } = "";
}
