// One value of a recorded flight, over its whole length, in a fixed amount of memory: a flight of an hour takes no more than one of a minute.
// Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using System;
using System.Collections.Generic;

namespace StarCitizenTelemetry
{
    /// The lowest and the highest value in each short slice of the flight. A spike is never lost, only its exact moment.
    sealed class Curve
    {
        const int Most = 1000;
        /// A value older than this, in seconds, is not the value now (Feed counts it as not connected).
        const double Quiet = 0.5;

        readonly List<double> low = new List<double>(), high = new List<double>();

        /// The length of a slice, in seconds. It doubles each time the flight outgrows the list.
        public double Slice { get; private set; } = 0.1;
        public double Lowest { get; private set; } = double.NaN;
        public double Highest { get; private set; } = double.NaN;
        public int Count { get { return low.Count; } }
        /// The game sent this value at least once.
        public bool Sent { get { return !double.IsNaN(Lowest); } }

        public void Add(double at, double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return;
            int i = (int)(at / Slice);
            while (i >= Most) { Halve(); i = (int)(at / Slice); }
            while (low.Count <= i) { low.Add(double.NaN); high.Add(double.NaN); }
            low[i] = Least(low[i], value);
            high[i] = Greatest(high[i], value);
            Lowest = Least(Lowest, value);
            Highest = Greatest(Highest, value);
        }

        void Halve()
        {
            for (int i = 0; i < low.Count; i += 2)
            {
                bool pair = i + 1 < low.Count;
                low[i / 2] = pair ? Least(low[i], low[i + 1]) : low[i];
                high[i / 2] = pair ? Greatest(high[i], high[i + 1]) : high[i];
            }
            int left = (low.Count + 1) / 2;
            low.RemoveRange(left, low.Count - left);
            high.RemoveRange(left, high.Count - left);
            Slice *= 2;
        }

        static double Least(double a, double b) { return double.IsNaN(a) || b < a ? b : a; }
        static double Greatest(double a, double b) { return double.IsNaN(a) || b > a ? b : a; }

        /// One slice, by its number. False when nothing came in it.
        public bool Read(int i, out double lowest, out double highest)
        {
            bool any = i >= 0 && i < low.Count && !double.IsNaN(low[i]);
            lowest = any ? low[i] : 0.0;
            highest = any ? high[i] : 0.0;
            return any;
        }

        /// The value at this moment, in seconds: the last slice that holds one, unless it is too old.
        public bool At(double seconds, out double lowest, out double highest)
        {
            int last = Math.Min((int)(seconds / Slice), low.Count - 1);
            for (int i = last; i >= 0 && seconds - (i + 1) * Slice < Quiet; i--)
                if (Read(i, out lowest, out highest)) return true;
            lowest = highest = 0.0;
            return false;
        }
    }
}
