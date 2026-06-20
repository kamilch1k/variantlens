using System.Security.Cryptography;
using System.Text;

namespace VariantLens.Core;

public sealed class ExperimentAnalyzer
{
    public ExperimentReport Analyze(ExperimentRequest request)
    {
        var errors = Validate(request);
        if (errors.Count > 0)
        {
            throw new ArgumentException(string.Join("; ", errors));
        }

        var settings = Normalize(request.Settings);
        var adjustedAlpha = Statistics.SequentialAlpha(settings.Alpha, settings.Looks, settings.MaxLooks);
        var control = ToReport(request.Control, settings.Alpha);
        var comparisons = request.Variants
            .Select(variant => Compare(control, variant, settings, adjustedAlpha))
            .ToArray();
        var guardrails = BuildGuardrails(control, request.Variants, comparisons, settings).ToArray();
        var recommendation = Recommend(comparisons, guardrails);

        return new ExperimentReport(
            StableId(request),
            request.Name,
            DateTimeOffset.UtcNow,
            settings,
            control,
            comparisons,
            guardrails,
            recommendation);
    }

    public static IReadOnlyList<string> Validate(ExperimentRequest request)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            errors.Add("name is required");
        }
        ValidateVariant(request.Control, "control", errors);
        if (request.Variants.Count == 0)
        {
            errors.Add("variants must not be empty");
        }
        foreach (var variant in request.Variants)
        {
            ValidateVariant(variant, $"variant {variant.Name}", errors);
        }
        return errors;
    }

    private static ExperimentSettings Normalize(ExperimentSettings? settings)
    {
        settings ??= new ExperimentSettings();
        return settings with
        {
            Alpha = Math.Clamp(settings.Alpha, 0.001, 0.2),
            Power = Math.Clamp(settings.Power, 0.5, 0.99),
            MinimumDetectableLift = Math.Clamp(settings.MinimumDetectableLift, 0.001, 5),
            Looks = Math.Max(1, settings.Looks),
            MaxLooks = Math.Max(Math.Max(1, settings.Looks), settings.MaxLooks),
            MaxRevenueDrop = Math.Clamp(settings.MaxRevenueDrop, 0, 1),
            MinimumVisitorsPerArm = Math.Max(1, settings.MinimumVisitorsPerArm)
        };
    }

    private static void ValidateVariant(VariantInput input, string label, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
        {
            errors.Add($"{label}.name is required");
        }
        if (input.Visitors <= 0)
        {
            errors.Add($"{label}.visitors must be positive");
        }
        if (input.Conversions < 0 || input.Conversions > input.Visitors)
        {
            errors.Add($"{label}.conversions must be between 0 and visitors");
        }
        if (input.Revenue < 0)
        {
            errors.Add($"{label}.revenue must be non-negative");
        }
    }

    private static VariantReport ToReport(VariantInput input, double alpha)
    {
        var conversionRate = (double)input.Conversions / input.Visitors;
        return new VariantReport(
            input.Name,
            input.Visitors,
            input.Conversions,
            input.Revenue,
            Statistics.Round4(conversionRate),
            Statistics.WilsonInterval(input.Conversions, input.Visitors, alpha),
            MoneyPerVisitor(input.Revenue, input.Visitors));
    }

    private static ComparisonReport Compare(
        VariantReport control,
        VariantInput variant,
        ExperimentSettings settings,
        double adjustedAlpha)
    {
        var variantReport = ToReport(variant, settings.Alpha);
        var z = Statistics.TwoProportionZ(
            control.ConversionRate,
            control.Visitors,
            variantReport.ConversionRate,
            variantReport.Visitors);
        var pValue = Statistics.TwoSidedPValue(z);
        var diff = variantReport.ConversionRate - control.ConversionRate;
        var relativeLift = control.ConversionRate == 0 ? 0 : diff / control.ConversionRate;
        var requiredVisitors = Statistics.RequiredVisitorsPerArm(
            control.ConversionRate,
            settings.MinimumDetectableLift,
            settings.Alpha,
            settings.Power);
        var observedPowerRatio = Statistics.Round4(Math.Min(1, Math.Min(control.Visitors, variantReport.Visitors) / (double)requiredVisitors));
        var revenueLift = control.RevenuePerVisitor == 0
            ? 0
            : (double)((variantReport.RevenuePerVisitor - control.RevenuePerVisitor) / control.RevenuePerVisitor);
        var decision = Decide(diff, pValue, adjustedAlpha, revenueLift, observedPowerRatio);

        return new ComparisonReport(
            variant.Name,
            variantReport.ConversionRate,
            Statistics.Round4(diff),
            Statistics.Round4(relativeLift),
            Statistics.DifferenceInterval(control.ConversionRate, control.Visitors, variantReport.ConversionRate, variantReport.Visitors, settings.Alpha),
            Statistics.Round4(z),
            pValue,
            adjustedAlpha,
            variantReport.RevenuePerVisitor,
            Statistics.Round4(revenueLift),
            requiredVisitors,
            observedPowerRatio,
            decision,
            Summarize(decision, relativeLift, pValue, adjustedAlpha, observedPowerRatio));
    }

    private static IEnumerable<GuardrailFinding> BuildGuardrails(
        VariantReport control,
        IReadOnlyList<VariantInput> variants,
        IReadOnlyList<ComparisonReport> comparisons,
        ExperimentSettings settings)
    {
        foreach (var comparison in comparisons.Where(item => item.ObservedPowerRatio < 0.8))
        {
            yield return new GuardrailFinding(
                "underpowered",
                "warning",
                $"{comparison.Variant} has {comparison.ObservedPowerRatio:P0} of the estimated sample size for the requested effect.");
        }

        foreach (var comparison in comparisons.Where(item => item.RevenueLift < -settings.MaxRevenueDrop))
        {
            yield return new GuardrailFinding(
                "revenue_drop",
                "critical",
                $"{comparison.Variant} drops revenue per visitor by {comparison.RevenueLift:P1}, beyond the {settings.MaxRevenueDrop:P1} guardrail.");
        }

        if (settings.Looks > 1)
        {
            yield return new GuardrailFinding(
                "sequential_peeking",
                "info",
                $"Adjusted alpha to {Statistics.SequentialAlpha(settings.Alpha, settings.Looks, settings.MaxLooks):P3} after look {settings.Looks}/{settings.MaxLooks}.");
        }

        var allArms = variants.Prepend(new VariantInput(control.Name, control.Visitors, control.Conversions, control.Revenue)).ToArray();
        var maxVisitors = allArms.Max(arm => arm.Visitors);
        var minVisitors = allArms.Min(arm => arm.Visitors);
        if (minVisitors > 0 && maxVisitors / (double)minVisitors > 1.15)
        {
            yield return new GuardrailFinding(
                "sample_ratio_mismatch",
                "warning",
                "Traffic allocation is imbalanced by more than 15%; check bucketing and experiment exposure logs.");
        }

        foreach (var arm in allArms.Where(arm => arm.Visitors < settings.MinimumVisitorsPerArm))
        {
            yield return new GuardrailFinding(
                "low_traffic",
                "warning",
                $"{arm.Name} has fewer than {settings.MinimumVisitorsPerArm} visitors.");
        }
    }

    private static ExperimentDecision Decide(
        double difference,
        double pValue,
        double adjustedAlpha,
        double revenueLift,
        double observedPowerRatio)
    {
        if (pValue <= adjustedAlpha && difference < 0)
        {
            return ExperimentDecision.Stop;
        }
        if (pValue <= adjustedAlpha && difference > 0 && revenueLift >= -0.03 && observedPowerRatio >= 0.8)
        {
            return ExperimentDecision.Ship;
        }
        if (observedPowerRatio < 0.8)
        {
            return ExperimentDecision.Continue;
        }
        return ExperimentDecision.Inconclusive;
    }

    private static ExperimentDecision Recommend(
        IReadOnlyList<ComparisonReport> comparisons,
        IReadOnlyList<GuardrailFinding> guardrails)
    {
        if (guardrails.Any(finding => finding.Severity == "critical") ||
            comparisons.Any(comparison => comparison.Decision == ExperimentDecision.Stop))
        {
            return ExperimentDecision.Stop;
        }
        if (comparisons.Any(comparison => comparison.Decision == ExperimentDecision.Ship))
        {
            return ExperimentDecision.Ship;
        }
        if (comparisons.Any(comparison => comparison.Decision == ExperimentDecision.Continue))
        {
            return ExperimentDecision.Continue;
        }
        return ExperimentDecision.Inconclusive;
    }

    private static string Summarize(
        ExperimentDecision decision,
        double relativeLift,
        double pValue,
        double adjustedAlpha,
        double observedPowerRatio) =>
        decision switch
        {
            ExperimentDecision.Ship => $"Lift is {relativeLift:P1} with p={pValue:0.####}, below adjusted alpha {adjustedAlpha:0.####}.",
            ExperimentDecision.Stop => $"Variant is statistically harmful with p={pValue:0.####}.",
            ExperimentDecision.Continue => $"Keep running: observed sample is {observedPowerRatio:P0} of the estimated requirement.",
            _ => $"No clear decision: p={pValue:0.####}, adjusted alpha={adjustedAlpha:0.####}."
        };

    private static decimal MoneyPerVisitor(decimal revenue, int visitors) =>
        visitors == 0 ? 0 : Math.Round(revenue / visitors, 4);

    private static string StableId(ExperimentRequest request)
    {
        var payload = $"{request.Name}|{request.Control.Name}|{request.Control.Visitors}|{request.Control.Conversions}|{string.Join('|', request.Variants.Select(v => $"{v.Name}:{v.Visitors}:{v.Conversions}:{v.Revenue}"))}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash)[..12].ToLowerInvariant();
    }
}
