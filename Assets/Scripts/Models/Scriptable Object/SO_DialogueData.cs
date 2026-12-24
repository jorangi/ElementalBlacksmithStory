using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ElementalBlacksmithStory.Core;
using UnityEngine;

namespace ElementalBlacksmithStory.Data
{
    /// <summary>
    /// 박싱 없이 대사 파라미터 값을 보관하는 경량 값 구조체
    /// </summary>
    public readonly struct DialogueValue : IEquatable<DialogueValue>
    {
        private enum ValueKind : byte
        {
            None = 0,
            String = 1,
            Long = 2,
            ULong = 3,
            Double = 4,
            Bool = 5
        }

        private readonly ValueKind _kind;
        private readonly string _stringValue;
        private readonly long _longValue;
        private readonly ulong _ulongValue;
        private readonly double _doubleValue;
        private readonly bool _boolValue;

        private DialogueValue(string value)
        {
            _kind = ValueKind.String;
            _stringValue = value;
            _longValue = 0;
            _ulongValue = 0;
            _doubleValue = 0.0;
            _boolValue = false;
        }

        private DialogueValue(long value)
        {
            _kind = ValueKind.Long;
            _stringValue = null;
            _longValue = value;
            _ulongValue = 0;
            _doubleValue = 0.0;
            _boolValue = false;
        }

        private DialogueValue(ulong value)
        {
            _kind = ValueKind.ULong;
            _stringValue = null;
            _longValue = 0;
            _ulongValue = value;
            _doubleValue = 0.0;
            _boolValue = false;
        }

        private DialogueValue(double value)
        {
            _kind = ValueKind.Double;
            _stringValue = null;
            _longValue = 0;
            _ulongValue = 0;
            _doubleValue = value;
            _boolValue = false;
        }

        private DialogueValue(bool value)
        {
            _kind = ValueKind.Bool;
            _stringValue = null;
            _longValue = 0;
            _ulongValue = 0;
            _doubleValue = 0.0;
            _boolValue = value;
        }

        public bool HasValue => _kind != ValueKind.None && (_kind != ValueKind.String || _stringValue != null);

        public static implicit operator DialogueValue(string value) => new DialogueValue(value);
        public static implicit operator DialogueValue(int value) => new DialogueValue((long)value);
        public static implicit operator DialogueValue(uint value) => new DialogueValue((ulong)value);
        public static implicit operator DialogueValue(long value) => new DialogueValue(value);
        public static implicit operator DialogueValue(ulong value) => new DialogueValue(value);
        public static implicit operator DialogueValue(float value) => new DialogueValue((double)value);
        public static implicit operator DialogueValue(double value) => new DialogueValue(value);
        public static implicit operator DialogueValue(bool value) => new DialogueValue(value);

        public bool TryGetDouble(out double value)
        {
            switch (_kind)
            {
                case ValueKind.Long:
                    value = _longValue;
                    return true;
                case ValueKind.ULong:
                    value = _ulongValue;
                    return true;
                case ValueKind.Double:
                    value = _doubleValue;
                    return true;
                case ValueKind.String:
                    return double.TryParse(_stringValue, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out value);
                default:
                    value = 0.0;
                    return false;
            }
        }

        public bool TryGetBool(out bool value)
        {
            switch (_kind)
            {
                case ValueKind.Bool:
                    value = _boolValue;
                    return true;
                case ValueKind.String:
                    return bool.TryParse(_stringValue, out value);
                default:
                    value = false;
                    return false;
            }
        }

        public bool IsTruthy()
        {
            switch (_kind)
            {
                case ValueKind.Bool:
                    return _boolValue;
                case ValueKind.Long:
                    return _longValue != 0;
                case ValueKind.ULong:
                    return _ulongValue != 0;
                case ValueKind.Double:
                    return Math.Abs(_doubleValue) > 0.0;
                case ValueKind.String:
                    return !string.IsNullOrEmpty(_stringValue) &&
                           !string.Equals(_stringValue, "false", StringComparison.OrdinalIgnoreCase);
                default:
                    return false;
            }
        }

        public void AppendTo(StringBuilder sb)
        {
            switch (_kind)
            {
                case ValueKind.String:
                    if (_stringValue != null) sb.Append(_stringValue);
                    break;
                case ValueKind.Long:
                    sb.Append(_longValue);
                    break;
                case ValueKind.ULong:
                    sb.Append(_ulongValue);
                    break;
                case ValueKind.Double:
                    sb.Append(_doubleValue);
                    break;
                case ValueKind.Bool:
                    sb.Append(_boolValue ? "True" : "False");
                    break;
            }
        }

        public override string ToString()
        {
            switch (_kind)
            {
                case ValueKind.String:
                    return _stringValue ?? string.Empty;
                case ValueKind.Long:
                    return _longValue.ToString();
                case ValueKind.ULong:
                    return _ulongValue.ToString();
                case ValueKind.Double:
                    return _doubleValue.ToString();
                case ValueKind.Bool:
                    return _boolValue ? "True" : "False";
                default:
                    return string.Empty;
            }
        }

        public bool Equals(DialogueValue other)
        {
            if (_kind != other._kind) return false;
            switch (_kind)
            {
                case ValueKind.None:
                    return true;
                case ValueKind.String:
                    return string.Equals(_stringValue, other._stringValue, StringComparison.Ordinal);
                case ValueKind.Long:
                    return _longValue == other._longValue;
                case ValueKind.ULong:
                    return _ulongValue == other._ulongValue;
                case ValueKind.Double:
                    return _doubleValue.Equals(other._doubleValue);
                case ValueKind.Bool:
                    return _boolValue == other._boolValue;
                default:
                    return false;
            }
        }

        public override bool Equals(object obj) => obj is DialogueValue other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)_kind;
                switch (_kind)
                {
                    case ValueKind.String:
                        return (hash * 397) ^ (_stringValue != null ? StringComparer.Ordinal.GetHashCode(_stringValue) : 0);
                    case ValueKind.Long:
                        return (hash * 397) ^ _longValue.GetHashCode();
                    case ValueKind.ULong:
                        return (hash * 397) ^ _ulongValue.GetHashCode();
                    case ValueKind.Double:
                        return (hash * 397) ^ _doubleValue.GetHashCode();
                    case ValueKind.Bool:
                        return (hash * 397) ^ _boolValue.GetHashCode();
                    default:
                        return hash;
                }
            }
        }

        public static bool operator ==(DialogueValue left, DialogueValue right) => left.Equals(right);
        public static bool operator !=(DialogueValue left, DialogueValue right) => !left.Equals(right);
    }

    [System.Serializable]
    public struct DialogueLine
    {
        private const int MaxTernaryPasses = 8;
        private static readonly IReadOnlyDictionary<string, DialogueValue> EmptyParameters = new Dictionary<string, DialogueValue>(0);
        private static readonly string[] ComparisonOps = { "==", "!=", ">=", "<=", ">", "<" };

        [ThreadStatic] private static StringBuilder _ternarySbA;
        [ThreadStatic] private static StringBuilder _ternarySbB;
        [ThreadStatic] private static StringBuilder _replaceSb;

        public uint speakerId;
        [TextArea(2, 5)]
        public string text;

        /// <summary>
        /// 대사 내 삼항 연산 조건문({cond ? true : false}), {key} 플레이스홀더, 한국어 조사(A/B)를 연쇄적으로 처리하여 반환합니다.
        /// </summary>
        public readonly string GetFormattedText(IReadOnlyDictionary<string, DialogueValue> parameters)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (text.IndexOf('{') < 0) return KoreanJosaHelper.ResolveJosa(text);

            var resolvedParams = parameters ?? EmptyParameters;

            // 1단계: 삼항 조건문({ itemCount == 1 ? "참" : "거짓" }) 평가 및 치환 (반복 핑퐁으로 중첩 처리)
            string step1 = EvaluateTernaryConditions(text, resolvedParams);

            // 2단계: {key:A/B} 또는 {key} 패턴 단일 패스 스캔 및 치환 (정규식/클로저 미사용)
            string step2 = ReplacePlaceholders(step1, resolvedParams);

            // 3단계: 단어 뒤에 붙은 (A/B) 괄호 형태의 한국어 조사 최종 보정
            return KoreanJosaHelper.ResolveJosa(step2);
        }

        private static string ReplacePlaceholders(string input, IReadOnlyDictionary<string, DialogueValue> parameters)
        {
            if (string.IsNullOrEmpty(input) || input.IndexOf('{') < 0)
            {
                return input;
            }

            var sb = _replaceSb;
            if (sb == null)
            {
                sb = new StringBuilder(Math.Max(128, input.Length + 32));
                _replaceSb = sb;
            }
            sb.Clear();

            bool changed = false;
            int length = input.Length;
            int i = 0;

            while (i < length)
            {
                char c = input[i];
                if (c != '{')
                {
                    sb.Append(c);
                    i++;
                    continue;
                }

                int keyStart = i + 1;
                int cursor = keyStart;
                while (cursor < length && IsKeyChar(input[cursor]))
                {
                    cursor++;
                }

                int keyLength = cursor - keyStart;
                if (keyLength > 0 && cursor < length)
                {
                    if (input[cursor] == '}')
                    {
                        string key = input.Substring(keyStart, keyLength);
                        if (parameters.TryGetValue(key, out var val) && val.HasValue)
                        {
                            val.AppendTo(sb);
                            changed = true;
                        }
                        else
                        {
                            sb.Append(input, i, cursor - i + 1);
                        }
                        i = cursor + 1;
                        continue;
                    }

                    if (input[cursor] == ':')
                    {
                        int josaStart = cursor + 1;
                        int slashIdx = -1;
                        int closeIdx = -1;
                        for (int j = josaStart; j < length; j++)
                        {
                            char jc = input[j];
                            if (jc == '}')
                            {
                                closeIdx = j;
                                break;
                            }
                            if (jc == '/' && slashIdx < 0)
                            {
                                slashIdx = j;
                            }
                        }

                        if (closeIdx > josaStart && slashIdx > josaStart && slashIdx < closeIdx - 1)
                        {
                            string key = input.Substring(keyStart, keyLength);
                            if (parameters.TryGetValue(key, out var val) && val.HasValue)
                            {
                                string valStr = val.ToString();
                                string josa = input.Substring(josaStart, closeIdx - josaStart);
                                sb.Append(valStr);
                                sb.Append(KoreanJosaHelper.AttachJosa(valStr, josa));
                                changed = true;
                            }
                            else
                            {
                                sb.Append(input, i, closeIdx - i + 1);
                            }
                            i = closeIdx + 1;
                            continue;
                        }
                    }
                }

                sb.Append('{');
                i++;
            }

            return changed ? sb.ToString() : input;
        }

        private static bool IsKeyChar(char c)
        {
            return (c >= 'a' && c <= 'z') ||
                   (c >= 'A' && c <= 'Z') ||
                   (c >= '0' && c <= '9') ||
                   c == '_' || c == '.' || c == '[' || c == ']';
        }

        private static string EvaluateTernaryConditions(string rawText, IReadOnlyDictionary<string, DialogueValue> parameters)
        {
            if (string.IsNullOrEmpty(rawText) || rawText.IndexOf('?') < 0 || rawText.IndexOf(':') < 0)
            {
                return rawText;
            }

            var sbA = _ternarySbA;
            if (sbA == null)
            {
                sbA = new StringBuilder(Math.Max(128, rawText.Length + 32));
                _ternarySbA = sbA;
            }

            var sbB = _ternarySbB;
            if (sbB == null)
            {
                sbB = new StringBuilder(Math.Max(128, rawText.Length + 32));
                _ternarySbB = sbB;
            }

            string current = rawText;
            bool anyReplaced = false;

            for (int pass = 0; pass < MaxTernaryPasses; pass++)
            {
                if (current.IndexOf('?') < 0 || current.IndexOf(':') < 0)
                {
                    break;
                }

                var sb = (pass & 1) == 0 ? sbA : sbB;
                sb.Clear();

                bool passReplaced = false;
                int length = current.Length;
                int i = 0;

                while (i < length)
                {
                    if (current[i] == '{')
                    {
                        int start = i;
                        int depth = 0;
                        int questionIdx = -1;
                        int colonIdx = -1;
                        int closeIdx = -1;

                        for (int j = i; j < length; j++)
                        {
                            char c = current[j];
                            if (c == '{')
                            {
                                depth++;
                            }
                            else if (c == '}')
                            {
                                depth--;
                                if (depth == 0)
                                {
                                    closeIdx = j;
                                    break;
                                }
                            }
                            else if (depth == 1)
                            {
                                // 조건문 최상위 레벨에서의 ? 와 : 만 캡처 (내부 {변수} 속 ?/: 무시)
                                if (c == '?' && questionIdx == -1)
                                {
                                    questionIdx = j;
                                }
                                else if (c == ':' && questionIdx != -1 && colonIdx == -1)
                                {
                                    colonIdx = j;
                                }
                            }
                        }

                        if (closeIdx != -1)
                        {
                            if (questionIdx != -1 && colonIdx != -1 && questionIdx < colonIdx)
                            {
                                string conditionStr = current.Substring(start + 1, questionIdx - (start + 1)).Trim();
                                string trueText = TrimQuotes(current.Substring(questionIdx + 1, colonIdx - (questionIdx + 1)).Trim());
                                string falseText = TrimQuotes(current.Substring(colonIdx + 1, closeIdx - (colonIdx + 1)).Trim());

                                bool isTrue = EvaluateCondition(conditionStr, parameters);
                                sb.Append(isTrue ? trueText : falseText);
                                passReplaced = true;
                            }
                            else
                            {
                                // 일반 플레이스홀더(예: {item1})인 경우 그대로 유지
                                sb.Append(current, start, closeIdx - start + 1);
                            }

                            i = closeIdx + 1;
                            continue;
                        }

                        sb.Append('{');
                        i++;
                    }
                    else
                    {
                        sb.Append(current[i]);
                        i++;
                    }
                }

                if (!passReplaced)
                {
                    break;
                }

                anyReplaced = true;
                current = sb.ToString();
            }

            return anyReplaced ? current : rawText;
        }

        private static string TrimQuotes(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            if ((s.StartsWith('"') && s.EndsWith('"')) || (s.StartsWith('\'') && s.EndsWith('\'')))
            {
                if (s.Length >= 2) return s.Substring(1, s.Length - 2);
            }
            return s;
        }

        private static bool EvaluateCondition(string condition, IReadOnlyDictionary<string, DialogueValue> parameters)
        {
            // 1. 2글자 및 1글자 비교 연산자 파싱
            string matchedOp = null;
            int opIndex = -1;

            for (int i = 0; i < ComparisonOps.Length; i++)
            {
                string op = ComparisonOps[i];
                int idx = condition.IndexOf(op, StringComparison.Ordinal);
                if (idx >= 0)
                {
                    matchedOp = op;
                    opIndex = idx;
                    break;
                }
            }

            if (matchedOp != null)
            {
                string leftKey = condition.Substring(0, opIndex).Trim();
                string rightLiteral = TrimQuotes(condition.Substring(opIndex + matchedOp.Length).Trim());

                bool hasLeft = parameters.TryGetValue(leftKey, out var leftVal) && leftVal.HasValue;

                // 숫자 비교
                if (double.TryParse(rightLiteral, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out double rightNum))
                {
                    double leftNum = 0.0;
                    bool leftIsNum = !hasLeft || leftVal.TryGetDouble(out leftNum);
                    if (leftIsNum)
                    {
                        return matchedOp switch
                        {
                            "==" => Math.Abs(leftNum - rightNum) < 0.000001,
                            "!=" => Math.Abs(leftNum - rightNum) >= 0.000001,
                            ">" => leftNum > rightNum,
                            "<" => leftNum < rightNum,
                            ">=" => leftNum >= rightNum,
                            "<=" => leftNum <= rightNum,
                            _ => false
                        };
                    }
                }

                // 불리언 비교
                if (hasLeft && bool.TryParse(rightLiteral, out bool rightBool) && leftVal.TryGetBool(out bool leftBool))
                {
                    return matchedOp switch
                    {
                        "==" => leftBool == rightBool,
                        "!=" => leftBool != rightBool,
                        _ => false
                    };
                }

                // 문자열 비교
                string leftStr = hasLeft ? leftVal.ToString() : string.Empty;
                return matchedOp switch
                {
                    "==" => string.Equals(leftStr, rightLiteral, StringComparison.OrdinalIgnoreCase),
                    "!=" => !string.Equals(leftStr, rightLiteral, StringComparison.OrdinalIgnoreCase),
                    _ => false
                };
            }

            // 2. 연산자가 없는 단일 불리언 또는 플래그 { isVIP ? ... : ... }
            if (parameters.TryGetValue(condition, out var singleVal) && singleVal.HasValue)
            {
                return singleVal.IsTruthy();
            }

            return false;
        }

        /// <summary>
        /// 간편 호출용: line.GetFormattedText(("username", "조랑이"), ("gold", 1500))
        /// </summary>
        public string GetFormattedText(params (string key, DialogueValue val)[] parameters)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (parameters == null || parameters.Length == 0) return KoreanJosaHelper.ResolveJosa(text);

            var dict = new Dictionary<string, DialogueValue>(parameters.Length);
            for (int i = 0; i < parameters.Length; i++)
            {
                dict[parameters[i].key] = parameters[i].val;
            }

            return GetFormattedText(dict);
        }
    }

    /// <summary>
    /// NPC 대화 데이터
    /// </summary>
    [CreateAssetMenu(fileName = "SO DialogueData", menuName = "Scriptable Objects/SO_DialogueData")]
    public class SO_DialogueData : ScriptableObject, IIdentifiable
    {
        public uint Id => uint.TryParse(name, out var id) ? id : 0;
        [TextArea(2, 5)]
        public string description;
        public List<DialogueLine> contents = new();
    }
}