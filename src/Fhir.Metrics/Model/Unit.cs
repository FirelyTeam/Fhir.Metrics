/*
* Copyright (c) 2014, Furore (info@furore.com) and contributors
* See the file CONTRIBUTORS for details.
*
* This file is licensed under the BSD 3-Clause license
*/

namespace Fhir.Metrics
{
    public class Unit
    {
        public string Dimension; // only for base units!
        public string Name;
        public string Symbol;

        /// <summary>
        /// Whether the unit can have a prefix, like the gram and unlike the minute
        /// </summary>
        public bool IsMetric { get; internal set; } = true;

        /// <summary>
        /// Whether the unit is an arbitrary unit, like [IU], which measures a dimension of its own
        /// </summary>
        public bool IsArbitrary { get; internal set; }

        /// <summary>
        /// Whether the unit is on a scale with an offset or a function, like Cel and [pH]
        /// </summary>
        public bool IsSpecial { get; internal set; }

        public Unit(string name, string symbol, string dimension)
        {
            this.Dimension = dimension;
            this.Name = name;
            this.Symbol = symbol;
        }

        public bool IsBase
        {
            get
            {
                return Dimension != null;
            }
        }

        public override string ToString()
        {
            return Symbol;
        }
    }
}
