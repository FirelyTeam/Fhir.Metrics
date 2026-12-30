#nullable enable
using System.Globalization;
using System.Linq;
using FluentAssertions;
using Xunit;

namespace Fhir.Metrics.Tests.Tests;

/// <summary>
/// The operations of the service that answer in the units of their operands.
/// </summary>
public class OperandUnitTests
{
    private const string Ucum = "http://unitsofmeasure.org";
    private static readonly IMetricService _service = FhirMetricService.Instance.Value;

    private delegate bool Operation((string, string, string?) quantity1, (string, string, string?) quantity2, out (string value, string unit, string? codesystem)? result);

    [Theory]
    [InlineData("1.0", "cm", "2.0", "cm", "2.00", "cm2")]
    [InlineData("10", "mg/mL", "5", "L", "50000", "mg")]
    [InlineData("5", "L", "10", "mg/mL", "50000", "mg")]
    [InlineData("100", "mL/h", "30", "min", "50", "mL")]
    [InlineData("30", "min", "100", "mL/h", "50", "mL")]
    [InlineData("1", "km/g", "1", "m/mg", "1000000", "m2/g2")]
    [InlineData("1", "m/mg", "1", "km/g", "1000000", "m2/g2")]
    [InlineData("1", "/m", "1", "/cm", "100", "/m2")]
    [InlineData("1", "/cm", "1", "/m", "100", "/m2")]
    [InlineData("2", "mL/(kg.h)", "70", "kg", "140", "mL/h")]
    [InlineData("70", "kg", "2", "mL/(kg.h)", "140", "mL/h")]
    [InlineData("2", "/min", "2.0", "min", "4.0", "1")]
    [InlineData("2.0", "min", "2", "/min", "4.0", "1")]
    [InlineData("5", "mg", "2", "1", "10", "mg")]
    [InlineData("2", "1", "5", "mg", "10", "mg")]
    [InlineData("5", "%", "2", "mg", "10", "%.mg")]
    [InlineData("2", "mg", "5", "%", "10", "mg.%")]
    // a ratio in one operand keeps the other atoms
    [InlineData("10", "mg/kg", "70", "kg", "700", "mg")]
    [InlineData("10", "mg/kg", "70000", "g", "700", "mg")]
    [InlineData("2", "mg/g", "3", "1", "6", "mg/g")]
    [InlineData("2", "mg/g", "3", "s", "6", "mg.s/g")]
    // the ratio of two numerators is only kept in a division
    [InlineData("1", "mg", "1", "/kg", "0.000001", "1")]
    // atoms of the same size: the one of the left operand
    [InlineData("2", "L", "3", "l", "6", "L2")]
    [InlineData("2", "l", "3", "L", "6", "l2")]
    // a combined atom that is equal to what was there
    [InlineData("2", "cm", "3", "m/km", "0.006", "cm")]
    // the dimensions of the atoms count, not those of the unit
    [InlineData("2", "mL", "3", "cm", "6", "mL.cm")]
    [InlineData("2", "N", "3", "m", "6", "N.m")]
    // without a dimension: only the same unit with another prefix
    [InlineData("2", "mol", "3", "mmol", "6000", "mmol2")]
    [InlineData("2", "mol", "3", "/mmol", "6000", "1")]
    [InlineData("2", "%", "3", "[ppm]", "6", "%.[ppm]")]
    [InlineData("2", "mol", "3", "%", "6", "mol.%")]
    [InlineData("2", "[IU]", "3", "k[IU]", "6000", "[IU]2")]
    [InlineData("2", "[IU]", "3", "[arb'U]", "6", "[IU].[arb'U]")]
    [InlineData("2", "[IU]/L", "3", "mL", "0.006", "[IU]")]
    // offset and function scales: only the identical atom
    [InlineData("2", "Cel", "3", "1", "6", "Cel")]
    [InlineData("2", "Cel", "3", "Cel", "6", "Cel2")]
    [InlineData("2", "Cel", "3", "K", "6", "Cel.K")]
    [InlineData("2", "Cel", "3", "/[degF]", "6", "Cel/[degF]")]
    [InlineData("2", "dB", "3", "B", "6", "dB.B")]
    // powers of ten are an atom
    [InlineData("5", "10*3/uL", "2", "uL", "10", "10*3")]
    [InlineData("5", "10*3/uL", "2", "10*3", "10", "10*6/uL")]
    // number factors go into the value
    [InlineData("2", "10.L/min", "3", "min", "60", "L")]
    [InlineData("2", "mg/(8.h)", "4", "h", "1", "mg")]
    [InlineData("2", "10.L", "3", "10.m", "600", "L.m")]
    public void Multiply(string value1, string unit1, string value2, string unit2, string expectedValue, string expectedUnit) =>
        Check(_service.TryMultiply, value1, unit1, value2, unit2, expectedValue, expectedUnit);

