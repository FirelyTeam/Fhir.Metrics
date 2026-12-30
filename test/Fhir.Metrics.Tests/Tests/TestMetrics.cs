using System;
using FluentAssertions;
using Xunit;

namespace Fhir.Metrics.Tests
{

    public class TestMetrics
    {
        SystemOfUnits system;

        
        public TestMetrics()
        {
            system = UCUM.Load();
        }

        [Fact]
        public void Parsing()
        {
            Metric metric;
            
            metric = system.Metric("J/s");
            Assert.Equal(2, metric.Axes.Count);

            metric = system.Metric("[ft_i].[lbf_av]/s");
            Assert.Equal(3, metric.Axes.Count);
        }

        [Fact]
        public void TestMetricDimensions()
        {
            Quantity q = system.Quantity("2.3[psi]");
            q = system.Canonical(q);
            Console.WriteLine(q.Metric.DimensionText);
            Assert.Equal("mass^1.length^-1.time^-2", q.Metric.DimensionText);
        }

        [Fact]
        public void Equality()
        {
            Metric a, b;
            a = system.Metric("kg");
            b = system.Metric("kg");
            Assert.Equal(a, b);
            Assert.Equal(b, a);

            a = system.Metric("kg");
            b = system.Metric("N");
            Assert.NotEqual(a, b);
            Assert.NotEqual(b, a);
            

            a = system.Metric("kg");
            b = system.Metric("kg.m2");
            Assert.NotEqual(a, b);
            Assert.NotEqual(b, a);

            a = system.Metric("kg");
            b = system.Metric("kg.m.s-2");
            Assert.NotEqual(a, b);
            Assert.NotEqual(b, a);
        }

        [Theory]
        [InlineData("m.m", "m2")]
        [InlineData("cm.m", "m.cm")]
        [InlineData("kg.m.s-2", "m.kg/s2")]
        [InlineData("km", "km")]
        public void GetHashCode_OfEqualMetricsWrittenDifferently_IsTheSame(string first, string second)
        {
            Metric a = system.Metric(first);
            Metric b = system.Metric(second);

            Assert.Equal(a, b);
            Assert.Equal(a.GetHashCode(), b.GetHashCode());
        }

        [Fact]
        public void GetHashCode_OfAMetricInAHashSet_FindsAnEqualMetricWrittenDifferently()
        {
            var metrics = new System.Collections.Generic.HashSet<Metric> { system.Metric("m2") };

            Assert.Contains(system.Metric("m.m"), metrics);
            Assert.DoesNotContain(system.Metric("m3"), metrics);
        }

        [Theory]
        [InlineData("1", "m/m")]
        [InlineData("1", "1.1")]
        [InlineData("{score}", "1/1")]
        [InlineData("{beats}/min", "/min")]
        [InlineData("mg/{dose}", "mg")]
        public void Equals_OfMetricsThatDifferOnlyInTheUnity_IsTrue(string first, string second)
        {
            Metric a = system.Metric(first);
            Metric b = system.Metric(second);

            Assert.Equal(a, b);
            Assert.Equal(a.GetHashCode(), b.GetHashCode());
            Assert.Equal(a.Reduced().Symbols, b.Reduced().Symbols);
        }

        [Theory]
        [InlineData("1", true)]
        [InlineData("{score}", true)]
        [InlineData("1.1", true)]
        [InlineData("m/m", true)]
        [InlineData("{beats}/min", false)]
        [InlineData("m", false)]
        public void IsDimless_IsTrueForTheUnityAndAxesThatCancelOut(string expression, bool expected)
        {
            Assert.Equal(expected, system.Metric(expression).IsDimless);
            Assert.Equal(expected, system.Quantity("1", expression).IsDimless);
        }

        [Theory]
        [InlineData("1", "1")]
        [InlineData("1.1", "1")]
        [InlineData("m/m", "1")]
        [InlineData("{a}.{b}/s", "s-1")]
        public void Reduced_WithoutDimension_IsWrittenAsTheUnity(string expression, string expected)
        {
            Metric reduced = system.Metric(expression).Reduced();

            Assert.Equal(expected, reduced.Symbols);
            Assert.Equal(expected, reduced.ToString());
        }

        [Fact]
        public void Algebra()
        {
            Metric kg = system.Metric("kg");
            Metric ms2 = system.Metric("m/s2");
            Metric F = kg * ms2;
            Assert.Equal("kg.m.s-2", F.ToString());

            Metric m = system.Metric("m");
            Metric s2 = system.Metric("s2");
            Metric t = m / s2;

            Assert.Equal(ms2, t);

        }

        [Fact]
        public void BugfixAvoidLoop()
        {
            // #3 - this case caused infinite work in Regex.IsMatch with our previous regex pattern
            // https://github.com/FirelyTeam/Fhir.Metrics/issues/3
            // ^(((?[./])?(?[^./]+)))?$
            // Is now replaced with: (((?[./])?(?[^./]+)))?
            string unit = "ForinterpretationofeGFRseehttp://www.kidney.org.au";
            Assert.Throws<ArgumentException>(() => system.Metric(unit));
        }

        [Fact]
        public void MetricWithValidAnnotations()
        {
            Metric metric;

            metric = system.Metric("{rbc}");
            Assert.Single(metric.Axes);
            Assert.Equal("1", metric.Symbols);

            metric = system.Metric("mL/min/{1.73_m2}");
            Assert.Equal(3, metric.Axes.Count);
            Assert.Equal("mL.min-1", metric.Symbols);

            metric = system.Metric("10*3.{RBC}");
            Assert.Equal(2, metric.Axes.Count);
            Assert.Equal("10*3", metric.Symbols);

            metric = system.Metric("ml{total}");
            Assert.Single(metric.Axes);
            Assert.Equal("ml", metric.Symbols);
            
            metric = system.Metric("{reads}/{base}");
            Assert.Equal(2, metric.Axes.Count);
            Assert.Equal("1", metric.Symbols);

            metric = system.Metric("kg/{1}/ml");
            Assert.Equal(3, metric.Axes.Count);
            Assert.Equal("kg.ml-1", metric.Symbols);
        }

        [Fact]
        public void MetricWithInvalidAnnotations()
        {
            Action act = () => system.Metric("{{1}}");
            act.Should().Throw<ArgumentException>("Nested annotations are not allowed");

            act = () => system.Metric("{test}m");
            act.Should().Throw<ArgumentException>("Cannot start a symbol with an annotation");
        }

        [Fact]
        public void MetricShouldRejectWhitespaces()
        {
            var metric = "/min 1/min {breaths}/min {breath}/min {resp}/min";
            Action act = () => system.Metric(metric);
            act.Should().Throw<ArgumentException>("Whitespaces are not allowed in a metric expression").And.Message.Should().Contain(metric);

            metric = " /min ";
            act = () => system.Metric(" /min ");
            act.Should().Throw<ArgumentException>("Whitespaces are not allowed in a metric expression").And.Message.Should().Contain(metric);

            metric = "/min ";
            act = () => system.Metric("/min ");
            act.Should().Throw<ArgumentException>("Whitespaces are not allowed in a metric expression").And.Message.Should().Contain(metric);
        }
    }
}
