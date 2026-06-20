namespace VariantLens.Core;

public enum ExperimentDecision
{
    Ship,
    Continue,
    Stop,
    Inconclusive
}

public sealed record ExperimentRequest(
    string Name,
    VariantInput Control,
    IReadOnlyList<VariantInput> Variants,
    ExperimentSettings? Settings = null);

public sealed record VariantInput(
    string Name,
    int Visitors,
    int Conversions,
    decimal Revenue = 0);

public sealed record ExperimentSettings(
    double Alpha = 0.05,
    double Power = 0.8,
    double MinimumDetectableLift = 0.05,
    int Looks = 1,
    int MaxLooks = 1,
    double MaxRevenueDrop = 0.03,
    int MinimumVisitorsPerArm = 500);

public sealed record ExperimentReport(
    string ReportId,
    string Name,
    DateTimeOffset CreatedAt,
    ExperimentSettings Settings,
    VariantReport Control,
    IReadOnlyList<ComparisonReport> Comparisons,
    IReadOnlyList<GuardrailFinding> Guardrails,
    ExperimentDecision Recommendation);

public sealed record VariantReport(
    string Name,
    int Visitors,
    int Conversions,
    decimal Revenue,
    double ConversionRate,
    Interval ConversionInterval,
    decimal RevenuePerVisitor);

public sealed record ComparisonReport(
    string Variant,
    double ConversionRate,
    double Difference,
    double RelativeLift,
    Interval DifferenceInterval,
    double ZScore,
    double PValue,
    double AdjustedAlpha,
    decimal RevenuePerVisitor,
    double RevenueLift,
    int RequiredVisitorsPerArm,
    double ObservedPowerRatio,
    ExperimentDecision Decision,
    string Summary);

public sealed record GuardrailFinding(
    string Code,
    string Severity,
    string Message);

public sealed record Interval(double Low, double High);