    [Theory]
    [InlineData("12", "cm2", "3", "cm", "4", "cm")]
    [InlineData("3", "cm", "12", "cm2", "0.25", "/cm")]
    [InlineData("6", "m", "2", "m", "3", "1")]
    [InlineData("90", "mg/dL", "5", "mmol/L", "180", "mg/mmol")]
    [InlineData("5", "mmol/L", "100", "mg/dL", "0.005", "mmol/mg")]
    [InlineData("350", "mg", "70", "kg", "5", "mg/kg")]
    [InlineData("70", "kg", "350", "mg", "0.2", "kg/mg")]
    [InlineData("10", "m2", "2", "cm", "50000", "cm")]
    [InlineData("2", "cm", "10", "m2", "0.002", "/m")]
    [InlineData("10", "cm2", "2", "m", "0.05", "cm")]
    [InlineData("2", "m", "10", "cm2", "2000", "/m")]
    [InlineData("10", "/cm", "2", "m", "500", "/m2")]
    [InlineData("2", "m", "10", "/cm", "20", "cm2")]
    [InlineData("4", "m", "2", "cm", "2", "m/cm")]
    [InlineData("2", "cm", "4", "m", "0.5", "cm/m")]
    [InlineData("1", "km/g", "1", "m/mg", "0.001", "km/m")]
    [InlineData("1", "m/mg", "1", "km/g", "1000", "m/km")]
    [InlineData("1", "g/L", "1", "mg/mL", "0.001", "g/mg")]
    [InlineData("1", "mg/mL", "1", "g/L", "1000", "mg/g")]
    [InlineData("3", "mg", "2", "mL", "1.5", "mg/mL")]
    [InlineData("2", "/m", "1", "/cm", "0.02", "1")]
    [InlineData("6", "mL/(kg.h)", "2", "mL", "3", "/kg/h")]
    [InlineData("6", "mg", "2", "kg.d", "3", "mg/kg/d")]
    [InlineData("6", "1", "2", "min", "3", "/min")]
    // what is left of the left operand after equal atoms cancel is not converted
    [InlineData("6", "mg2/g", "2", "mg", "3", "mg/g")]
    [InlineData("6", "mol", "2", "mmol", "3", "mol/mmol")]
    [InlineData("6", "mmol/L", "2", "mol", "3", "mmol/L/mol")]
    [InlineData("6", "%", "2", "[ppm]", "3", "%/[ppm]")]
    [InlineData("6", "%", "2", "1", "3", "%")]
    [InlineData("6", "[IU]", "2", "mL", "3", "[IU]/mL")]
    [InlineData("6", "Cel", "2", "Cel", "3", "1")]
    [InlineData("6", "10.L", "2", "L", "30", "1")]
    [InlineData("6", "mg", "2", "8.h", "0.375", "mg/h")]
    [InlineData("1", "m", "3", "s", "0.3333333333333333333333333333", "m/s")]
    [InlineData("6.00", "m", "2.0", "s", "3.0", "m/s")]
    [InlineData("6.0", "m", "2.0", "s", "3", "m/s")]
    public void Divide(string value1, string unit1, string value2, string unit2, string expectedValue, string expectedUnit) =>
        Check(_service.TryDivide, value1, unit1, value2, unit2, expectedValue, expectedUnit);

