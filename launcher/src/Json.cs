// Json.cs - 极简 JSON 读写器
//
// 为什么不直接用 JavaScriptSerializer：
//   1) 它会把中文转义成 \uXXXX，config.json 就再也看不懂了；
//   2) 它输出的数字格式不受控，6.0 会变成 6，回写时会改动用户的原始文件；
//   3) 它没有缩进选项。
// 本启动器的原则是"只改我管的键，其它一个字节都不动"，所以需要一个能
// 保持人类可读格式的实现。
//
// 支持 JSON 的完整子集（对象/数组/字符串/数字/true/false/null），
// 足够处理 config.json 这种配置文件。

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Oh2Launcher
{
    /// <summary>解析结果：Dictionary&lt;string,object&gt; / List&lt;object&gt; / string / double / bool / null</summary>
    public static class Json
    {
        public static object Parse(string text)
        {
            if (text == null) throw new ArgumentNullException("text");
            int pos = 0;
            object value = ParseValue(text, ref pos);
            SkipWhitespace(text, ref pos);
            if (pos < text.Length)
                throw new JsonException("多余的内容，位置 " + pos);
            return value;
        }

        static object ParseValue(string s, ref int pos)
        {
            SkipWhitespace(s, ref pos);
            if (pos >= s.Length) throw new JsonException("意外的结尾");
            char c = s[pos];
            if (c == '{') return ParseObject(s, ref pos);
            if (c == '[') return ParseArray(s, ref pos);
            if (c == '"') return ParseString(s, ref pos);
            if (c == 't') { Expect(s, ref pos, "true"); return true; }
            if (c == 'f') { Expect(s, ref pos, "false"); return false; }
            if (c == 'n') { Expect(s, ref pos, "null"); return null; }
            return ParseNumber(s, ref pos);
        }

        static Dictionary<string, object> ParseObject(string s, ref int pos)
        {
            var result = new Dictionary<string, object>();
            pos++; // {
            SkipWhitespace(s, ref pos);
            if (pos < s.Length && s[pos] == '}') { pos++; return result; }
            while (true)
            {
                SkipWhitespace(s, ref pos);
                string key = ParseString(s, ref pos);
                SkipWhitespace(s, ref pos);
                if (pos >= s.Length || s[pos] != ':') throw new JsonException("缺少冒号，位置 " + pos);
                pos++;
                result[key] = ParseValue(s, ref pos);
                SkipWhitespace(s, ref pos);
                if (pos >= s.Length) throw new JsonException("对象未闭合");
                if (s[pos] == ',') { pos++; continue; }
                if (s[pos] == '}') { pos++; return result; }
                throw new JsonException("对象内出现意外字符 '" + s[pos] + "'，位置 " + pos);
            }
        }

        static List<object> ParseArray(string s, ref int pos)
        {
            var result = new List<object>();
            pos++; // [
            SkipWhitespace(s, ref pos);
            if (pos < s.Length && s[pos] == ']') { pos++; return result; }
            while (true)
            {
                result.Add(ParseValue(s, ref pos));
                SkipWhitespace(s, ref pos);
                if (pos >= s.Length) throw new JsonException("数组未闭合");
                if (s[pos] == ',') { pos++; continue; }
                if (s[pos] == ']') { pos++; return result; }
                throw new JsonException("数组内出现意外字符 '" + s[pos] + "'，位置 " + pos);
            }
        }

        static string ParseString(string s, ref int pos)
        {
            if (s[pos] != '"') throw new JsonException("期望字符串，位置 " + pos);
            pos++;
            var sb = new StringBuilder();
            while (pos < s.Length)
            {
                char c = s[pos++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (pos >= s.Length) break;
                char esc = s[pos++];
                switch (esc)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (pos + 4 > s.Length) throw new JsonException("\\u 转义不完整");
                        sb.Append((char)Convert.ToInt32(s.Substring(pos, 4), 16));
                        pos += 4;
                        break;
                    default: throw new JsonException("未知转义 \\" + esc);
                }
            }
            throw new JsonException("字符串未闭合");
        }

        static JsonNumber ParseNumber(string s, ref int pos)
        {
            int start = pos;
            if (pos < s.Length && (s[pos] == '-' || s[pos] == '+')) pos++;
            while (pos < s.Length && (char.IsDigit(s[pos]) || s[pos] == '.' ||
                   s[pos] == 'e' || s[pos] == 'E' || s[pos] == '-' || s[pos] == '+')) pos++;
            if (pos == start) throw new JsonException("无法识别的值，位置 " + start);
            string token = s.Substring(start, pos - start);
            double d;
            if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                throw new JsonException("数字格式错误: " + token);
            bool wasFloat = token.IndexOf('.') >= 0 || token.IndexOf('e') >= 0 || token.IndexOf('E') >= 0;
            return new JsonNumber(d, wasFloat);
        }

        static void Expect(string s, ref int pos, string literal)
        {
            if (pos + literal.Length > s.Length || s.Substring(pos, literal.Length) != literal)
                throw new JsonException("期望 " + literal + "，位置 " + pos);
            pos += literal.Length;
        }

        static void SkipWhitespace(string s, ref int pos)
        {
            while (pos < s.Length && (s[pos] == ' ' || s[pos] == '\t' || s[pos] == '\r' || s[pos] == '\n')) pos++;
        }

        // ------------------------------------------------------------------
        // 输出：两空格缩进，中文原样，数字用最短表示
        // ------------------------------------------------------------------
        public static string Write(object value)
        {
            return Write(value, false, "\r\n");
        }

        /// <summary>
        /// 输出 JSON，尽量保持原文件的书写风格。
        ///
        /// 为什么在意：config.json 用的是 LF 换行、每个成员结尾是 ", "（逗号
        /// 加空格）、文件以 "}\n" 收尾。如果启动器按 CRLF、不带空格重写，
        /// 内容虽然一模一样，但整个文件每一行都会在 diff 里显示成改动，
        /// 用户会以为启动器乱改了配置。
        ///
        /// trailingSpace  成员之间写成 ", " 而不是 ","
        /// newline        换行符，"\n" 或 "\r\n"
        /// </summary>
        public static string Write(object value, bool trailingSpace, string newline)
        {
            _trailingSpace = trailingSpace;
            _newline = string.IsNullOrEmpty(newline) ? "\r\n" : newline;
            var sb = new StringBuilder();
            WriteValue(sb, value, 0);
            sb.Append(_newline);
            return sb.ToString();
        }

        [ThreadStatic]
        static bool _trailingSpace;

        [ThreadStatic]
        static string _newline = "\r\n";

        static void WriteValue(StringBuilder sb, object value, int depth)
        {
            if (value == null) { sb.Append("null"); return; }
            if (value is JsonNumber)
            {
                var jn = (JsonNumber)value;
                sb.Append(FormatNumber(jn.Value, jn.WasFloat));
                return;
            }
            var dict = value as IDictionary<string, object>;
            if (dict != null) { WriteObject(sb, dict, depth); return; }
            var list = value as IList<object>;
            if (list != null) { WriteArray(sb, list, depth); return; }
            if (value is bool) { sb.Append((bool)value ? "true" : "false"); return; }
            if (value is string) { WriteString(sb, (string)value); return; }
            if (value is double) { sb.Append(FormatNumber((double)value, false)); return; }
            if (value is float) { sb.Append(FormatNumber((float)value, false)); return; }
            if (value is int || value is long || value is short || value is byte)
            {
                sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            }
            if (value is decimal) { sb.Append(((decimal)value).ToString(CultureInfo.InvariantCulture)); return; }
            WriteString(sb, Convert.ToString(value, CultureInfo.InvariantCulture));
        }

        static void WriteObject(StringBuilder sb, IDictionary<string, object> dict, int depth)
        {
            if (dict.Count == 0) { sb.Append("{}"); return; }
            sb.Append('{').Append(_newline);
            int index = 0, total = dict.Count;
            foreach (var kv in dict)
            {
                Indent(sb, depth + 1);
                WriteString(sb, kv.Key);
                sb.Append(": ");
                WriteValue(sb, kv.Value, depth + 1);
                // 最后一个成员后面不加逗号，与手写/工具生成的配置一致
                if (index < total - 1)
                {
                    sb.Append(',');
                    if (_trailingSpace) sb.Append(' ');
                }
                sb.Append(_newline);
                index++;
            }
            Indent(sb, depth);
            sb.Append('}');
        }

        static void WriteArray(StringBuilder sb, IList<object> list, int depth)
        {
            if (list.Count == 0) { sb.Append("[]"); return; }
            sb.Append('[').Append(_newline);
            for (int i = 0; i < list.Count; i++)
            {
                Indent(sb, depth + 1);
                WriteValue(sb, list[i], depth + 1);
                if (i < list.Count - 1)
                {
                    sb.Append(',');
                    if (_trailingSpace) sb.Append(' ');
                }
                sb.Append(_newline);
            }
            Indent(sb, depth);
            sb.Append(']');
        }

        static void Indent(StringBuilder sb, int depth)
        {
            sb.Append(' ', depth * 2);
        }

        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        // 控制字符必须转义；其余（含中文）原样输出
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        /// <summary>
        /// 数字输出。
        /// wasFloat 为 true 且是整数值时，补回 ".0"，让没改过的 `20.0` 原样保留。
        /// </summary>
        static string FormatNumber(double d, bool wasFloat)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) return "0";
            if (Math.Abs(d - Math.Round(d)) < 1e-9 && Math.Abs(d) < 1e15)
            {
                string integer = ((long)Math.Round(d)).ToString(CultureInfo.InvariantCulture);
                return wasFloat ? integer + ".0" : integer;
            }
            return d.ToString("R", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// 一个 JSON 数字，并记住它原本是否带小数点。
    ///
    /// 为什么需要：config.json 里大量写着 `20.0`、`0.5` 这样的浮点值。
    /// 如果统一按 double 读写，`20.0` 会被写成 `20` —— 数值没变、Python 也
    /// 照样能读，但整个文件看起来被改过一遍，用户会以为启动器动了手脚。
    /// 记住原始写法，没改过的数字就能一个字符都不变地写回去。
    /// </summary>
    public struct JsonNumber
    {
        public double Value;
        public bool WasFloat;      // 原文里有 '.' 或 'e'

        public JsonNumber(double value, bool wasFloat)
        {
            Value = value;
            WasFloat = wasFloat;
        }
    }

    public class JsonException : Exception
    {
        public JsonException(string message) : base(message) { }
    }
}

