/*
* Copyright (c) 2014, Furore (info@furore.com) and contributors
* See the file CONTRIBUTORS for details.
*
* This file is licensed under the BSD 3-Clause license
*/

using System.IO;
using System.Linq.Expressions;
using System.Xml;
using System.Xml.Linq;
using System.Xml.XPath;

namespace Fhir.Metrics
{
    public class UcumReader
    {
        XPathNavigator navigator;
        XDocument document;
        XmlNamespaceManager ns; 

        public void init()
        {
            
        }

        public UcumReader(string docname) : this(File.OpenRead(docname))
        {
        }

        public UcumReader(Stream stream)
        {
            document = XDocument.Load(stream);
            document.CreateNavigator();
            navigator = document.CreateNavigator();
            ns = new XmlNamespaceManager(navigator.NameTable);
            ns.AddNamespace("u", "http://unitsofmeasure.org/ucum-essence");
        }

        private void ReadPrefixes(SystemOfUnits system)
        {
            foreach(XPathNavigator n in navigator.Select("u:root/prefix", ns))
            {
                string name = n.SelectSingleNode("name").ToString();
                string s = n.SelectSingleNode("value/@value").ToString();
                Exponential factor = Exponential.Exact(s);

                //string symbol = n.SelectSingleNode("printSymbol").ToString();
                string symbol = n.SelectSingleNode("@Code").ToString();
                system.AddPrefix(name, symbol, factor);
            }
        }

        private void ReadBaseUnits(SystemOfUnits system)
        {
            foreach (XPathNavigator n in navigator.Select("u:root/base-unit", ns))
            {
                string name = n.SelectSingleNode("name").ToString();
                string dimension = n.SelectSingleNode("property").ToString();
                string symbol = n.SelectSingleNode("@Code").ToString();

                system.AddUnit(name, symbol, dimension);
            }
        }
      
        private void ReadUnits(SystemOfUnits system)
        {
            foreach (XPathNavigator n in navigator.Select("u:root/unit", ns))
            {
                string name = n.SelectSingleNode("name").ToString();
                string classification = n.SelectSingleNode("@class", ns).ToString();
                
                string symbol = n.SelectSingleNode("@Code").ToString();
                //if (classification != "dimless")
                {
                    Unit unit = system.AddUnit(name, symbol);
                    unit.IsMetric = n.GetAttribute("isMetric", "") == "yes";
                    unit.IsArbitrary = n.GetAttribute("isArbitrary", "") == "yes";
                    unit.IsSpecial = n.GetAttribute("isSpecial", "") == "yes";
                }
            }
        }

        public static ConversionMethod BuildConversion(string formula, Exponential number)
        {
            ParameterExpression param = Expression.Parameter(typeof(Exponential), "value");

            Expression body = Expression.Multiply(param, Expression.Constant(number)); 
            foreach (Unary u in Parser.ToUnaryTokens(formula).Numerics())
            {
                Exponential factor = u.Numeric();
                if (u.Exponent == 1)
                    body = Expression.Multiply(body, Expression.Constant(factor));
                else if (u.Exponent == -1)
                    body = Expression.Divide(body, Expression.Constant(factor));
            }

            Expression<ConversionMethod> expression = Expression.Lambda<ConversionMethod>(body, param);
            ConversionMethod method = expression.Compile();

            return method;
        }
        
        // Applies the numbers in the formula as BuildConversion does, but without rounding a division
        private static Rational ExactFactor(string formula, Exponential number)
        {
            Rational factor = Rational.From(number);
            foreach (Unary u in Parser.ToUnaryTokens(formula).Numerics())
            {
                factor *= Rational.Pow(Rational.From(u.Numeric()), u.Exponent);
            }
            return factor;
        }

        public Exponential FactorFromFormula(string formula)
        {
            Exponential f = Exponential.One;
            foreach (Unary u in Parser.ToUnaryTokens(formula))
            {
                f *= u.Factor();
            }
            return f;
        }

        public void AddConversion(SystemOfUnits system, string from, string formula, Exponential number)
        {
            Metric metricfrom = system.Metrics.ParseMetric(from);
            Metric metricto = system.Metrics.ParseMetric(Parser.ToUnaryTokens(formula).NonNumerics());

            if ( (metricfrom != null) && (metricto != null) )
            {
                ConversionMethod method = BuildConversion(formula, number);
                Conversion conversion = system.Conversions.Add(metricfrom, metricto, method);
                conversion.Factor = ExactFactor(formula, number);
            }

        }

        public void ReadConversions(SystemOfUnits system)
        {
            foreach (XPathNavigator n in navigator.Select("u:root/unit", ns))
            {
                string from = n.SelectSingleNode("@Code").ToString();
                string formula = n.SelectSingleNode("value/@Unit").ToString();
                try
                {
                    string value = n.SelectSingleNode("value/@value").ToString();
                    if (value.Length > 16)
                        value = value.Substring(0, 16);
                    Exponential number = Exponential.Exact(value);
                    AddConversion(system, from, formula, number);
                }
                catch
                {

                }
                
            }
        }
       
        public SystemOfUnits Read()
        {
            SystemOfUnits system = new SystemOfUnits();
            //ReadConstants(system);
            ReadPrefixes(system);
            ReadBaseUnits(system);
            ReadUnits(system);
            ReadConversions(system);
            return system;
        }
    }
}