    [Theory]
    [InlineData("250.0", "cm", "1.0", "m", "2", "1")]
    [InlineData("7.0", "kg", "2.0", "g", "3500", "1")]
    [InlineData("10.0", "cm", "1.0", "m", "0", "1")]
    [InlineData("-250.0", "cm", "1.0", "m", "-2", "1")]
    [InlineData("7", "m", "2", "m", "3", "1")]
    [InlineData("7", "g/L", "2", "mg/mL", "3", "1")]
    [InlineData("1", "a", "1", "mo", "12", "1")]
    [InlineData("7", "cm2", "2", "cm", "3", "cm")]
    [InlineData("7", "m", "2", "s", "3", "m/s")]
    [InlineData("7", "g", "2", "1", "3", "g")]
    [InlineData("7", "%", "2", "1", "3", "%")]
    [InlineData("7", "{cells}", "2", "1", "3", "{cells}")]
    [InlineData("1", "1", "30", "%", "3", "1")]
    [InlineData("7", "g", "2", "{dose}", "3", "g/{dose}")]
    [InlineData("1", "m2", "3", "cm", "3333", "cm")]
    public void TruncatedDivide(string value1, string unit1, string value2, string unit2, string expectedValue, string expectedUnit) =>
        Check(_service.TryTruncatedDivide, value1, unit1, value2, unit2, expectedValue, expectedUnit);

    [Theory]
    [InlineData("1.0", "m", "30.0", "cm", "10.0", "cm")]
    [InlineData("30.0", "cm", "1.0", "m", "30.0", "cm")]
    [InlineData("1.0", "kg", "300.0", "g", "100.0", "g")]
    [InlineData("10.0", "g", "3", "1", "1.0", "g")]
    [InlineData("-10.0", "g", "3", "1", "-1.0", "g")]
    [InlineData("10", "g", "-3", "g", "1", "g")]
    [InlineData("10", "g", "3", "{dose}", "1", "g")]
    [InlineData("50", "%", "3", "1", "2", "%")]
    [InlineData("1", "1", "30", "%", "10", "%")]
    [InlineData("1", "a", "5", "mo", "2", "mo")]
    [InlineData("10", "L", "3", "l", "1", "L")]
    [InlineData("10", "[IU]/L", "3", "[IU]/L", "1", "[IU]/L")]
    [InlineData("10", "Cel", "3", "Cel", "1", "Cel")]
    public void Modulo(string value1, string unit1, string value2, string unit2, string expectedValue, string expectedUnit) =>
        Check(_service.TryModulo, value1, unit1, value2, unit2, expectedValue, expectedUnit);

    [Theory]
    [InlineData("1", "m", "1", "cm", "101", "99", "cm")]
    [InlineData("1", "cm", "1", "m", "101", "-99", "cm")]
    [InlineData("2", "L", "1.5", "l", "3.5", "0.5", "L")]
    [InlineData("2", "l", "1.5", "L", "3.5", "0.5", "l")]
    [InlineData("1", "a", "1", "mo", "13", "11", "mo")]
    [InlineData("1", "mg{total}", "1", "g", "1001", "-999", "mg{total}")]
    [InlineData("1", "[IU]/L", "1", "[IU]/mL", "1001", "-999", "[IU]/L")]
    [InlineData("37.0", "Cel", "1", "Cel", "38.0", "36.0", "Cel")]
    [InlineData("1", "10.L/(min.m2)", "5", "L/min/m2", "15", "5", "L/min/m2")]
    public void AddAndSubtract(string value1, string unit1, string value2, string unit2, string expectedSum, string expectedDifference, string expectedUnit)
    {
        Check(_service.TryAdd, value1, unit1, value2, unit2, expectedSum, expectedUnit);
        Check(_service.TrySubtract, value1, unit1, value2, unit2, expectedDifference, expectedUnit);
    }

