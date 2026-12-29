/*
* Copyright (c) 2014, Furore (info@furore.com) and contributors
* See the file CONTRIBUTORS for details.
*
* This file is licensed under the BSD 3-Clause license
*/

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Fhir.Metrics
{
    public struct Unary
    {
        public int Exponent;
        public string Expression;
        
        public Unary(int exponent, string expression)
        {
            this.Exponent = exponent;
            this.Expression = expression;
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
        public readonly static Regex ValidAnnotationsPattern = new Regex(@"{[^{}]+}(?=$|\/|\.|\))", RegexOptions.Compiled);
        public readonly static Regex InvalidAnnotationsPattern = new Regex(@"{[^{}]+}", RegexOptions.Compiled); // Matches any annotation that is not followed by a operator or marks the end of a unit symbol
        public readonly static Regex ContainsWhitespace = new Regex(@"\s", RegexOptions.Compiled);

        public static List<string> Tokenize(string expression)
        {
            if (ContainsWhitespace.IsMatch(expression))
                throw new ArgumentException($"Metric expression \"{expression}\" contains whitespace");

            var annotationMatches = ValidAnnotationsPattern.Matches(expression);
            if (annotationMatches.Count > 0)
                expression = CanonicalizeAnnotations(annotationMatches, expression);

            if (InvalidAnnotationsPattern.IsMatch(expression))
                throw new ArgumentException($"Invalid metric expression \"{expression}\"");

            return Split(expression);
        }

        /// <summary>
        /// Splits an expression into its operators, parentheses and the texts between them. Square brackets belong to
        /// a unit symbol, so an operator inside them, as in <c>B[10.nV]</c>, does not split.
        /// </summary>
        private static List<string> Split(string expression)
        {
            var tokens = new List<string>();
            int start = 0;
            bool inSquareBrackets = false;

            for (int i = 0; i < expression.Length; i++)
            {
                char c = expression[i];
                if (c == '[')
                {
                    inSquareBrackets = true;
                }
                else if (c == ']')
                {
                    inSquareBrackets = false;
                }
                else if (!inSquareBrackets && (c == '.' || c == '/' || c == '(' || c == ')'))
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

        private static string CanonicalizeAnnotations(MatchCollection matches, string expression)
        {
            var canonicalizedExpression = new StringBuilder(expression);
            foreach(Match match in matches)
            {
                var offset = expression.Length - canonicalizedExpression.Length;
                if (match.Index == 0) // Expressions starts with / contains only an annotation, e.g. "{rbc} or {reads}/{base}"
                {
                    replaceWithUnitySymbol(match.Index, match.Length); // No need to account for offset, this case is only executed for the first iteration
                }
                else if (expression[match.Index - 1].Equals('/') || expression[match.Index - 1].Equals('.') || expression[match.Index - 1].Equals('(')) // Annotation is part of a multiplication or division, e.g. "/{count}" or "10*3.{RBC}", or starts a nested term, e.g. "/({count}.h)"
                {
                    replaceWithUnitySymbol(match.Index - offset, match.Length);
                }
                else // e.g. // Annotation is directly combined with another unit, e.g. "ml{total}"
                {
                    canonicalizedExpression = canonicalizedExpression.Remove(match.Index - offset, match.Length);
                }
            }

            void replaceWithUnitySymbol(int index, int length)
            {
                canonicalizedExpression = canonicalizedExpression.Remove(index, length);
                canonicalizedExpression = canonicalizedExpression.Insert(index, Metrics.Unity.Symbol);
            }

            return canonicalizedExpression.ToString();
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
            Match match = Regex.Match(expression, @"[\+\-]?\d+$");
            string exp = match.Value;
            
            if (!string.IsNullOrEmpty(exp) && exp.Length < expression.Length)
            {
                exponent = Convert.ToInt16(match.Value);

                expression = expression.Remove(expression.Length - exp.Length, exp.Length);

                // A number cannot carry an exponent: "10+3" is neither the number 10 nor the unit "10*3".
                if (char.IsDigit(expression[expression.Length - 1]))
                    throw new ArgumentException($"Invalid metric expression \"{expression}{exp}\"");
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
                    Unary u = ParseUnaryExponent(token);
                    u.Exponent *= exponent;
                    unaries.Add(u);
                }
            }

            string next() => position < tokens.Count ? tokens[position] : null;

            ArgumentException invalid() => new ArgumentException($"Invalid metric expression \"{expression}\"");
        }

        public static IEnumerable<Unary> ToUnaryTokens(string expression)
        {
            return ParseTokens(Tokenize(expression), expression);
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
