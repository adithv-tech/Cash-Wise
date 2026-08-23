using System;
using System.Globalization;
using System.Text;

namespace Islebound.Core.Serialization
{
    /// <summary>Thrown when a save file is not valid JSON. The message carries the offset.</summary>
    public sealed class JsonParseException : Exception
    {
        public JsonParseException(string message, int index)
            : base(message + " (at index " + index.ToString(CultureInfo.InvariantCulture) + ")")
        {
            Index = index;
        }

        public int Index { get; private set; }
    }

    /// <summary>Recursive-descent JSON reader producing a <see cref="JsonValue"/> tree.</summary>
    public static class JsonParser
    {
        private const int MaxDepth = 64;

        public static JsonValue Parse(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                throw new JsonParseException("Empty document", 0);
            }

            int index = 0;
            JsonValue value = ParseValue(text, ref index, 0);
            SkipWhitespace(text, ref index);

            if (index < text.Length)
            {
                throw new JsonParseException("Trailing content after the root value", index);
            }

            return value;
        }

        /// <summary>Non-throwing variant for loading a save that may be corrupt.</summary>
        public static bool TryParse(string text, out JsonValue value)
        {
            try
            {
                value = Parse(text);
                return true;
            }
            catch (JsonParseException)
            {
                value = null;
                return false;
            }
        }

        private static JsonValue ParseValue(string text, ref int index, int depth)
        {
            // A hand-edited or malicious save must not blow the stack.
            if (depth > MaxDepth)
            {
                throw new JsonParseException("Maximum nesting depth exceeded", index);
            }

            SkipWhitespace(text, ref index);

            if (index >= text.Length)
            {
                throw new JsonParseException("Unexpected end of document", index);
            }

            char c = text[index];
            switch (c)
            {
                case '{': return ParseObject(text, ref index, depth);
                case '[': return ParseArray(text, ref index, depth);
                case '"': return JsonValue.From(ParseString(text, ref index));
                case 't': return ParseLiteral(text, ref index, "true", JsonValue.From(true));
                case 'f': return ParseLiteral(text, ref index, "false", JsonValue.From(false));
                case 'n': return ParseLiteral(text, ref index, "null", JsonValue.Null());
                default: return ParseNumber(text, ref index);
            }
        }

        private static JsonValue ParseObject(string text, ref int index, int depth)
        {
            JsonValue result = JsonValue.NewObject();
            index++; // consume '{'

            SkipWhitespace(text, ref index);
            if (index < text.Length && text[index] == '}')
            {
                index++;
                return result;
            }

            while (true)
            {
                SkipWhitespace(text, ref index);

                if (index >= text.Length || text[index] != '"')
                {
                    throw new JsonParseException("Expected an object key", index);
                }

                string key = ParseString(text, ref index);

                SkipWhitespace(text, ref index);
                if (index >= text.Length || text[index] != ':')
                {
                    throw new JsonParseException("Expected ':' after an object key", index);
                }

                index++;
                result.Set(key, ParseValue(text, ref index, depth + 1));

                SkipWhitespace(text, ref index);
                if (index >= text.Length)
                {
                    throw new JsonParseException("Unterminated object", index);
                }

                if (text[index] == ',')
                {
                    index++;
                    continue;
                }

                if (text[index] == '}')
                {
                    index++;
                    return result;
                }

                throw new JsonParseException("Expected ',' or '}' in object", index);
            }
        }

        private static JsonValue ParseArray(string text, ref int index, int depth)
        {
            JsonValue result = JsonValue.NewArray();
            index++; // consume '['

            SkipWhitespace(text, ref index);
            if (index < text.Length && text[index] == ']')
            {
                index++;
                return result;
            }

            while (true)
            {
                result.Add(ParseValue(text, ref index, depth + 1));

                SkipWhitespace(text, ref index);
                if (index >= text.Length)
                {
                    throw new JsonParseException("Unterminated array", index);
                }

                if (text[index] == ',')
                {
                    index++;
                    continue;
                }

                if (text[index] == ']')
                {
                    index++;
                    return result;
                }

                throw new JsonParseException("Expected ',' or ']' in array", index);
            }
        }

        private static string ParseString(string text, ref int index)
        {
            index++; // consume opening quote
            StringBuilder builder = new StringBuilder();

            while (index < text.Length)
            {
                char c = text[index++];

                if (c == '"')
                {
                    return builder.ToString();
                }

                if (c != '\\')
                {
                    builder.Append(c);
                    continue;
                }

                if (index >= text.Length)
                {
                    break;
                }

                char escape = text[index++];
                switch (escape)
                {
                    case '"': builder.Append('"'); break;
                    case '\\': builder.Append('\\'); break;
                    case '/': builder.Append('/'); break;
                    case 'b': builder.Append('\b'); break;
                    case 'f': builder.Append('\f'); break;
                    case 'n': builder.Append('\n'); break;
                    case 'r': builder.Append('\r'); break;
                    case 't': builder.Append('\t'); break;
                    case 'u':
                        if (index + 4 > text.Length)
                        {
                            throw new JsonParseException("Truncated unicode escape", index);
                        }

                        builder.Append((char)Convert.ToInt32(text.Substring(index, 4), 16));
                        index += 4;
                        break;

                    default:
                        throw new JsonParseException("Unknown escape sequence '\\" + escape + "'", index);
                }
            }

            throw new JsonParseException("Unterminated string", index);
        }

        private static JsonValue ParseNumber(string text, ref int index)
        {
            int start = index;

            if (index < text.Length && (text[index] == '-' || text[index] == '+'))
            {
                index++;
            }

            while (index < text.Length)
            {
                char c = text[index];
                bool numeric = (c >= '0' && c <= '9') || c == '.' || c == 'e' || c == 'E'
                    || c == '+' || c == '-';

                if (!numeric)
                {
                    break;
                }

                index++;
            }

            string slice = text.Substring(start, index - start);
            double value;

            if (!double.TryParse(
                slice, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                throw new JsonParseException("Invalid number '" + slice + "'", start);
            }

            return JsonValue.From(value);
        }

        private static JsonValue ParseLiteral(
            string text, ref int index, string literal, JsonValue value)
        {
            if (index + literal.Length > text.Length
                || string.CompareOrdinal(text, index, literal, 0, literal.Length) != 0)
            {
                throw new JsonParseException("Expected '" + literal + "'", index);
            }

            index += literal.Length;
            return value;
        }

        private static void SkipWhitespace(string text, ref int index)
        {
            while (index < text.Length)
            {
                char c = text[index];
                if (c != ' ' && c != '\t' && c != '\n' && c != '\r')
                {
                    return;
                }

                index++;
            }
        }
    }
}
