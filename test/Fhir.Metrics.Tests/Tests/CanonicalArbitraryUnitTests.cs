#nullable enable
using System.Linq;
using FluentAssertions;
using Xunit;

namespace Fhir.Metrics.Tests;

/// <summary>
/// An arbitrary unit, such as [IU], is commensurable with no other unit, so the canonical form of a quantity keeps it.
/// </summary>
public class CanonicalArbitraryUnitTests
{
    private const string Ucum = "http://unitsofmeasure.org";

    private readonly FhirMetricService _service = FhirMetricService.Instance.Value;

    [Theory]
    [InlineData("1", "[iU]", "1", "[iU]")]
    [InlineData("1", "[IU]", "1", "[iU]")] // [IU] is another name of [iU]
    [InlineData("1", "[arb'U]", "1", "[arb'U]")]
    [InlineData("1", "[CFU]", "1", "[CFU]")]
    [InlineData("1", "[USP'U]", "1", "[USP'U]")]
    [InlineData("2.5", "[hp_C]", "2.5", "[hp_C]")]
    public void Canonicalize_ArbitraryUnit_KeepsTheUnit(string value, string unit, string expectedValue, string expectedUnit)
    {
        _service.TryCanonicalize((value, unit, Ucum), out var canonical).Should().BeTrue();

        canonical.Should().Be((expectedValue, expectedUnit, Ucum));
    }

    [Theory]
    [InlineData("5", "m[IU]", "0.005", "[iU]")]
    [InlineData("5", "k[IU]", "5000", "[iU]")]
    [InlineData("4.5", "[IU]/L", "4500.0", "[iU].m-3")]
    [InlineData("4.5", "[IU]/mL", "4500000.0", "[iU].m-3")]
    [InlineData("4.5", "m[IU]/mL", "4500.0", "[iU].m-3")]
    [InlineData("1", "[CFU]/mL", "1000000", "[CFU].m-3")]
    [InlineData("3", "[IU]/kg", "0.003", "[iU].g-1")]
    [InlineData("2", "[IU].min", "120.0", "[iU].s")]
    [InlineData("2", "[IU]2", "2", "[iU]2")]
    [InlineData("2", "/[IU]", "2", "[iU]-1")]
    [InlineData("2", "[IU].[arb'U]", "2", "[arb'U].[iU]")]
    [InlineData("2", "[IU]/[arb'U]", "2", "[arb'U]-1.[iU]")]
    [InlineData("2", "[IU]/{dose}", "2", "[iU]")]
    public void Canonicalize_TermWithAnArbitraryUnit_KeepsTheArbitraryUnit(string value, string unit, string expectedValue, string expectedUnit)
    {
        _service.TryCanonicalize((value, unit, Ucum), out var canonical).Should().BeTrue();

        canonical.Should().Be((expectedValue, expectedUnit, Ucum));
    }

    [Theory]
    [InlineData("[IU]/[IU]")]
    [InlineData("[IU]/[iU]")]
    [InlineData("[arb'U].[arb'U]-1")]
    public void Canonicalize_ArbitraryUnitThatCancelsOut_ReturnsTheUnity(string unit)
    {
        _service.TryCanonicalize(("1", unit, Ucum), out var canonical).Should().BeTrue();

        canonical.Should().Be(("1", "1", Ucum));
    }

    [Theory]
    [InlineData("[IU]", "1")]
    [InlineData("[IU]", "{units}")]
    [InlineData("[IU]", "[arb'U]")]
    [InlineData("[CFU]", "[PFU]")]
    [InlineData("[IU]/L", "/L")]
    public void Canonicalize_UnitsThatAreNotCommensurable_ReturnsDifferentUnits(string unit1, string unit2)
    {
        _service.TryCanonicalize(("1", unit1, Ucum), out var canonical1).Should().BeTrue();
        _service.TryCanonicalize(("1", unit2, Ucum), out var canonical2).Should().BeTrue();

        canonical1!.Value.unit.Should().NotBe(canonical2!.Value.unit);
    }

    [Theory]
    [InlineData("1", "[IU]", "1", "[iU]")]
    [InlineData("1", "[IU]", "1000", "m[IU]")]
    [InlineData("1", "[IU]/mL", "1000", "[IU]/L")]
    public void Canonicalize_TheSameAmountInTheSameArbitraryUnit_ReturnsTheSameUnit(string value1, string unit1, string value2, string unit2)
    {
        _service.TryCanonicalize((decimal.Parse(value1), unit1, Ucum), out var canonical1).Should().BeTrue();
        _service.TryCanonicalize((decimal.Parse(value2), unit2, Ucum), out var canonical2).Should().BeTrue();

        canonical1.Should().Be(canonical2);
    }

    [Fact]
    public void Canonicalize_EveryArbitraryUnitInTheUcumData_AgreesWithAreCommensurable()
    {
        var units = UCUM.Load().Metrics.Units.Where(u => u.IsArbitrary).Select(u => u.Symbol).ToList();
        units.Should().HaveCountGreaterThanOrEqualTo(40);

        foreach (string unit in units)
        {
            _service.TryCanonicalize(("1", unit, Ucum), out var canonical).Should().BeTrue(unit);
            canonical!.Value.value.Should().Be("1", unit);
            canonical.Value.unit.Should().Be(unit == "[IU]" ? "[iU]" : unit);

            foreach (string other in units)
            {
                _service.TryCanonicalize(("1", other, Ucum), out var canonicalOther).Should().BeTrue(other);
                (canonical.Value.unit == canonicalOther!.Value.unit).Should().Be(_service.AreCommensurable(unit, other), $"{unit} and {other}");
            }
        }
    }
}
