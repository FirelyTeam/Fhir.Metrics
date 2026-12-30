using System;
using FluentAssertions;
using Xunit;

namespace Fhir.Metrics.Tests.Tests;

public class FhirMetricServiceTests
{
    private static readonly IMetricService _service = FhirMetricService.Instance.Value;

    [Theory]
    [InlineData("1", "m", "http://unitsofmeasure.org", "1", "m", "http://unitsofmeasure.org")]
    [InlineData("1", "km", "http://unitsofmeasure.org", "1000", "m", "http://unitsofmeasure.org")]
    [InlineData("1", "[in_i]", "http://unitsofmeasure.org", "0.0254", "m", "http://unitsofmeasure.org")]
    [InlineData("-80", "cm", "http://unitsofmeasure.org", "-0.8", "m", "http://unitsofmeasure.org")]
    public void MetricService_CanonicalReduction_ShouldReturnCorrectReduction(string value1, string unit1, string codesystem1,
        string value2, string unit2, string codesystem2)
    {
        var quantity1 = (value1, unit1, codesystem1);

        _ = _service.TryCanonicalize(quantity1, out var canonical);

        canonical.Should().NotBeNull();
        canonical!.Value.value.Should().Be(value2);
        canonical.Value.unit.Should().Be(unit2);
        canonical.Value.codesystem.Should().Be(codesystem2);
    }

    [Fact]
    public void MetricService_CanonicalReduction_ShouldReturnNullForInvalidInput()
    {
        var quantity1 = ("1", "blub", "http://unitsofmeasure.org");

        var _ = _service.TryCanonicalize(quantity1, out var canonical);

        canonical.Should().BeNull();
    }

    [Theory]
    [InlineData("1", "m", "http://unitsofmeasure.org", "1", "m", "http://unitsofmeasure.org", "1", "1", "http://unitsofmeasure.org")]
    [InlineData("1", "m2", "http://unitsofmeasure.org", "1", "m", "http://unitsofmeasure.org", "1", "m", "http://unitsofmeasure.org")]
    [InlineData("1", "[in_i]", "http://unitsofmeasure.org", "1", "m", "http://unitsofmeasure.org", "0.0254", "1", "http://unitsofmeasure.org")]
    [InlineData("6", "m", "http://unitsofmeasure.org", "2", "m", "http://unitsofmeasure.org", "3", "1", "http://unitsofmeasure.org")]
    [InlineData("6", "1", "http://unitsofmeasure.org", "2", "1", "http://unitsofmeasure.org", "3", "1", "http://unitsofmeasure.org")]
    [InlineData("6", "g", "http://unitsofmeasure.org", "2", "{dose}", "http://unitsofmeasure.org", "3", "g", "http://unitsofmeasure.org")]
    public void MetricService_Divide_ShouldReturnCorrectDivision(string value1, string unit1, string codesystem1,
        string value2, string unit2, string codesystem2, string value3, string unit3, string codesystem3)
    {
        var quantity1 = (value1, unit1, codesystem1);
        var quantity2 = (value2, unit2, codesystem2);

        var _ = _service.TryDivide(quantity1, quantity2, out var result);

        result.Should().NotBeNull();
        result!.Value.value.Should().Be(value3);
        result.Value.unit.Should().Be(unit3);
        result.Value.codesystem.Should().Be(codesystem3);
    }

    [Fact]
    public void MetricService_Divide_ShouldReturnNullForInvalidInput()
    {
        var quantity1 = ("1", "blub", "http://unitsofmeasure.org");
        var quantity2 = ("1", "m", "http://unitsofmeasure.org");

        var _ = _service.TryDivide(quantity1, quantity2, out var result);

        result.Should().BeNull();
    }