    [Theory]
    [InlineData("m", "g")]
    [InlineData("m", "m2")]
    [InlineData("m", "1")]
    [InlineData("m/s", "m.s")]
    [InlineData("[IU]", "1")]
    [InlineData("[IU]", "%")]
    [InlineData("[IU]", "{units}")]
    [InlineData("[IU]", "[arb'U]")]
    [InlineData("[IU]", "[IU]2")]
    [InlineData("[IU]/L", "/L")]
    [InlineData("[CFU]/mL", "[PFU]/mL")]
    [InlineData("Cel", "K")]
    [InlineData("Cel", "[degF]")]
    [InlineData("[pH]", "1")]
    [InlineData("[pH]", "mol/L")]
    public void NotCommensurable_Fails(string unit1, string unit2)
    {
        foreach ((string first, string second) in new[] { (unit1, unit2), (unit2, unit1) })
        {
            var left = ("6", first, Ucum);
            var right = ("4", second, Ucum);

            _service.AreCommensurable(first, second).Should().BeFalse();
            _service.TryConvertTo(left, second, out var converted).Should().BeFalse();
            converted.Should().BeNull();
            _service.TryCompare(left, right, out var comparison).Should().BeFalse();
            comparison.Should().BeNull();
            CheckFails(_service.TryAdd, left, right);
            CheckFails(_service.TrySubtract, left, right);

            // A divisor without a unit divides any unit
            if (second is not ("1" or "{units}"))
                CheckFails(_service.TryModulo, left, right);
        }
    }

    [Theory]
    [InlineData("m", "[in_i]")]
    [InlineData("[IU]", "m[IU]")]
    [InlineData("[IU]", "[iU]")]
    [InlineData("[IU]/L", "[IU]/mL")]
    [InlineData("[IU]/[IU]", "1")]
    [InlineData("1", "%")]
    [InlineData("[ppm]", "mol/mol")]
    [InlineData("{cells}", "1")]
    [InlineData("{cells}/uL", "/mm3")]
    [InlineData("mg{total}", "g")]
    [InlineData("/{hpf}", "1")]
    [InlineData("/{hpf}", "/{lpf}")]
    [InlineData(null, "1")]
    public void Commensurable_Succeeds(string? unit1, string unit2)
    {
        var left = ("6", unit1!, Ucum);
        var right = ("4", unit2, Ucum);

        _service.AreCommensurable(unit1, unit2).Should().BeTrue();
        _service.AreCommensurable(unit2, unit1).Should().BeTrue();
        _service.TryConvertTo(left, unit2, out _).Should().BeTrue();
        _service.TryCompare(left, right, out _).Should().BeTrue();
        _service.TryAdd(left, right, out _).Should().BeTrue();
        _service.TrySubtract(left, right, out _).Should().BeTrue();
        _service.TryModulo(left, right, out _).Should().BeTrue();
    }

    [Theory]
    [InlineData("2", "{cells}/uL", "3", "uL", "6", "{cells}")]
    [InlineData("2", "{cells}/uL", "3", "mL", "6000", "{cells}")]
    [InlineData("2", "{cells}", "3", "{cells}", "6", "{cells}.{cells}")]
    [InlineData("2", "/{hpf}", "3", "/{hpf}", "6", "/{hpf}/{hpf}")]
    [InlineData("2", "/{hpf}", "3", "{hpf}", "6", "1")]
    [InlineData("2", "{cells}", "3", "{beads}", "6", "{cells}.{beads}")]
    [InlineData("2", "mg{total}", "3", "mg{total}", "6", "mg2{total}")]
    [InlineData("2", "mg{total}", "3", "/mL", "6", "mg{total}/mL")]
    [InlineData("2", "mg{total}", "3", "mg", "6", "mg2{total}")]
    [InlineData("2", "mol{a}", "3", "mol", "6", "mol{a}.mol")]
    [InlineData("2", "1{a}", "3", "10{b}", "60", "{a}.{b}")]
    [InlineData("2", "mL/min/{1.73_m2}", "3", "min", "6", "mL/{1.73_m2}")]
    [InlineData("2", "m{a/b(c}", "3", "s", "6", "m{a/b(c}.s")]
    public void Annotations_ArePreservedInAProduct(string value1, string unit1, string value2, string unit2, string expectedValue, string expectedUnit) =>
        Check(_service.TryMultiply, value1, unit1, value2, unit2, expectedValue, expectedUnit);

    [Theory]
    [InlineData("6", "{cells}", "2", "uL", "3", "{cells}/uL")]
    [InlineData("6", "{cells}", "2", "{cells}", "3", "1")]
    [InlineData("6", "mg{total}", "2", "mg{total}", "3", "1")]
    [InlineData("6", "mg{total}", "2", "mg", "3", "mg{total}/mg")]
    public void Annotations_ArePreservedInAQuotient(string value1, string unit1, string value2, string unit2, string expectedValue, string expectedUnit) =>
        Check(_service.TryDivide, value1, unit1, value2, unit2, expectedValue, expectedUnit);

