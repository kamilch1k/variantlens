using System.Text.Json;
using System.Text.Json.Serialization;
using VariantLens.Core;

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
});

var app = builder.Build();
var analyzer = new ExperimentAnalyzer();
var reports = new Dictionary<string, ExperimentReport>(StringComparer.OrdinalIgnoreCase);

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "variantlens" }));

app.MapGet("/api/sample/signup", () => Results.Ok(SampleData.SignupExperiment()));

app.MapGet("/api/sample/revenue-risk", () => Results.Ok(SampleData.RevenueRiskExperiment()));

app.MapGet("/api/reports", () =>
{
    var summaries = reports.Values
        .OrderByDescending(report => report.CreatedAt)
        .Select(report => new
        {
            report.ReportId,
            report.Name,
            report.CreatedAt,
            report.Recommendation,
            variants = report.Comparisons.Count,
            criticalGuardrails = report.Guardrails.Count(finding => finding.Severity == "critical")
        });
    return Results.Ok(summaries);
});

app.MapGet("/api/reports/{reportId}", (string reportId) =>
    reports.TryGetValue(reportId, out var report)
        ? Results.Ok(report)
        : Results.NotFound(new { error = "report not found" }));

app.MapPost("/api/analyze", (ExperimentRequest request) =>
{
    var validation = ExperimentAnalyzer.Validate(request);
    if (validation.Count > 0)
    {
        return Results.BadRequest(new { errors = validation });
    }

    var report = analyzer.Analyze(request);
    reports[report.ReportId] = report;

    var status = report.Recommendation == ExperimentDecision.Stop
        ? StatusCodes.Status422UnprocessableEntity
        : StatusCodes.Status200OK;
    return Results.Json(
        report,
        statusCode: status,
        options: new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
        });
});

app.Run();

internal static class SampleData
{
    public static ExperimentRequest SignupExperiment() => new(
        "pricing-page-signup",
        new VariantInput("control", 70_000, 7_000, 105_000m),
        new[]
        {
            new VariantInput("clean-layout", 70_500, 7_620, 112_000m),
            new VariantInput("dense-copy", 69_800, 6_880, 101_500m)
        },
        new ExperimentSettings(
            Alpha: 0.05,
            Power: 0.8,
            MinimumDetectableLift: 0.05,
            Looks: 1,
            MaxLooks: 3,
            MaxRevenueDrop: 0.03,
            MinimumVisitorsPerArm: 1_000));

    public static ExperimentRequest RevenueRiskExperiment() => new(
        "checkout-one-screen-flow",
        new VariantInput("control", 40_000, 4_800, 88_000m),
        new[]
        {
            new VariantInput("one-screen-checkout", 40_200, 4_250, 72_000m)
        },
        new ExperimentSettings(
            Alpha: 0.05,
            Power: 0.8,
            MinimumDetectableLift: 0.05,
            Looks: 2,
            MaxLooks: 4,
            MaxRevenueDrop: 0.03,
            MinimumVisitorsPerArm: 1_000));
}
