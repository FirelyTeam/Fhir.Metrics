using System.Globalization;
using System.Linq;
using FluentAssertions;
using Xunit;

namespace Fhir.Metrics.Tests.Tests;

public class NestedTermsAndFactorsTests
{
    private const string Ucum = "http://unitsofmeasure.org";
    private static readonly IMetricService _service = FhirMetricService.Instance.Value;

    [Theory]
    [InlineData("mL/(kg.h)", "mL^1 kg^-1 h^-1")]
    [InlineData("mL/kg/h", "mL^1 kg^-1 h^-1")]
    [InlineData("mL/kg.h", "mL^1 kg^-1 h^1")]
    [InlineData("(mL)", "mL^1")]
    [InlineData("/(m.s)", "m^-1 s^-1")]
    [InlineData("m/(s/(kg/mol))", "m^1 s^-1 kg^1 mol^-1")]
    [InlineData("dyn.s/(cm5.m2)", "dyn^1 s^1 cm^-5 m^-2")]
    [InlineData("kg/(m.s2).K", "kg^1 m^-1 s^-2 K^1")]
    [InlineData("10.L/(min.m2)", "10^1 L^1 min^-1 m^-2")]
    [InlineData("mg/(8.h.kg)", "mg^1 8^-1 h^-1 kg^-1")]
    [InlineData("10*3/uL", "10*^3 uL^-1")]
    [InlineData("B[10.nV]", "B[10.nV]^1")]
    [InlineData("", "")]
    public void Parser_ReadsNestedTermsAndFactors(string expression, string expected)
    {
        string unaries = string.Join(" ", Parser.ToUnaryTokens(expression).Select(u => u.ToString()));

        unaries.Should().Be(expected);
    }

    [Theory]
    [InlineData("(m")]
    [InlineData("m)")]
    [InlineData("()")]
    [InlineData("m/()")]
    [InlineData("m/(s")]
    [InlineData("m(s)")]
    [InlineData("(m)(s)")]
    [InlineData("(m)2")]
    [InlineData("m/")]
    [InlineData("m..s")]
    [InlineData("m//s")]
    [InlineData(".m")]
    [InlineData("10+3/ul")]
    [InlineData("10-3.L")]
    [InlineData("g/12h")]
    [InlineData("0.L")]
    [InlineData("L/0")]
    [InlineData("79228162514264337593543950336.L")]
    public void Canonicalize_RejectsAnInvalidExpression(string unit)
    {
        _service.TryCanonicalize(("1", unit, Ucum), out var canonical).Should().BeFalse();

        canonical.Should().BeNull();
    }

    [Theory]
    [InlineData("mL/(kg.h)", "mL/kg/h")]
    [InlineData("mmol/(8.h.kg)", "mmol/8/h/kg")]
    [InlineData("g/(8.kg.h)", "g/kg/h/8")]
    [InlineData("L/(min.m2)", "L/min/m2")]
    [InlineData("cm[H2O]/(s.m)", "cm[H2O]/s/m")]
    [InlineData("((m/s)/s)", "m/s2")]
    [InlineData("mL/(kg.{body}.h)", "mL/kg/{body}/h")]
    [InlineData("/({cells}.h)", "/{cells}/h")]
    public void Canonicalize_ReadsATermInParentheses(string unit, string sameWithoutParentheses)
    {
        _service.TryCanonicalize(("3", unit, Ucum), out var canonical).Should().BeTrue();
        _service.TryCanonicalize(("3", sameWithoutParentheses, Ucum), out var expected).Should().BeTrue();

        canonical.Should().Be(expected);
    }

    [Theory]
    [InlineData("1", "10.L/min", "10", "L/min")]
    [InlineData("3", "12.h", "36", "h")]
    [InlineData("3", "2.5.m", "30", "m")]
    [InlineData("8", "m/4", "2", "m")]
    [InlineData("8", "m/(4.2)", "1", "m")]
    [InlineData("8", "m/4.2", "4", "m")]
    [InlineData("48", "mg/(24.h)", "2", "mg/h")]
    [InlineData("1", "10.L/(min.m2)", "10", "L/(min.m2)")]
    [InlineData("1", "100", "1", "10*2")]
    [InlineData("2", "mL/(kg.min)", "120", "mL/(kg.h)")]
    public void ConvertTo_AppliesANumberFactor(string value, string unit, string expectedValue, string targetUnit)
    {
        _service.TryConvertTo((value, unit, Ucum), targetUnit, out var converted).Should().BeTrue();

        decimal actual = decimal.Parse(converted!.Value.value, NumberStyles.Float, CultureInfo.InvariantCulture);
        decimal expected = decimal.Parse(expectedValue, CultureInfo.InvariantCulture);
        actual.Should().BeApproximately(expected, expected * 0.000000000001m);
        converted.Value.unit.Should().Be(targetUnit);
    }

    [Fact]
    public void ANumberFactor_IsNotPartOfTheCanonicalUnit()
    {
        _service.TryCanonicalize(("1", "10.L/min", Ucum), out var canonical).Should().BeTrue();

        canonical!.Value.unit.Should().Be("m3.s-1");
    }

    [Fact]
    public void Multiply_ReadsATermInParentheses()
    {
        _service.TryMultiply(("2", "mL/(kg.h)", Ucum), ("70", "kg", Ucum), out var product).Should().BeTrue();
        _service.TryCanonicalize(("140", "mL/h", Ucum), out var expected).Should().BeTrue();

        product!.Value.unit.Should().Be(expected!.Value.unit);
        decimal actual = decimal.Parse(product.Value.value, NumberStyles.Float, CultureInfo.InvariantCulture);
        decimal expectedValue = decimal.Parse(expected.Value.value, NumberStyles.Float, CultureInfo.InvariantCulture);
        actual.Should().BeApproximately(expectedValue, expectedValue * 0.000000000001m);
    }

    [Fact]
    public void Add_DoesNotCombineANestedTermWithAnotherDimension()
    {
        _service.TryAdd(("2", "mL/(kg.h)", Ucum), ("2", "mL/h", Ucum), out var sum).Should().BeFalse();

        sum.Should().BeNull();
    }
}
