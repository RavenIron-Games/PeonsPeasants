#nullable disable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PeonsPeasants.Npcs
{
    // A small JSON reader for the world's NPC and routes files (peonspeasants-npcs.json, peonspeasants-routes.json). Pure, so the off-game harness can
    // run it too: objects, arrays, strings, numbers, booleans and null are all it has to read. Objects come back as Dictionary<string, object>, arrays
    // as List<object>, numbers as double.
    internal static class NpcJson
    {
        internal static object Parse(string text)
        {
            var r = new Reader(text);
            r.Skip();
            object v = r.Value();
            r.Skip();
            if (r.Pos != text.Length) throw new FormatException($"JSON: text after the value at {r.Pos}");
            return v;
        }

        internal static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object> ?? new Dictionary<string, object>();
        internal static List<object> Arr(object o) => o as List<object> ?? new List<object>();

        internal static string Str(Dictionary<string, object> o, string key, string def = "") => o.TryGetValue(key, out object v) && v is string s ? s : def;
        internal static double Num(Dictionary<string, object> o, string key, double def = 0) => o.TryGetValue(key, out object v) && v is double d ? d : def;
        internal static int Int(Dictionary<string, object> o, string key, int def = 0) => o.TryGetValue(key, out object v) && v is double d ? (int)Math.Round(d) : def;
        internal static bool Bool(Dictionary<string, object> o, string key, bool def = false) => o.TryGetValue(key, out object v) && v is bool b ? b : def;

        private sealed class Reader
        {
            private readonly string _s;
            internal int Pos;

            internal Reader(string s) { _s = s; }

            internal void Skip()
            {
                while (Pos < _s.Length && char.IsWhiteSpace(_s[Pos])) Pos++;
            }

            private char Peek() => Pos < _s.Length ? _s[Pos] : '\0';

            private void Expect(char c)
            {
                if (Peek() != c) throw new FormatException($"JSON: expected '{c}' at {Pos}");
                Pos++;
            }

            internal object Value()
            {
                Skip();
                char c = Peek();
                if (c == '{') return Object();
                if (c == '[') return Array();
                if (c == '"') return String();
                if (c == 't') { Literal("true"); return true; }
                if (c == 'f') { Literal("false"); return false; }
                if (c == 'n') { Literal("null"); return null; }
                return Number();
            }

            private void Literal(string word)
            {
                if (string.CompareOrdinal(_s, Pos, word, 0, word.Length) != 0) throw new FormatException($"JSON: bad literal at {Pos}");
                Pos += word.Length;
            }

            private Dictionary<string, object> Object()
            {
                var o = new Dictionary<string, object>();
                Expect('{');
                Skip();
                if (Peek() == '}') { Pos++; return o; }
                while (true)
                {
                    Skip();
                    string key = String();
                    Skip();
                    Expect(':');
                    o[key] = Value();
                    Skip();
                    if (Peek() == ',') { Pos++; continue; }
                    Expect('}');
                    return o;
                }
            }

            private List<object> Array()
            {
                var a = new List<object>();
                Expect('[');
                Skip();
                if (Peek() == ']') { Pos++; return a; }
                while (true)
                {
                    a.Add(Value());
                    Skip();
                    if (Peek() == ',') { Pos++; continue; }
                    Expect(']');
                    return a;
                }
            }

            private string String()
            {
                Expect('"');
                var sb = new StringBuilder();
                while (true)
                {
                    if (Pos >= _s.Length) throw new FormatException("JSON: unterminated string");
                    char c = _s[Pos++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    char e = Pos < _s.Length ? _s[Pos++] : '\0';
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (Pos + 4 > _s.Length) throw new FormatException("JSON: bad \\u escape");
                            sb.Append((char)int.Parse(_s.Substring(Pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            Pos += 4;
                            break;
                        default: sb.Append(e); break;   // \" \\ \/
                    }
                }
            }

            private double Number()
            {
                int start = Pos;
                while (Pos < _s.Length && "+-0123456789.eE".IndexOf(_s[Pos]) >= 0) Pos++;
                if (Pos == start) throw new FormatException($"JSON: unexpected '{Peek()}' at {Pos}");
                return double.Parse(_s.Substring(start, Pos - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            }
        }
    }
}
