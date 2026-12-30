using System.IO;
using System.Text;
using Xunit;

namespace Fhir.Metrics.Tests
{
    /// <summary>
    /// Tests on the UCUM data (ucum-essence.xml, version 2.3) that the library reads.
    /// </summary>
    public class UcumEssenceTests
    {
        private readonly SystemOfUnits system = UCUM.Load();

        [Theory]
        // constants that the 2019 redefinition of the SI made exact
        [InlineData("[h]", "6.62607015", -31, "g.m2.s-1")] // 1.9 had 6.6260755e-24 J.s, which is 10^10 too large
        [InlineData("[k]", "1.380649", -20, "g.K-1.m2.s-2")]
        [InlineData("[e]", "1.602176634", -19, "C")]
        [InlineData("mol", "6.02214076", 23, null)]
        [InlineData("eV", "1.602176634", -16, "g.m2.s-2")]
        // measured constants
        [InlineData("[G]", "6.6743", -14, "g-1.m3.s-2")]
        [InlineData("[m_e]", "9.1093837139", -28, "g")]
        [InlineData("[m_p]", "1.67262192595", -24, "g")]
        [InlineData("u", "1.66053906892", -24, "g")]
        [InlineData("AU", "1.495978707", 11, "m")]
        // 1.9 had 1e-4 lx for the phot
        [InlineData("ph", "1", 4, "cd.m-2.rad2")]
        // units that 1.9 defined with a formula the library could not read
        [InlineData("D", "3.33564", -30, "C.m")]
        [InlineData("[acr_i]", "4.0468564224", 3, "m2")]
        // a number longer than 16 characters keeps its exponent
        [InlineData("[pi]", "3.14159265358979", 0, null)]
        public void CanonicalValueOfUnit(string unit, string significand, int exponent, string canonicalUnit)
        {
            Quantity canonical = system.Canonical("1" + unit);

            Assert.Equal(Exponential.StringToDecimal(significand), canonical.Value.Significand);
            Assert.Equal(exponent, canonical.Value.Exponent);
            if (canonicalUnit is null)
                Assert.Contains(canonical.Metric.ToString(), new[] { "", "1" }); // no dimension
            else
                Assert.Equal(system.Metric(canonicalUnit), canonical.Metric);
        }

        [Theory]
        [InlineData("[FNU]")]
        [InlineData("[NTU]")]
        [InlineData("[IR]")]
        [InlineData("[UA]")]
        [InlineData("[Torr]")]
        [InlineData("[acr_ft]")]
        [InlineData("[Shore_A_scale]")]
        public void UnitsAddedAfterVersion1_9AreKnown(string unit)
        {
            Assert.NotNull(system.Metric(unit));
        }

        [Theory]
        // up to 1.9: only the root element is in the UCUM namespace
        [InlineData("<root xmlns='http://unitsofmeasure.org/ucum-essence'>"
            + "<base-unit xmlns='' Code='m' CODE='M' dim='L'><name>meter</name><printSymbol>m</printSymbol><property>length</property></base-unit>"
            + "<unit xmlns='' Code='[in_i]' CODE='[IN_I]' isMetric='no' class='intcust'><name>inch</name><printSymbol>in</printSymbol><property>length</property>"
            + "<value Unit='m' UNIT='M' value='2.54e-2'>2.54e-2</value></unit></root>")]
        // later versions: every element is in the UCUM namespace
        [InlineData("<root xmlns='http://unitsofmeasure.org/ucum-essence'>"
            + "<base-unit Code='m' CODE='M' dim='L'><name>meter</name><printSymbol>m</printSymbol><property>length</property></base-unit>"
            + "<unit Code='[in_i]' CODE='[IN_I]' isMetric='no' class='intcust'><name>inch</name><printSymbol>in</printSymbol><property>length</property>"
            + "<value Unit='m' UNIT='M' value='2.54e-2'>2.54e-2</value></unit></root>")]
        public void ReaderAcceptsBothNamespaceLayouts(string essence)
        {
            var reader = new UcumReader(new MemoryStream(Encoding.UTF8.GetBytes(essence)));

            SystemOfUnits read = reader.Read();
            Quantity canonical = read.Canonical("2[in_i]");

            Assert.Equal(5.08m, canonical.Value.Significand);
            Assert.Equal(-2, canonical.Value.Exponent);
            Assert.Equal(read.Metric("m"), canonical.Metric);
        }
    }
}
