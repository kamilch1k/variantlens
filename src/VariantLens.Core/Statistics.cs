namespace VariantLens.Core;

public static class Statistics
{
    public static Interval WilsonInterval(int successes, int trials, double alpha)
    {
        if (trials <= 0)
        {
            return new Interval(0, 0);
        }

        var z = InverseNormal(1 - alpha / 2);
        var p = (double)successes / trials;
        var z2 = z * z;
        var denominator = 1 + z2 / trials;
        var center = (p + z2 / (2 * trials)) / denominator;
        var margin = z * Math.Sqrt((p * (1 - p) + z2 / (4 * trials)) / trials) / denominator;
        return new Interval(Round4(Math.Max(0, center - margin)), Round4(Math.Min(1, center + margin)));
    }

    public static Interval DifferenceInterval(double controlRate, int controlVisitors, double variantRate, int variantVisitors, double alpha)
    {
        var z = InverseNormal(1 - alpha / 2);
        var standardError = Math.Sqrt(
            controlRate * (1 - controlRate) / controlVisitors +
            variantRate * (1 - variantRate) / variantVisitors);
        var diff = variantRate - controlRate;
        return new Interval(Round4(diff - z * standardError), Round4(diff + z * standardError));
    }

    public static double TwoProportionZ(double controlRate, int controlVisitors, double variantRate, int variantVisitors)
    {
        var pooled = (controlRate * controlVisitors + variantRate * variantVisitors) / (controlVisitors + variantVisitors);
        var standardError = Math.Sqrt(pooled * (1 - pooled) * (1.0 / controlVisitors + 1.0 / variantVisitors));
        if (standardError == 0)
        {
            return 0;
        }
        return (variantRate - controlRate) / standardError;
    }

    public static double TwoSidedPValue(double zScore) =>
        Round6(2 * (1 - NormalCdf(Math.Abs(zScore))));

    public static int RequiredVisitorsPerArm(double baselineRate, double relativeLift, double alpha, double power)
    {
        var lift = Math.Max(0.001, relativeLift);
        var p1 = Math.Clamp(baselineRate, 0.001, 0.999);
        var p2 = Math.Clamp(p1 * (1 + lift), 0.001, 0.999);
        var effect = Math.Abs(p2 - p1);
        var zAlpha = InverseNormal(1 - alpha / 2);
        var zPower = InverseNormal(power);
        var pooled = (p1 + p2) / 2;
        var numerator = Math.Pow(
            zAlpha * Math.Sqrt(2 * pooled * (1 - pooled)) +
            zPower * Math.Sqrt(p1 * (1 - p1) + p2 * (1 - p2)),
            2);
        return (int)Math.Ceiling(numerator / (effect * effect));
    }

    public static double SequentialAlpha(double alpha, int looks, int maxLooks)
    {
        var safeLooks = Math.Max(1, looks);
        var safeMaxLooks = Math.Max(safeLooks, maxLooks);
        var informationFraction = safeLooks / (double)safeMaxLooks;
        var boundary = InverseNormal(1 - alpha / 2) / Math.Sqrt(informationFraction);
        return Round6(2 * (1 - NormalCdf(boundary)));
    }

    public static double NormalCdf(double value) =>
        0.5 * (1 + Erf(value / Math.Sqrt(2)));

    public static double InverseNormal(double probability)
    {
        if (probability <= 0 || probability >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(probability), "probability must be between 0 and 1");
        }

        var a = new[]
        {
            -3.969683028665376e+01,
            2.209460984245205e+02,
            -2.759285104469687e+02,
            1.383577518672690e+02,
            -3.066479806614716e+01,
            2.506628277459239e+00
        };
        var b = new[]
        {
            -5.447609879822406e+01,
            1.615858368580409e+02,
            -1.556989798598866e+02,
            6.680131188771972e+01,
            -1.328068155288572e+01
        };
        var c = new[]
        {
            -7.784894002430293e-03,
            -3.223964580411365e-01,
            -2.400758277161838e+00,
            -2.549732539343734e+00,
            4.374664141464968e+00,
            2.938163982698783e+00
        };
        var d = new[]
        {
            7.784695709041462e-03,
            3.224671290700398e-01,
            2.445134137142996e+00,
            3.754408661907416e+00
        };

        const double low = 0.02425;
        const double high = 1 - low;

        if (probability < low)
        {
            var q = Math.Sqrt(-2 * Math.Log(probability));
            return (((((c[0] * q + c[1]) * q + c[2]) * q + c[3]) * q + c[4]) * q + c[5]) /
                   ((((d[0] * q + d[1]) * q + d[2]) * q + d[3]) * q + 1);
        }

        if (probability > high)
        {
            var q = Math.Sqrt(-2 * Math.Log(1 - probability));
            return -(((((c[0] * q + c[1]) * q + c[2]) * q + c[3]) * q + c[4]) * q + c[5]) /
                    ((((d[0] * q + d[1]) * q + d[2]) * q + d[3]) * q + 1);
        }

        var centered = probability - 0.5;
        var r = centered * centered;
        return (((((a[0] * r + a[1]) * r + a[2]) * r + a[3]) * r + a[4]) * r + a[5]) * centered /
               (((((b[0] * r + b[1]) * r + b[2]) * r + b[3]) * r + b[4]) * r + 1);
    }

    public static double Round4(double value) => Math.Round(value, 4);

    public static double Round6(double value) => Math.Round(value, 6);

    private static double Erf(double x)
    {
        var sign = Math.Sign(x);
        x = Math.Abs(x);
        const double a1 = 0.254829592;
        const double a2 = -0.284496736;
        const double a3 = 1.421413741;
        const double a4 = -1.453152027;
        const double a5 = 1.061405429;
        const double p = 0.3275911;
        var t = 1.0 / (1.0 + p * x);
        var y = 1.0 - (((((a5 * t + a4) * t) + a3) * t + a2) * t + a1) * t * Math.Exp(-x * x);
        return sign * y;
    }
}