    [Theory]
    [InlineData("1", "m", "http://unitsofmeasure.org", "1", "m", "http://unitsofmeasure.org", "1", "m2", "http://unitsofmeasure.org")]
    [InlineData("1", "m2", "http://unitsofmeasure.org", "1", "m", "http://unitsofmeasure.org", "1", "m3", "http://unitsofmeasure.org")]
    [InlineData("1", "[in_i]", "http://unitsofmeasure.org", "1", "m", "http://unitsofmeasure.org", "0.0254", "m2", "http://unitsofmeasure.org")]
    [InlineData("1000", "m", "http://unitsofmeasure.org", "1", "km", "http://unitsofmeasure.org", "1000000", "m2", "http://unitsofmeasure.org")]
    public void MetricService_Multiply_ShouldReturnCorrectMultiplication(string value1, string unit1, string codesystem1,
        string value2, string unit2, string codesystem2, string value3, string unit3, string codesystem3)
    {
        var quantity1 = (value1, unit1, codesystem1);
        var quantity2 = (value2, unit2, codesystem2);

        var _ = _service.TryMultiply(quantity1, quantity2, out var result);

        result.Should().NotBeNull();
        result!.Value.value.Should().Be(value3);
        result.Value.unit.Should().Be(unit3);
        result.Value.codesystem.Should().Be(codesystem3);
    }

    [Fact]
    public void MetricService_Multiply_ShouldReturnNullForInvalidInput()
    {
        var quantity1 = ("1", "blub", "http://unitsofmeasure.org");
        var quantity2 = ("1", "m", "http://unitsofmeasure.org");

        var _ = _service.TryMultiply(quantity1, quantity2, out var result);

        result.Should().BeNull();
    }
    
    [Theory]
    [InlineData("1", "m", "http://unitsofmeasure.org", "1", "m", "http://unitsofmeasure.org", 0)]
    [InlineData("1", "m", "http://unitsofmeasure.org", "2", "m", "http://unitsofmeasure.org", -1)]
    [InlineData("2", "m", "http://unitsofmeasure.org", "1", "m", "http://unitsofmeasure.org", 1)]
    [InlineData("1", "m", "http://unitsofmeasure.org", "1", "km", "http://unitsofmeasure.org", -1)]
    [InlineData("1", "m", "http://unitsofmeasure.org", "10", "[in_i]", "http://unitsofmeasure.org", 1)]
    public void MetricService_Compare_ShouldReturnCorrectComparison(string value1, string unit1, string codesystem1,
        string value2, string unit2, string codesystem2, int result)
    {
        var quantity1 = (value1, unit1, codesystem1);
        var quantity2 = (value2, unit2, codesystem2);

        _ = _service.TryCompare(quantity1, quantity2, out var comparison);

        comparison.Should().NotBeNull();

        _ = result switch
        {
            -1 => comparison.Should().BeLessThan(0),
            0 => comparison.Should().Be(0),
            1 => comparison.Should().BeGreaterThan(0),
            _ => throw new ArgumentOutOfRangeException()
        };
    }
    
