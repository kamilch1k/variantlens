using VariantLens.Core;

var tests = new (string Name, Action Run)[]
{
    ("Analyzer ships a strong, powered lift", AnalyzerShipsPoweredLift),
    ("Analyzer stops a harmful variant", AnalyzerStopsHarm),
    ("Sequential looks tighten alpha", SequentialLooksTightenAlpha),
    ("Underpowered tests continue", UnderpoweredTestsContinue)
};

var failed = 0;
foreach (var test in tests)
{
    try
    {
        test.Run();
        Console.WriteLine($"PASS {test.Name}");
    }
    catch (Exception ex)
    {
        failed++;
        Console.Error.WriteLine($"FAIL {test.Name}: {ex.Message}");
    }
}

return failed == 0 ? 0 : 1;

static void AnalyzerShipsPoweredLift()
{
    var report = new ExperimentAnalyzer().Analyze(new ExperimentRequest(
        "pricing-page-signup",
        new VariantInput("control", 70_000, 7_000, 105_000m),
        new[] { new VariantInput("clean-layout", 70_500, 7_620, 112_000m) },
        new ExperimentSettings(MinimumDetectableLift: 0.05, Looks: 1, MaxLooks: 1)));

    var comparison = report.Comparisons.Single();
    Assert.Equal(ExperimentDecision.Ship, report.Recommendation);
    Assert.Equal(ExperimentDecision.Ship, comparison.Decision);
    Assert.True(comparison.RelativeLift > 0.07, $"expected visible lift, got {comparison.RelativeLift}");
}

static void AnalyzerStopsHarm()
{
    var report = new ExperimentAnalyzer().Analyze(new ExperimentRequest(
        "checkout-flow",
        new VariantInput("control", 40_000, 4_800, 88_000m),
        new[] { new VariantInput("one-screen-checkout", 40_200, 4_250, 72_000m) },
        new ExperimentSettings(MinimumDetectableLift: 0.05)));

    Assert.Equal(ExperimentDecision.Stop, report.Recommendation);
    Assert.True(report.Guardrails.Any(item => item.Code == "revenue_drop"), "expected revenue guardrail");
}

static void SequentialLooksTightenAlpha()
{
    var firstLook = Statistics.SequentialAlpha(0.05, looks: 1, maxLooks: 4);
    var finalLook = Statistics.SequentialAlpha(0.05, looks: 4, maxLooks: 4);
    Assert.True(firstLook < finalLook, $"expected early alpha {firstLook} < final alpha {finalLook}");
    Assert.True(finalLook is > 0.049 and < 0.051, $"expected final alpha near 0.05, got {finalLook}");
}

static void UnderpoweredTestsContinue()
{
    var report = new ExperimentAnalyzer().Analyze(new ExperimentRequest(
        "small-landing-page-test",
        new VariantInput("control", 800, 80, 1_000m),
        new[] { new VariantInput("variant", 810, 92, 1_050m) },
        new ExperimentSettings(MinimumDetectableLift: 0.05, MinimumVisitorsPerArm: 500)));

    Assert.Equal(ExperimentDecision.Continue, report.Recommendation);
    Assert.True(report.Guardrails.Any(item => item.Code == "underpowered"), "expected underpowered guardrail");
}

static class Assert
{
    public static void True(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    public static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"expected {expected}, got {actual}");
        }
    }
}
