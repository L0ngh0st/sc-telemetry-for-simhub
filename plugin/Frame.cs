// Reads one telemetry frame (the bridge's JSON) into schema paths.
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
                if (token == JsonToken.StartObject || token == JsonToken.StartArray) json.Skip();
                else if (count < MaxItems) values[path + "." + count.ToString(CultureInfo.InvariantCulture)] = Plain(json);
            }
            values[path + ".count"] = (double)count;
        }

        static object Plain(JsonTextReader json)
        {
            if (json.TokenType != JsonToken.Integer) return json.Value;
            return double.Parse(Convert.ToString(json.Value, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        /// The next token. A packet that was cut short ends early, which is an error here.
        static JsonToken Next(JsonTextReader json)
        {
            if (!json.Read()) throw new JsonReaderException("The packet ends too early.");
            return json.TokenType;
        }
    }
}
