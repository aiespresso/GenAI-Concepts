using System.Reflection;
using System.Text.Json;

/// <summary>Holds a document score and the corresponding query/document angle.</summary>
/// <param name="Id">The document ID used in the original Helpdesk example.</param>
/// <param name="Text">The document text.</param>
/// <param name="Score">The cosine similarity calculated from the complete embedding vectors.</param>
internal sealed record SimilarityResult(char Id, string Text, double Score)
{
    /// <summary>Gets the angle in degrees, derived from the cosine score.</summary>
    public double AngleDegrees => Math.Acos(Math.Clamp(Score, -1.0, 1.0)) * 180.0 / Math.PI;
}

/// <summary>Creates a self-contained HTML report with one angle diagram per selected document.</summary>
internal static class SimilarityReport
{
    /// <summary>Embeds scores into the bundled template and saves a report for offline viewing.</summary>
    /// <param name="query">The exact text used to generate the query embedding.</param>
    /// <param name="results">The documents ordered by descending, unrounded score.</param>
    /// <param name="source">A visible description of where the scores came from.</param>
    /// <param name="fileName">The output filename in the current working directory.</param>
    /// <returns>The absolute path to the report.</returns>
    public static async Task<string> WriteAsync(
        string query, SimilarityResult[] results, string source, string fileName)
    {
        Assembly assembly = typeof(SimilarityReport).Assembly;
        string resourceName = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith(".SimilarityReport.html", StringComparison.Ordinal));
        using Stream stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("The visual report template is missing.");
        using StreamReader reader = new(stream);
        string template = await reader.ReadToEndAsync();

        // Default JSON escaping keeps document text safe inside the HTML script element.
        string data = JsonSerializer.Serialize(new { query, results, source });
        string html = template.Replace("__REPORT_DATA__", data, StringComparison.Ordinal);
        string path = Path.GetFullPath(fileName);
        await File.WriteAllTextAsync(path, html);
        return path;
    }
}
