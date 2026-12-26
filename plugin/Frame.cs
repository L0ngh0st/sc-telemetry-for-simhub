// Reads one telemetry frame (the bridge's JSON) into schema paths, and reads values back out of it.
// The JSON is read with Newtonsoft.Json, which SimHub already ships. Uses nothing else from SimHub,
// so plugin.Tests compiles this file on its own.
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace StarCitizenTelemetry
{
    static class Frame
    {
        const int MaxItems = 8;    // a list of plain values gives path.0 to path.7 (matches gen_fields.py)
        const string Countermeasures = "weapons.countermeasures";

        /// Reads one frame into schema paths: {"a":{"b":1}} gives a.b = 1. A list gives path.count, and its first
        /// values when they are plain. Numbers become double. Returns null when the packet is not a JSON object.
        public static Dictionary<string, object> Read(byte[] packet)
        {
            var values = new Dictionary<string, object>();
            try
            {
                using (var text = new StreamReader(new MemoryStream(packet), Encoding.UTF8))
                using (var json = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None, MaxDepth = 64 })
                {
                    if (Next(json) != JsonToken.StartObject) return null;
                    ReadObject(json, "", values);
                    return json.Read() ? null : values;
                }
            }
            catch (Exception e) when (e is JsonException || e is OverflowException)
            {
                return null;
            }
        }

        static void ReadObject(JsonTextReader json, string prefix, Dictionary<string, object> values)
        {
            while (Next(json) == JsonToken.PropertyName)
            {
                string path = prefix + json.Value;
                switch (Next(json))
                {
                    case JsonToken.StartObject: ReadObject(json, path + ".", values); break;
                    case JsonToken.StartArray: ReadList(json, path, values); break;
                    default: values[path] = Plain(json); break;
                }
            }
        }

        static void ReadList(JsonTextReader json, string path, Dictionary<string, object> values)
        {
            int count = 0;
            for (JsonToken token = Next(json); token != JsonToken.EndArray; token = Next(json), count++)
            {
                if (token == JsonToken.StartObject && path == Countermeasures) AddCharges(json, values);
                else if (token == JsonToken.StartObject || token == JsonToken.StartArray) json.Skip();
                else if (count < MaxItems) values[path + "." + count.ToString(CultureInfo.InvariantCulture)] = Plain(json);
            }
            values[path + ".count"] = (double)count;
        }

        /// One countermeasure pod: adds its charges to the ship's decoys or noise.
        static void AddCharges(JsonTextReader json, Dictionary<string, object> values)
        {
            var pod = new Dictionary<string, object>();
            ReadObject(json, "", pod);
            string type = Text(pod, "type");
            string total = type.EndsWith("_DECOY", StringComparison.Ordinal) ? ".decoys" : type.EndsWith("_NOISE", StringComparison.Ordinal) ? ".noise" : null;
            if (total != null) values[Countermeasures + total] = Number(values, Countermeasures + total) + Number(pod, "amount");
        }

        static object Plain(JsonTextReader json)
        {
            if (json.TokenType != JsonToken.Integer) return json.Value;
            return double.Parse(Convert.ToString(json.Value, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        /// A number from a frame. Yes or no reads 1 or 0; int64 values, sent as text, are parsed. False when the value
        /// is missing, is other text, or is not finite (NaN, infinity), whether it came as a number or as text.
        public static bool TryNumber(Dictionary<string, object> frame, string path, out double value)
        {
            object v;
            double d;
            value = 0.0;
            if (!frame.TryGetValue(path, out v)) return false;
            if (v is bool) d = (bool)v ? 1.0 : 0.0;
            else if (v is double) d = (double)v;
            else if (!(v is string text && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out d))) return false;
            if (double.IsNaN(d) || double.IsInfinity(d)) return false;
            value = d;
            return true;
        }

        /// A number from a frame, or 0 when there is none (see TryNumber).
        public static double Number(Dictionary<string, object> frame, string path)
        {
            double value;
            return TryNumber(frame, path, out value) ? value : 0.0;
        }

        /// Yes or no, read as its property reads it: true, or a number above 0.5. The bridge sends true or false.
        public static bool Flag(Dictionary<string, object> frame, string path)
        {
            return Number(frame, path) > 0.5;
        }

        /// A text from a frame (enum names are sent as text), or empty when there is none.
        public static string Text(Dictionary<string, object> frame, string path)
        {
            object v;
            return frame.TryGetValue(path, out v) ? v as string ?? "" : "";
        }

        /// The next token. A packet that was cut short ends early, which is an error here.
        static JsonToken Next(JsonTextReader json)
        {
            if (!json.Read()) throw new JsonReaderException("The packet ends too early.");
            return json.TokenType;
        }
    }
}
