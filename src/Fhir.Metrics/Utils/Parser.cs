/*
* Copyright (c) 2014, Furore (info@furore.com) and contributors
* See the file CONTRIBUTORS for details.
*
* This file is licensed under the BSD 3-Clause license
*/

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Fhir.Metrics
{
    public struct Unary
    {
        public int Exponent;
        public string Expression;
        internal string Annotation; // with its braces, or null
        
        public Unary(int exponent, string expression)
        {
            this.Exponent = exponent;
            this.Expression = expression;
            this.Annotation = null;
        }
        
        public override string ToString()
        {
            return Expression + "^" + Exponent.ToString();
        }
        
        public Exponential Factor()
        {
            return Exponential.Power(Exponential.Exact(Expression), Exponent);
        }
        
        public Exponential Numeric()
        {
            return Exponential.Exact(Expression);
        }
        
        public bool IsNumeric
        {
            get
            {
                return double.TryParse(this.Expression, out _);
            }
        }
    }

    public static class Parser
    {

        public readonly static Regex TokenPattern = new Regex(@"(((?<m>[\.\/])?(?<m>[^\.\/]+))*)?", RegexOptions.Compiled);
        public readonly static Regex ContainsWhitespace = new Regex(@"\s", RegexOptions.Compiled);
        private readonly static Regex ExponentPattern = new Regex(@"[\+\-]?[0-9]+$", RegexOptions.Compiled);

        /// <summary>
        /// Splits an expression into its operators, parentheses and components. Annotations are left out; a component
        /// that is only an annotation is the unity.
        /// </summary>
        public static List<string> Tokenize(string expression)
        {
            return Split(expression).Select(token => SplitAnnotation(token, expression).component).ToList();
        }

        /// <summary>
        /// Splits an expression into its operators, parentheses and the texts between them. Square brackets belong to
        /// a unit symbol and braces enclose an annotation, so an operator inside them, as in <c>B[10.nV]</c> or
        /// <c>{1.73_m2}</c>, does not split.
        /// </summary>
        private static List<string> Split(string expression)
        {
            if (ContainsWhitespace.IsMatch(expression))
                throw new ArgumentException($"Metric expression \"{expression}\" contains whitespace");

            var tokens = new List<string>();
            int start = 0;
            bool inSquareBrackets = false;
            bool inAnnotation = false;

            for (int i = 0; i < expression.Length; i++)
            {
                char c = expression[i];
                if (inAnnotation)
                {
                    inAnnotation = c != '}';
                }
                else if (inSquareBrackets)
                {
                    inSquareBrackets = c != ']';
                }
                else if (c == '{')
                {
                    inAnnotation = true;
                }
                else if (c == '[')
                {
                    inSquareBrackets = true;
                }
                else if (c == '.' || c == '/' || c == '(' || c == ')')
                {
                    if (i > start)
                        tokens.Add(expression.Substring(start, i - start));
                    tokens.Add(c.ToString());
                    start = i + 1;
                }
            }

            if (expression.Length > start)
                tokens.Add(expression.Substring(start));

            return tokens;
        }

        /// <summary>
        /// Takes the annotation, braces included, off a token. It must be the last part of the token and have a text:
        /// <c>mL{total}</c> and <c>{cells}</c> are valid, <c>{total}mL</c>, <c>m{a}2</c> and <c>m{}</c> are not.
        /// </summary>
        private static (string component, string annotation) SplitAnnotation(string token, string expression)
        {
            int start = token.IndexOf('{');
            if (start < 0)
                return (token, null);

            if (token.IndexOf('}') != token.Length - 1 || token.LastIndexOf('{') != start || start == token.Length - 2)
                throw new ArgumentException($"Invalid metric expression \"{expression}\"");

            string component = start == 0 ? Metrics.Unity.Symbol : token.Substring(0, start);
            return (component, token.Substring(start));
        }

        static bool IsOperator(string token)
        {
            return (token == ".") || (token == "*") || (token == "/");
        }

        static int OperatorExponent(string token)
        {
            switch(token)
            {
                case ".":
                case "*": return 1;
                case "/": return -1;
                default: return 0;
            }
        }

        private static Unary ParseUnaryExponent(string expression)
        {
            int exponent = 1;
            string exp = ExponentPattern.Match(expression).Value;

            if (!string.IsNullOrEmpty(exp) && exp.Length < expression.Length)
            {
                string unit = expression.Remove(expression.Length - exp.Length);

                // A number cannot carry an exponent: "10+3" is neither the number 10 nor the unit "10*3".
                // An exponent of zero would leave nothing of the unit.
                if (char.IsDigit(unit[unit.Length - 1]) || !short.TryParse(exp, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out short power) || power == 0)
                    throw new ArgumentException($"Invalid metric expression \"{expression}\"");

                exponent = power;
                expression = unit;
            }
            return new Unary(exponent, expression);
        }
       
        /// <summary>
        /// Reads the tokens of a term: components joined by a multiplication '.' or a division '/', where a component
        /// is a unit, a number or a term in parentheses. A division applies to the one component that follows it, so
        /// <c>a/b.c</c> is <c>a.b-1.c</c> and <c>a/(b.c)</c> is <c>a.b-1.c-1</c>.
        /// </summary>
        static List<Unary> ParseTokens(List<string> tokens, string expression)
        {
            var unaries = new List<Unary>();
            if (tokens.Count == 0)
                return unaries;

            int position = 0;
            parseTerm(1);
            if (position != tokens.Count)
                throw invalid();

            return unaries;

            void parseTerm(int sign)
            {
                int exponent = sign;
                if (next() == "/")
                {
                    position++;
                    exponent = -sign;
                }

                while (true)
                {
                    parseComponent(exponent);

                    string token = next();
                    if (token == null || !IsOperator(token))
                        return;

                    position++;
                    exponent = sign * OperatorExponent(token);
                }
            }

            void parseComponent(int exponent)
            {
                string token = next();
                if (token == null || token == ")" || IsOperator(token))
                    throw invalid();

                position++;
                if (token == "(")
                {
                    parseTerm(exponent);
                    if (next() != ")")
                        throw invalid();

                    position++;
                }
                else
                {
                    (string component, string annotation) = SplitAnnotation(token, expression);
                    Unary u = ParseUnaryExponent(component);
                    u.Exponent *= exponent;
                    u.Annotation = annotation;
                    unaries.Add(u);
                }
            }

            string next() => position < tokens.Count ? tokens[position] : null;

            ArgumentException invalid() => new ArgumentException($"Invalid metric expression \"{expression}\"");
        }

        public static IEnumerable<Unary> ToUnaryTokens(string expression)
        {
            return ParseTokens(Split(expression), expression);
        }
        
        public static IEnumerable<Unary> Numerics(this IEnumerable<Unary> tokens)
        {
            return tokens.Where(u => u.IsNumeric);
        }

        public static IEnumerable<Unary> NonNumerics(this IEnumerable<Unary> tokens)
        {
            return tokens.Where(u => !u.IsNumeric);
        }

    }
}
