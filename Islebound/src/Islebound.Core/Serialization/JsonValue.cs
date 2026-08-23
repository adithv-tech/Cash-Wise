using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Islebound.Core.Serialization
{
    public enum JsonType
    {
        Null = 0,
        Boolean,
        Number,
        String,
        Array,
        Object
    }

    /// <summary>
    /// A minimal JSON document tree.
    ///
    /// Written by hand rather than pulled from a package for two reasons: the save format in the
    /// GDD is nested and heterogeneous, which Unity's <c>JsonUtility</c> cannot express (no
    /// dictionaries, no polymorphism, no nullables), and the core assembly is meant to build and
    /// be tested with no third-party dependency at all.
    /// </summary>
    public sealed class JsonValue
    {
        private readonly List<JsonValue> array;
        private readonly Dictionary<string, JsonValue> members;
        private readonly double number;
        private readonly bool boolean;
        private readonly string text;

        private JsonValue(JsonType type)
        {
            Type = type;

            if (type == JsonType.Array)
            {
                array = new List<JsonValue>();
            }
            else if (type == JsonType.Object)
            {
                members = new Dictionary<string, JsonValue>(StringComparer.Ordinal);
                Order = new List<string>();
            }
        }

        private JsonValue(double value) : this(JsonType.Number) { number = value; }

        private JsonValue(bool value) : this(JsonType.Boolean) { boolean = value; }

        private JsonValue(string value) : this(JsonType.String) { text = value; }

        public JsonType Type { get; private set; }

        /// <summary>Insertion order of object keys, so written files stay diff-friendly.</summary>
        internal List<string> Order { get; private set; }

        public static JsonValue Null() { return new JsonValue(JsonType.Null); }

        public static JsonValue NewObject() { return new JsonValue(JsonType.Object); }

        public static JsonValue NewArray() { return new JsonValue(JsonType.Array); }

        public static JsonValue From(string value)
        {
            return value == null ? Null() : new JsonValue(value);
        }

        public static JsonValue From(double value) { return new JsonValue(value); }

        public static JsonValue From(float value) { return new JsonValue(value); }

        public static JsonValue From(int value) { return new JsonValue((double)value); }

        public static JsonValue From(uint value) { return new JsonValue((double)value); }

        public static JsonValue From(bool value) { return new JsonValue(value); }

        public int Count
        {
            get
            {
                if (Type == JsonType.Array) { return array.Count; }
                if (Type == JsonType.Object) { return members.Count; }
                return 0;
            }
        }

        public IEnumerable<string> Keys { get { return Order ?? (IEnumerable<string>)new string[0]; } }

        /// <summary>Array element access. Out-of-range reads return a null value rather than throwing,
        /// so a truncated or hand-edited save degrades instead of crashing the load.</summary>
        public JsonValue this[int index]
        {
            get
            {
                if (Type != JsonType.Array || index < 0 || index >= array.Count)
                {
                    return Null();
                }

                return array[index];
            }
        }

        /// <summary>Object member access; a missing key reads as null for the same reason.</summary>
        public JsonValue this[string key]
        {
            get
            {
                JsonValue value;
                if (Type != JsonType.Object || key == null || !members.TryGetValue(key, out value))
                {
                    return Null();
                }

                return value;
            }
        }

        public bool Has(string key)
        {
            return Type == JsonType.Object && key != null && members.ContainsKey(key);
        }

        public JsonValue Add(JsonValue value)
        {
            if (Type == JsonType.Array)
            {
                array.Add(value ?? Null());
            }

            return this;
        }

        public JsonValue Set(string key, JsonValue value)
        {
            if (Type != JsonType.Object || string.IsNullOrEmpty(key))
            {
                return this;
            }

            if (!members.ContainsKey(key))
            {
                Order.Add(key);
            }

            members[key] = value ?? Null();
            return this;
        }

        public JsonValue Set(string key, string value) { return Set(key, From(value)); }

        public JsonValue Set(string key, float value) { return Set(key, From(value)); }

        public JsonValue Set(string key, int value) { return Set(key, From(value)); }

        public JsonValue Set(string key, uint value) { return Set(key, From(value)); }

        public JsonValue Set(string key, bool value) { return Set(key, From(value)); }

        public bool AsBool(bool fallback)
        {
            if (Type == JsonType.Boolean) { return boolean; }
            if (Type == JsonType.Number) { return System.Math.Abs(number) > double.Epsilon; }
            return fallback;
        }

        public float AsFloat(float fallback)
        {
            return Type == JsonType.Number ? (float)number : fallback;
        }

        /// <summary>
        /// Full-precision read. Values that do not survive a float32 round-trip — the 32-bit RNG
        /// state above all — must be read and written through this rather than <see cref="AsFloat"/>.
        /// </summary>
        public double AsDouble(double fallback)
        {
            return Type == JsonType.Number ? number : fallback;
        }

        public int AsInt(int fallback)
        {
            return Type == JsonType.Number ? (int)System.Math.Round(number) : fallback;
        }

        public uint AsUInt(uint fallback)
        {
            if (Type != JsonType.Number || number < 0d || number > uint.MaxValue)
            {
                return fallback;
            }

            return (uint)System.Math.Round(number);
        }

        public string AsString(string fallback)
        {
            if (Type == JsonType.String) { return text; }
            if (Type == JsonType.Number) { return number.ToString(CultureInfo.InvariantCulture); }
            if (Type == JsonType.Boolean) { return boolean ? "true" : "false"; }
            return fallback;
        }

        public IEnumerable<JsonValue> Items
        {
            get
            {
                if (Type != JsonType.Array)
                {
                    yield break;
                }

                for (int i = 0; i < array.Count; i++)
                {
                    yield return array[i];
                }
            }
        }

        public override string ToString() { return JsonWriter.Write(this, false); }
    }

    /// <summary>Serialises a <see cref="JsonValue"/> tree to text.</summary>
    public static class JsonWriter
    {
        public static string Write(JsonValue value, bool pretty)
        {
            StringBuilder builder = new StringBuilder(512);
            WriteValue(builder, value ?? JsonValue.Null(), pretty, 0);
            return builder.ToString();
        }

        private static void WriteValue(StringBuilder builder, JsonValue value, bool pretty, int depth)
        {
            switch (value.Type)
            {
                case JsonType.Null:
                    builder.Append("null");
                    break;

                case JsonType.Boolean:
                    builder.Append(value.AsBool(false) ? "true" : "false");
                    break;

                case JsonType.Number:
                    WriteNumber(builder, value);
                    break;

                case JsonType.String:
                    WriteString(builder, value.AsString(string.Empty));
                    break;

                case JsonType.Array:
                    WriteArray(builder, value, pretty, depth);
                    break;

                case JsonType.Object:
                    WriteObject(builder, value, pretty, depth);
                    break;
            }
        }

        private static void WriteNumber(StringBuilder builder, JsonValue value)
        {
            // Deliberately double, not float: a uint RNG state above 2^24 does not survive a
            // float32 round-trip, and a rounded seed silently changes the whole future of a
            // reloaded world.
            double number = value.AsDouble(0d);

            // "R" round-trips exactly; the invariant culture keeps decimal points from becoming
            // commas on a European machine, which would corrupt every save file written there.
            if (number == System.Math.Floor(number) && System.Math.Abs(number) < 1e15d)
            {
                builder.Append(((long)number).ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                builder.Append(number.ToString("R", CultureInfo.InvariantCulture));
            }
        }

        private static void WriteString(StringBuilder builder, string text)
        {
            builder.Append('"');

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                switch (c)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\b': builder.Append("\\b"); break;
                    case '\f': builder.Append("\\f"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (c < ' ')
                        {
                            builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            builder.Append(c);
                        }

                        break;
                }
            }

            builder.Append('"');
        }

        private static void WriteArray(StringBuilder builder, JsonValue value, bool pretty, int depth)
        {
            if (value.Count == 0)
            {
                builder.Append("[]");
                return;
            }

            builder.Append('[');
            int index = 0;

            foreach (JsonValue item in value.Items)
            {
                if (index++ > 0)
                {
                    builder.Append(',');
                }

                NewLine(builder, pretty, depth + 1);
                WriteValue(builder, item, pretty, depth + 1);
            }

            NewLine(builder, pretty, depth);
            builder.Append(']');
        }

        private static void WriteObject(StringBuilder builder, JsonValue value, bool pretty, int depth)
        {
            if (value.Count == 0)
            {
                builder.Append("{}");
                return;
            }

            builder.Append('{');
            int index = 0;

            foreach (string key in value.Keys)
            {
                if (index++ > 0)
                {
                    builder.Append(',');
                }

                NewLine(builder, pretty, depth + 1);
                WriteString(builder, key);
                builder.Append(pretty ? ": " : ":");
                WriteValue(builder, value[key], pretty, depth + 1);
            }

            NewLine(builder, pretty, depth);
            builder.Append('}');
        }

        private static void NewLine(StringBuilder builder, bool pretty, int depth)
        {
            if (!pretty)
            {
                return;
            }

            builder.Append('\n');
            builder.Append(' ', depth * 2);
        }
    }
}
