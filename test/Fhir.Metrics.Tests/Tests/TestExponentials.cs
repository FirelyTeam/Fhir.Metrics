using System;
using Xunit;
using Fhir.Metrics;

namespace UnitsSystemTests
{
    public class TestExponentials
    {
        [Fact]
        public void StringConversion()
        {
            Exponential e;

            e = new Exponential("23.343e8");
            Assert.Equal(2.3343m, e.Significand);
            Assert.Equal(9, e.Exponent);
            Assert.Equal(0.00005m, e.Error);

            e = new Exponential("4.3");
            Assert.Equal(4.3m, e.Significand);
            Assert.Equal(0, e.Exponent);
            Assert.Equal(0.05m, e.Error);

            e = new Exponential("40");
            Assert.Equal(4.0m, e.Significand);
            Assert.Equal(1, e.Exponent);
            Assert.Equal(0.05m, e.Error);
        }

        [Fact]
        public void NotationErrors()
        {
            Exponential a;
            a = new Exponential(4);
            Assert.Equal(4m, a.Significand);
            Assert.Equal(0.5m, a.Error);

            a = new Exponential(4.0m);
            Assert.Equal(4m, a.Significand);
            Assert.Equal(0.05m, a.Error);

            a = new Exponential(4e3m);
            Assert.Equal(4m, a.Significand);
            Assert.Equal(3, a.Exponent);
            Assert.Equal(0.0005m, a.Error);
        }

        [Fact]
        public void Copy()
        {
            // we used to have a copy method, but that's not necesary with structs.
            var a = new Exponential(0.3m, 2, 0.02m);
            var b = a;
            Assert.Equal(a, b);

            b.Significand = 0.4m;
            Assert.NotEqual(a, b);
        }

        [Fact]
        public void Normalizing()
        {
            Exponential a;

            a = new Exponential(34, 3);
            Assert.Equal(3.4m, a.Significand);
            Assert.Equal(4, a.Exponent);

            a = new Exponential(0.0049m, 0);
            Assert.Equal(4.9m, a.Significand);
            Assert.Equal(-3, a.Exponent);

            a = new Exponential("9.1093822e-31");
            Assert.Equal(9.1093822m, a.Significand);
            Assert.Equal(-31, a.Exponent);

        }

        [Fact]
        public void ImplicitTypeConversions()
        {
            Exponential a = 60.0m;
            Assert.Equal(6.00m, a.Significand);
            Assert.Equal(1, a.Exponent);

            a = 4;
            Assert.Equal(4m, a.Significand);
            Assert.Equal(0, a.Exponent);
        }

        [Fact]
        public void ExplicitTypeConversions()
        {
            Exponential a;

            a = (Exponential)4.4;
            Assert.Equal(4.4m, a.Significand);
            Assert.Equal(0, a.Exponent);

            a = (Exponential)60.0;
            Assert.Equal(6.00m, a.Significand);
            Assert.Equal(1, a.Exponent);
        }

        [Fact]
        public void Add()
        {
            Exponential a, b, c;

            a = new Exponential(4.0m);
            b = new Exponential(2.0m);
            c = a + b;
            Assert.Equal(6.0m, c.Significand);
            Assert.Equal(0.1m, c.Error);
            Assert.Equal(0, c.Exponent);

            a = new Exponential(4.0m);
            b = new Exponential(20.0m);
            c = a + b;
            Assert.Equal(2.4m, c.Significand);
            Assert.Equal(0.01m, c.Error);
            Assert.Equal(1, c.Exponent);

            // Normalization test:
            a = 8m;
            b = 7m;
            c = a + b;
            Assert.Equal(1.5m, c.Significand);
            Assert.Equal(0.1m, c.Error);
            Assert.Equal(1, c.Exponent);
        }

        [Fact]
        public void Substracting()
        {
            Exponential a, b, c;

            a = 4.0m;
            b = 2.0m;
            c = a - b;
            Assert.Equal(2.0m, c.Significand);
            Assert.Equal(0.10m, c.Error);
            Assert.Equal(0, c.Exponent);

            a = 12.0m;
            b = 8.0m;
            c = a - b;
            Assert.Equal(4.0m, c.Significand);
            Assert.Equal(0.1m, c.Error);
            Assert.Equal(0, c.Exponent);

            // We have to use string here, because float translates 12.0e3 to 12000 (loses precision information)
            a = new Exponential("12.0e3");
            b = new Exponential("8.0e3");
            c = a - b;
            Assert.Equal(4.0m, c.Significand);
            Assert.Equal(0.1m, c.Error);
            Assert.Equal(3, c.Exponent);
        }