    [Theory]
    [InlineData("1", "g", "1000", "mg", 0)]
    [InlineData("1", "g", "1.0", "g", 0)]
    [InlineData("1", "mg/dL", "10", "mg/L", 0)]
    [InlineData("2000", "kcal", "8368", "kJ", 0)]
    [InlineData("-5", "g", "-1", "g", -1)]
    [InlineData("-1", "g", "-5", "g", 1)]
    [InlineData("-1", "g", "1", "mg", -1)]
    [InlineData("1", "mg", "-1", "g", 1)]
    [InlineData("0", "g", "0.0", "mg", 0)]
    [InlineData("0", "g", "1", "mg", -1)]
    [InlineData("0", "g", "-1", "mg", 1)]
    [InlineData("1", "kg", "999", "g", 1)]
    [InlineData("1", "kg", "1001", "g", -1)]
    [InlineData("9", "g", "10", "g", -1)]
    [InlineData("0.25", "mg/d", "125", "ug/d", 1)]
    [InlineData("5", "uL", "0.002", "mL", 1)]
    [InlineData("2", "mL/h", "40", "mL/d", 1)]
    [InlineData("90", "mg/kg/d", "2", "mg/kg/h", 1)]
    [InlineData("0.0000000028935185185185185185", "g.s-1", "0.125", "mg/d", 1)]
    [InlineData("60", "/min", "1", "Hz", 0)]
    [InlineData("1", "Hz", "60", "/min", 0)]
    [InlineData("1", "mmol/mmol", "100", "%", 0)]
    [InlineData("1", "umol/mol", "1", "[ppm]", 0)]
    [InlineData("24", "ug/h", "0.576", "mg/d", 0)]
    [InlineData("90", "mg/kg/d", "3.75", "mg/kg/h", 0)]
    [InlineData("1", "L/min", "60", "L/h", 0)]
    [InlineData("1", "a", "12", "mo", 0)]
    [InlineData("1", "g", "1000.000001", "mg", -1)]
    [InlineData("1000.000001", "mg", "1", "g", 1)]
    [InlineData("60.000001", "/min", "1", "Hz", 1)]
    public void MetricService_Compare_ComparesTheValuesInTheSameUnit(string value1, string unit1, string value2, string unit2, int expected)
    {
        const string ucum = "http://unitsofmeasure.org";

        var compared = _service.TryCompare((value1, unit1, ucum), (value2, unit2, ucum), out var comparison);

        compared.Should().BeTrue();
        comparison.Should().Be(expected);
    }

    [Theory]
    [InlineData("1", "g", "1", "mL")]
    [InlineData("8", "mmol/L", "100", "mg/dL")]
    [InlineData("1", "cm", "1", "cm2")]
    public void MetricService_Compare_FailsForDifferentDimensions(string value1, string unit1, string value2, string unit2)
    {
        const string ucum = "http://unitsofmeasure.org";

        var compared = _service.TryCompare((value1, unit1, ucum), (value2, unit2, ucum), out var comparison);

        compared.Should().BeFalse();
        comparison.Should().BeNull();
    }

    [Fact]
    public void MetricService_Compare_ShouldReturnNullForInvalidInput()
    {
        var quantity1 = ("1", "blub", "http://unitsofmeasure.org");
        var quantity2 = ("1", "m", "http://unitsofmeasure.org");

        var _ = _service.TryCompare(quantity1, quantity2, out var comparison);

        comparison.Should().BeNull();
    }
    
    // [Fact] This test should work in the new implementation, but not in the old one
    // public void MetricService_Compare_ShouldReturnCorrectForNonUcumCompare()
    // {
    //     var quantity1 = ("1", "blub", "vlorg.org");
    //     var quantity2 = ("1", "blub", "vlorg.org");
    //
    //     var _ = _service.TryCompare(quantity1, quantity2, out var comparison);
    //
    //     comparison.Should().NotBeNull();
    //     comparison.Should().Be(0);
    // }

    [Theory]
    [InlineData("1000", "m", "http://unitsofmeasure.org", "km", "1")]
    [InlineData("1", "m", "http://unitsofmeasure.org", "m", "1")]
    [InlineData("0.0254", "m", "http://unitsofmeasure.org", "[in_i]", "1")]
    public void MetricService_ConvertTo_ShouldReturnCorrectConversion(string value, string unit, string codesystem, string targetUnit, string expectedValue)
    {
        var quantity = (value, unit, codesystem);

        _ = _service.TryConvertTo(quantity, targetUnit, out var converted);

        converted.Should().NotBeNull();
        decimal.Parse(converted!.Value.value, System.Globalization.CultureInfo.InvariantCulture)
            .Should().BeApproximately(decimal.Parse(expectedValue, System.Globalization.CultureInfo.InvariantCulture), 0.000001m);
        converted.Value.unit.Should().Be(targetUnit);
        converted.Value.codesystem.Should().Be(codesystem);
    }