    [Theory]
    [InlineData("")]
    [InlineData("m0")]
    [InlineData("m-0")]
    [InlineData("m..s")]
    [InlineData("m/")]
    [InlineData("m.")]
    [InlineData(".m")]
    [InlineData("m//s")]
    [InlineData("()")]
    [InlineData("(m")]
    [InlineData("m)")]
    [InlineData("m s")]
    [InlineData("{a}m")]
    [InlineData("m{a}2")]
    [InlineData("m{a")]
    [InlineData("m{}")]
    [InlineData("m[H2O")]
    [InlineData("m99999")]
    [InlineData("m99999999999999999999")]
    [InlineData("m\u0662")]
    [InlineData("0.m")]
    [InlineData("10+3/uL")]
    [InlineData("g/12h")]
    [InlineData("kmin")]
    [InlineData("k%")]
    [InlineData("blub")]
    public void InvalidUnit_FailsInEveryOperation(string unit)
    {
        _service.IsValidUnit(unit).Should().BeFalse();
        _service.TryCanonicalize(("1", unit, Ucum), out _).Should().BeFalse();
        _service.TryGetHashCode(("1", unit, Ucum), out _).Should().BeFalse();
        _service.TryConvertTo(("1", unit, Ucum), unit, out _).Should().BeFalse();
        _service.TryConvertTo(("1", "m", Ucum), unit, out _).Should().BeFalse();
        _service.AreCommensurable(unit, unit).Should().BeFalse();
        foreach (string other in new[] { unit, "m", "1" })
        {
            CheckEveryOperationFails(("1", unit, Ucum), ("1", other, Ucum));
            CheckEveryOperationFails(("1", other, Ucum), ("1", unit, Ucum));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1,5")]
    [InlineData("1.")]
    [InlineData("1e99999999999")]
    [InlineData("1e999999999")]
    public void InvalidValue_FailsInEveryOperation(string value)
    {
        CheckEveryOperationFails((value, "m", Ucum), ("1", "m", Ucum));
        CheckEveryOperationFails(("1", "m", Ucum), (value, "m", Ucum));
        _service.TryConvertTo((value, "m", Ucum), "cm", out _).Should().BeFalse();
        _service.TryGetHashCode((value, "m", Ucum), out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("1E3", "1e3")]
    [InlineData("2.5E+03", "2.5e+03")]
    [InlineData("-2.50E-2", "-2.50e-2")]
    public void UppercaseExponent_IsReadLikeALowercaseOne(string uppercase, string lowercase)
    {
        _service.TryCompare((uppercase, "m", Ucum), (lowercase, "m", Ucum), out var comparison).Should().BeTrue();
        comparison.Should().Be(0);

        _service.TryMultiply((uppercase, "m", Ucum), ("2", "1", Ucum), out var product).Should().BeTrue();
        _service.TryMultiply((lowercase, "m", Ucum), ("2", "1", Ucum), out var expectedProduct).Should().BeTrue();
        product.Should().Be(expectedProduct);

        _service.TryCanonicalize((uppercase, "km", Ucum), out var canonical).Should().BeTrue();
        _service.TryCanonicalize((lowercase, "km", Ucum), out var expectedCanonical).Should().BeTrue();
        canonical.Should().Be(expectedCanonical);
    }

    [Theory]
    [InlineData("m")]
    [InlineData("{cells}")]
    [InlineData("/{hpf}")]
    [InlineData("mg{total}")]
    [InlineData("10.L/(min.m2)")]
    [InlineData("10*3/uL")]
    [InlineData("Cel")]
    [InlineData("[pH]")]
    [InlineData("B[10.nV]")]
    [InlineData("1")]
    public void IsValidUnit_ForAValidUnit_IsTrue(string unit) => _service.IsValidUnit(unit).Should().BeTrue();

    [Fact]
    public void IsValidUnit_ForNull_IsFalse() => _service.IsValidUnit(null).Should().BeFalse();

    [Fact]
    public void DivisorOfZero_Fails()
    {
        CheckFails(_service.TryDivide, ("1", "m", Ucum), ("0.0", "s", Ucum));
        CheckFails(_service.TryTruncatedDivide, ("1", "m", Ucum), ("0", "m", Ucum));
        CheckFails(_service.TryModulo, ("1", "m", Ucum), ("0", "cm", Ucum));
        CheckFails(_service.TryModulo, ("1", "m", Ucum), ("0", "1", Ucum));
    }

    [Fact]
    public void ResultOutOfRange_Fails()
    {
        string max = decimal.MaxValue.ToString(CultureInfo.InvariantCulture);

        CheckFails(_service.TryMultiply, (max, "m", Ucum), ("2", "m", Ucum));
        CheckFails(_service.TryMultiply, (max, "m", Ucum), ("1", "cm", Ucum));
        CheckFails(_service.TryDivide, (max, "m", Ucum), ("0.1", "s", Ucum));
        CheckFails(_service.TryTruncatedDivide, (max, "m", Ucum), ("1", "cm", Ucum));
        CheckFails(_service.TryAdd, (max, "m", Ucum), ("1", "m", Ucum));
        CheckFails(_service.TrySubtract, ("-" + max, "m", Ucum), ("1", "m", Ucum));
        CheckFails(_service.TryMultiply, ("1", "Ym30000", Ucum), ("1", "m", Ucum));
        _service.TryConvertTo((max, "m", Ucum), "cm", out _).Should().BeFalse();
        _service.TryCanonicalize((max, "km", Ucum), out _).Should().BeFalse();
        _service.TryConvertTo(("0.0000000000000000000000000001", "nm", Ucum), "km", out _).Should().BeFalse("the value would round to zero");

        // Only the result has to fit in a decimal
        Check(_service.TryDivide, max, "km", max, "km", "1", "1");
        _service.TryCompare((max, "km", Ucum), (max, "m", Ucum), out var comparison).Should().BeTrue();
        comparison.Should().Be(1);
    }

    [Theory]
    [InlineData("1", "a", "mo", "12")]
    [InlineData("1", "mo", "a", "0.0833333333333333333333333333")]
    [InlineData("12", "mo", "a", "1")]
    [InlineData("60", "/min", "Hz", "1")]
    [InlineData("1", "1", "%", "100")]
    [InlineData("50", "%", "1", "0.5")]
    [InlineData("2.50", "mol/mol", "1", "2.5")]
    [InlineData("3", "/{hpf}", "1", "3")]
    [InlineData("1", "[in_i]", "[ft_i]", "0.0833333333333333333333333333")]
    [InlineData("36", "[in_i]", "[yd_i]", "1")]
    [InlineData("1", "k[IU]/L", "m[IU]/mL", "1000")]
    [InlineData("37.5", "Cel", "Cel", "37.5")]
    [InlineData("1", "m/{a}", "cm{b}", "100")]
    public void ConvertTo_IsExact(string value, string unit, string targetUnit, string expectedValue)
    {
        _service.TryConvertTo((value, unit, Ucum), targetUnit, out var converted).Should().BeTrue();

        converted.Should().Be((expectedValue, targetUnit, Ucum));
    }

    [Theory]
    [InlineData("1", "a", "12", "mo", 0)]
    [InlineData("1", "[iU]", "1", "[IU]", 0)]
    [InlineData("1.0", "m", "1.00", "m", 0)]
    [InlineData("12345678901234.5", "mg", "12345678901234.6", "mg", -1)]
    [InlineData("1.0000000000000000000000000001", "g", "1000", "mg", 1)]
    [InlineData("38", "Cel", "37", "Cel", 1)]
    [InlineData("1", "[IU]/mL", "999", "[IU]/L", 1)]
    [InlineData("5", "{cells}", "500", "%", 0)]
    public void Compare_IsExact(string value1, string unit1, string value2, string unit2, int expected)
    {
        _service.TryCompare((value1, unit1, Ucum), (value2, unit2, Ucum), out var comparison).Should().BeTrue();
        comparison.Should().Be(expected);
    }

    [Theory]
    [InlineData("1", "Hz", "60.0", "/min")]
    [InlineData("1", "a", "12", "mo")]
    [InlineData("1", "kg.m/s2", "1", "N")]
    [InlineData("1", "m.s.K", "1", "K.s.m{a}")]
    [InlineData("50", "%", "0.5", "1")]
    [InlineData("1", "[IU]/mL", "1000", "[iU]/L")]
    public void GetHashCode_OfEqualQuantities_IsTheSame(string value1, string unit1, string value2, string unit2)
    {
        _service.TryCompare((value1, unit1, Ucum), (value2, unit2, Ucum), out var comparison).Should().BeTrue();
        comparison.Should().Be(0);

        _service.TryGetHashCode((value1, unit1, Ucum), out var hash1).Should().BeTrue();
        _service.TryGetHashCode((value2, unit2, Ucum), out var hash2).Should().BeTrue();
        hash1.Should().Be(hash2);
    }

    [Fact]
    public void EveryUnitThatHasACanonicalForm_HasTheSameSizeInAConversion()
    {
        SystemOfUnits system = UCUM.Load();
        var units = system.Metrics.Units.Where(u => !u.IsSpecial && !u.IsArbitrary).Select(u => u.Symbol).ToList();
        units.Should().HaveCountGreaterThan(200);

        foreach (string unit in units)
        {
            _service.TryCanonicalize(("1", unit, Ucum), out var canonical).Should().BeTrue(unit);
            decimal expected = decimal.Parse(canonical!.Value.value, CultureInfo.InvariantCulture);
            if (expected < 0.0000000000001m)
                continue; // a decimal does not have the digits to compare it

            _service.TryConvertTo(("1", unit, Ucum), canonical.Value.unit, out var converted).Should().BeTrue(unit);
            decimal actual = decimal.Parse(converted!.Value.value, CultureInfo.InvariantCulture);
            actual.Should().BeApproximately(expected, expected * 0.000000000001m, unit);
        }
    }

    [Fact]
    public void EveryArbitraryUnitInTheUcumData_IsNotCommensurableWithTheUnity()
    {
        var units = UCUM.Load().Metrics.Units.Where(u => u.IsArbitrary).ToList();
        units.Should().HaveCount(40);

        foreach (Unit unit in units)
        {
            _service.AreCommensurable(unit.Symbol, "1").Should().BeFalse(unit.Symbol);
            _service.AreCommensurable(unit.Symbol, unit.Symbol).Should().BeTrue(unit.Symbol);
        }
    }

    [Fact]
    public void DecimalOverloads_Calculate()
    {
        _service.TryTruncatedDivide((250.0m, "cm", Ucum), (1.0m, "m", Ucum), out var quotient).Should().BeTrue();
        quotient.Should().Be((2m, "1", Ucum));

        _service.TryModulo((1.0m, "m", Ucum), (30.0m, "cm", Ucum), out var remainder).Should().BeTrue();
        remainder.Should().Be((10m, "cm", Ucum));

        _service.TryGetHashCode((1.0m, "m", Ucum), out var hash).Should().BeTrue();
        _service.TryGetHashCode((100m, "cm", Ucum), out var sameHash).Should().BeTrue();
        hash.Should().Be(sameHash);
    }

    private static void Check(Operation operation, string value1, string unit1, string value2, string unit2, string expectedValue, string expectedUnit)
    {
        operation((value1, unit1, Ucum), (value2, unit2, Ucum), out var result).Should().BeTrue();

        result.Should().Be((expectedValue, expectedUnit, Ucum));
        _service.IsValidUnit(result!.Value.unit).Should().BeTrue();
    }

    private static void CheckFails(Operation operation, (string, string, string?) quantity1, (string, string, string?) quantity2)
    {
        operation(quantity1, quantity2, out var result).Should().BeFalse();
        result.Should().BeNull();
    }

    private static void CheckEveryOperationFails((string, string, string?) quantity1, (string, string, string?) quantity2)
    {
        foreach (Operation operation in new Operation[] { _service.TryMultiply, _service.TryDivide, _service.TryTruncatedDivide, _service.TryModulo, _service.TryAdd, _service.TrySubtract })
        {
            CheckFails(operation, quantity1, quantity2);
        }

        _service.TryCompare(quantity1, quantity2, out var comparison).Should().BeFalse();
        comparison.Should().BeNull();
    }
}