        [Fact]
        public void Multiplication()
        {
            Exponential a, b, c;
            a = 4.0m;
            b = 2.0m;
            c = a * b;
            Assert.Equal(8.0m, c.Significand);
            Assert.Equal(0.32m, c.Error);
            Assert.Equal(0, c.Exponent);

            // Normalization test:
            a = 40m;
            b = 30m;
            c = a * b;
            Assert.Equal(1.2m, c.Significand);
            Assert.Equal(0.038m, c.Error);
            Assert.Equal(3, c.Exponent);
        }

        [Fact]
        public void Division()
        {
            Exponential a, b, c;
            a = 200.00m;
            b = 50.0m;
            c = a / b;
            Assert.Equal(4.0m, c.Significand);
            Assert.Equal(0.004101m, c.Error);
            Assert.Equal(0, c.Exponent);
        }

        [Fact]
        public void DivisionWithDifferentExponents()
        {
            Exponential a, b, c, d, expected;

            a = new Exponential("10.0");
            b = Exponential.Exact("60");
            c = a / b;
            d = c / b; // divide twice by 60
            expected = new Exponential("2.8e-3");
            Assert.True(d.Approximates(expected));
        }

        [Fact(Skip = "Skipped until is https://github.com/FirelyTeam/Fhir.Metrics/issues/17 fixed")]
        public void ExponentialToString()
        {
            Exponential value;
            string s;

            value = new Exponential(4.55555m, 0, 0.07m);
            s = value.ToString();
            Assert.Equal("[4.55±0.07]e0", s);

            value = new Exponential(4.666666666m, 0, 0.01234m);
            s = value.ToString();
            Assert.Equal("[4.67±0.01]e0", s);

            Exponential a = 200.00m, b = 50.0m;
            value = a / b;
            s = value.ToString();
            Assert.Equal("[4.0±0.004]e0", s);
        }

        [Fact]
        public void PowerThatIsTooLargeThrows()
        {
            Assert.Throws<System.OverflowException>(() => Exponential.Power(Exponential.Exact("1e24"), 999999999));
        }

        [Theory]
        [InlineData("1.2", 0, "1")]
        [InlineData("1.2", 1, "1.2")]
        [InlineData("1.2", 2, "1.44")]
        [InlineData("60", -1, "0.0166666666666666666666666667")]
        [InlineData("-2", 3, "-8")]
        [InlineData("3", 13, "1594323")]
        [InlineData("1", int.MinValue, "1")]
        [InlineData("1e-9", 3, "0.000000000000000000000000001")]
        public void PowerIsExact(string value, int power, string expected)
        {
            var result = Exponential.Power(Exponential.Exact(value), power);

            Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), result.ToDecimal());
            Assert.Equal(0, result.Error);
        }

        [Theory]
        [InlineData("1", "1.000", 0)]
        [InlineData("1e3", "1000", 0)]
        [InlineData("0", "0.00", 0)]
        [InlineData("0", "1e-30", -1)]
        [InlineData("0", "-1e-30", 1)]
        [InlineData("9", "10", -1)]
        [InlineData("2.5e3", "2.4e3", 1)]
        [InlineData("2e-9", "1e-8", -1)]
        [InlineData("-5", "-1", -1)]
        [InlineData("-1e3", "-1e2", -1)]
        [InlineData("-1", "1e-9", -1)]
        [InlineData("1e-9", "-1e9", 1)]
        public void Compare_ComparesTheValues(string a, string b, int expected)
        {
            Assert.Equal(expected, Exponential.Compare(new Exponential(a), new Exponential(b)));
            Assert.Equal(-expected, Exponential.Compare(new Exponential(b), new Exponential(a)));
        }

        [Fact]
        public void Compare_IgnoresTheErrorMargin()
        {
            var wide = new Exponential(1.0m, 0, 0.5m);
            var narrow = new Exponential(1.2m, 0, 0.0005m);

            Assert.Equal(-1, Exponential.Compare(wide, narrow));
        }

        [Theory]
        [InlineData("1.0000000000000002", "1", 0)]
        [InlineData("9.9999999999999998e-1", "1", 0)]
        [InlineData("-9.9999999999999998e2", "-1e3", 0)]
        [InlineData("6.6666666666666693e-9", "6.6666666666666699e-9", 0)]
        [InlineData("1.000000001", "1", 1)]
        [InlineData("9.99999999e-1", "1", -1)]
        [InlineData("-1.000000001", "-1", -1)]
        [InlineData("1e-20", "0", 1)]
        [InlineData("1e-20", "-1e-20", 1)]
        [InlineData("1e-9", "2e-9", -1)]
        public void Compare_WithSignificantDigits_TakesValuesThatAgreeThatFarAsEqual(string a, string b, int expected)
        {
            Assert.Equal(expected, Exponential.Compare(Exponential.Exact(a), Exponential.Exact(b), 12));
            Assert.Equal(-expected, Exponential.Compare(Exponential.Exact(b), Exponential.Exact(a), 12));
        }
    }
}