    [Theory]
    [InlineData("1", "a", "mo", "12")]
    [InlineData("3", "a", "mo", "36")]
    [InlineData("1", "mo", "d", "30.4375")]
    [InlineData("1", "/min", "/h", "60")]
    [InlineData("7", "/d", "/wk", "49")]
    [InlineData("3", "km/h", "m/h", "3000")]
    [InlineData("1", "m/s", "km/h", "3.6")]
    [InlineData("7", "mL/min/m2", "L/h/m2", "0.42")]
    [InlineData("98.6", "[in_i]", "cm", "250.444")]
    [InlineData("1", "m3", "L", "1000")]
    [InlineData("0", "/min", "/h", "0")]
    [InlineData("123456789.123456789", "kg", "g", "123456789123.456789")]
    [InlineData("1.23456789012345678901234567", "m", "cm", "123.456789012345678901234567")]
    public void MetricService_ConvertTo_ShouldBeExact(string value, string unit, string targetUnit, string expectedValue)
    {
        _ = _service.TryConvertTo((value, unit, "http://unitsofmeasure.org"), targetUnit, out var converted);

        converted.Should().NotBeNull();
        converted!.Value.value.Should().Be(expectedValue);
    }

    [Theory]
    [InlineData("1", "[h]", "0.00000000000000000000662607550")] // lost all but 5 digits when powers were doubles
    [InlineData("1", "b", "0.0000000000000000000000000001")]    // was 0
    public void MetricService_CanonicalReduction_ShouldKeepSmallValues(string value, string unit, string expectedValue)
    {
        _ = _service.TryCanonicalize((value, unit, "http://unitsofmeasure.org"), out var canonical);

        canonical.Should().NotBeNull();
        decimal.Parse(canonical!.Value.value, System.Globalization.CultureInfo.InvariantCulture)
            .Should().Be(decimal.Parse(expectedValue, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void MetricService_ConvertTo_ShouldReturnFalseForIncompatibleUnits()
    {
        var quantity = ("1", "m", "http://unitsofmeasure.org");

        _ = _service.TryConvertTo(quantity, "g", out var converted);

        converted.Should().BeNull();
    }

    [Theory]
    [InlineData("1", "m", "http://unitsofmeasure.org", "1", "m", "http://unitsofmeasure.org", "2", "m")]
    [InlineData("1", "km", "http://unitsofmeasure.org", "1", "m", "http://unitsofmeasure.org", "1001", "m")]
    [InlineData("500", "m", "http://unitsofmeasure.org", "500", "m", "http://unitsofmeasure.org", "1000", "m")]
    public void MetricService_Add_ShouldReturnCorrectSum(string value1, string unit1, string codesystem1,
        string value2, string unit2, string codesystem2, string expectedValue, string expectedUnit)
    {
        var quantity1 = (value1, unit1, codesystem1);
        var quantity2 = (value2, unit2, codesystem2);

        _ = _service.TryAdd(quantity1, quantity2, out var result);

        result.Should().NotBeNull();
        decimal.Parse(result!.Value.value, System.Globalization.CultureInfo.InvariantCulture)
            .Should().BeApproximately(decimal.Parse(expectedValue, System.Globalization.CultureInfo.InvariantCulture), 0.000001m);
        result.Value.unit.Should().Be(expectedUnit);
    }

    [Fact]
    public void MetricService_Add_ShouldReturnNullForIncompatibleUnits()
    {
        var quantity1 = ("1", "m", "http://unitsofmeasure.org");
        var quantity2 = ("1", "g", "http://unitsofmeasure.org");

        _ = _service.TryAdd(quantity1, quantity2, out var result);

        result.Should().BeNull();
    }

    [Theory]
    [InlineData("3", "m", "http://unitsofmeasure.org", "1", "m", "http://unitsofmeasure.org", "2", "m")]
    [InlineData("1", "km", "http://unitsofmeasure.org", "1", "m", "http://unitsofmeasure.org", "999", "m")]
    public void MetricService_Subtract_ShouldReturnCorrectDifference(string value1, string unit1, string codesystem1,
        string value2, string unit2, string codesystem2, string expectedValue, string expectedUnit)
    {
        var quantity1 = (value1, unit1, codesystem1);
        var quantity2 = (value2, unit2, codesystem2);

        _ = _service.TrySubtract(quantity1, quantity2, out var result);

        result.Should().NotBeNull();
        decimal.Parse(result!.Value.value, System.Globalization.CultureInfo.InvariantCulture)
            .Should().BeApproximately(decimal.Parse(expectedValue, System.Globalization.CultureInfo.InvariantCulture), 0.000001m);
        result.Value.unit.Should().Be(expectedUnit);
    }

    [Fact]
    public void MetricService_Subtract_ShouldReturnNullForIncompatibleUnits()
    {
        var quantity1 = ("1", "m", "http://unitsofmeasure.org");
        var quantity2 = ("1", "g", "http://unitsofmeasure.org");

        _ = _service.TrySubtract(quantity1, quantity2, out var result);

        result.Should().BeNull();
    }

    [Theory]
    [InlineData("1", "m", "1", "m3")]
    [InlineData("5.5", "cm", "2", "cm2")]
    [InlineData("2", "cm2", "5.5", "cm")]
    [InlineData("1", "g.m", "1", "g.s")]
    [InlineData("1", "kg.m", "1", "g.m2")]
    public void MetricService_Add_DifferentDimension_ReturnsNull(string value1, string unit1, string value2, string unit2)
    {
        var quantity1 = (value1, unit1, "http://unitsofmeasure.org");
        var quantity2 = (value2, unit2, "http://unitsofmeasure.org");

        _service.TryAdd(quantity1, quantity2, out var result).Should().BeFalse();
        result.Should().BeNull();
    }

    [Theory]
    [InlineData("1", "m", "1", "m3")]
    [InlineData("3.14", "cm", "3.12", "cm2")]
    [InlineData("1", "g.m", "1", "g.s")]
    public void MetricService_Subtract_DifferentDimension_ReturnsNull(string value1, string unit1, string value2, string unit2)
    {
        var quantity1 = (value1, unit1, "http://unitsofmeasure.org");
        var quantity2 = (value2, unit2, "http://unitsofmeasure.org");

        _service.TrySubtract(quantity1, quantity2, out var result).Should().BeFalse();
        result.Should().BeNull();
    }

    [Theory]
    [InlineData("1", "cm", "cm2")]
    [InlineData("1", "m3", "m")]
    [InlineData("1", "g.m", "g.s")]
    public void MetricService_ConvertTo_DifferentDimension_ReturnsNull(string value, string unit, string targetUnit)
    {
        _service.TryConvertTo((value, unit, "http://unitsofmeasure.org"), targetUnit, out var converted).Should().BeFalse();
        converted.Should().BeNull();
    }

    [Theory]
    [InlineData("1", "N", "1", "kg.m/s2", "2000")]
    [InlineData("1", "J", "1", "N.m", "2000")]
    [InlineData("1", "Hz", "1", "/s", "2")]
    [InlineData("1", "mL", "1", "cm3", "2E-6")]
    public void MetricService_Add_SameDimensionWrittenDifferently_ReturnsSum(string value1, string unit1, string value2, string unit2, string expectedCanonicalValue)
    {
        var quantity1 = (value1, unit1, "http://unitsofmeasure.org");
        var quantity2 = (value2, unit2, "http://unitsofmeasure.org");

        _service.TryAdd(quantity1, quantity2, out var result).Should().BeTrue();
        decimal.Parse(result!.Value.value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture)
            .Should().BeApproximately(decimal.Parse(expectedCanonicalValue, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture), 0.000001m);
    }

    [Theory]
    [InlineData("1", "1", "1")]
    [InlineData("1", "{score}", "1")]
    [InlineData("1", "%", "0.0100")]
    [InlineData("1", "[ppth]", "0.001000")]
    [InlineData("1", "10*3", "1000")]
    [InlineData("1", "[IU]", "1")]
    [InlineData("1", "m/m", "1")]
    [InlineData("1", "1/1", "1")]
    [InlineData("1", "1.1", "1")]
    [InlineData("1", "{a}.{b}", "1")]
    public void MetricService_Canonicalize_WithoutDimension_ReturnsTheUnity(string value, string unit, string expectedValue)
    {
        _service.TryCanonicalize((value, unit, "http://unitsofmeasure.org"), out var canonical).Should().BeTrue();

        canonical!.Value.value.Should().Be(expectedValue);
        canonical.Value.unit.Should().Be("1");
    }

    [Theory]
    [InlineData("{beats}/min", "s-1")]
    [InlineData("1/min", "s-1")]
    [InlineData("/min", "s-1")]
    [InlineData("mg/{dose}", "g")]
    [InlineData("mg/1", "g")]
    [InlineData("kg/m2.1", "g.m-2")]
    [InlineData("%/s", "s-1")]
    public void MetricService_Canonicalize_UnityBesideOtherUnits_LeavesTheUnityOut(string unit, string expectedUnit)
    {
        _service.TryCanonicalize(("1", unit, "http://unitsofmeasure.org"), out var canonical).Should().BeTrue();

        canonical!.Value.unit.Should().Be(expectedUnit);
    }

    [Theory]
    [InlineData("2", "1", "3", "1", "6")]
    [InlineData("2", "{a}", "3", "{b}", "6")]
    [InlineData("50", "%", "2", "1", "1.00")]
    public void MetricService_Multiply_WithoutDimension_ReturnsTheUnity(string value1, string unit1, string value2, string unit2, string expectedValue)
    {
        _service.TryMultiply((value1, unit1, "http://unitsofmeasure.org"), (value2, unit2, "http://unitsofmeasure.org"), out var result).Should().BeTrue();

        result!.Value.value.Should().Be(expectedValue);
        result.Value.unit.Should().Be("1");
    }

    [Theory]
    [InlineData("1", "1", "50", "%", "1.50")]
    [InlineData("1", "{score}", "1", "[ppth]", "1.001")]
    [InlineData("60", "{beats}/min", "60", "/min", "2")]
    [InlineData("1", "mg/{dose}", "1", "mg", "0.002")]
    public void MetricService_Add_DimensionlessWrittenDifferently_ReturnsSum(string value1, string unit1, string value2, string unit2, string expectedCanonicalValue)
    {
        var quantity1 = (value1, unit1, "http://unitsofmeasure.org");
        var quantity2 = (value2, unit2, "http://unitsofmeasure.org");

        _service.TryAdd(quantity1, quantity2, out var result).Should().BeTrue();
        decimal.Parse(result!.Value.value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture)
            .Should().BeApproximately(decimal.Parse(expectedCanonicalValue, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture), 0.000001m);
    }

    [Theory]
    [InlineData("1", "1", "%", "100")]
    [InlineData("50", "%", "1", "0.50")]
    [InlineData("2", "{score}", "[ppth]", "2000")]
    [InlineData("60", "{beats}/min", "/min", "60")]
    public void MetricService_ConvertTo_DimensionlessWrittenDifferently_Converts(string value, string unit, string targetUnit, string expectedValue)
    {
        _service.TryConvertTo((value, unit, "http://unitsofmeasure.org"), targetUnit, out var converted).Should().BeTrue();

        decimal.Parse(converted!.Value.value, System.Globalization.CultureInfo.InvariantCulture)
            .Should().BeApproximately(decimal.Parse(expectedValue, System.Globalization.CultureInfo.InvariantCulture), 0.000001m);
        converted.Value.unit.Should().Be(targetUnit);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("{score}")]
    [InlineData("%")]
    public void MetricService_DimensionlessAgainstADimension_StillFails(string unit)
    {
        var dimensionless = ("5", unit, "http://unitsofmeasure.org");
        var pressure = ("5", "mm[Hg]", "http://unitsofmeasure.org");

        _service.TryAdd(dimensionless, pressure, out _).Should().BeFalse();
        _service.TrySubtract(dimensionless, pressure, out _).Should().BeFalse();
        _service.TryConvertTo(dimensionless, "mm[Hg]", out _).Should().BeFalse();
    }
}
