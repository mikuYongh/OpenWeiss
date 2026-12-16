using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using GArray = Godot.Collections.Array;
using GDictionary = Godot.Collections.Dictionary;

namespace WsoGodot.Battle;

// Mutable zone collections share their contents inside a resolution. Interop copies
// to and from Variants so callers cannot mutate the live match through a view.
internal readonly struct Value : IEquatable<Value>, IEnumerable<Value>
{
    private readonly object _data;
    internal Value(object data) => _data = data;
    internal object Scalar => _data;
    internal bool IsNull => _data is null;
    internal bool IsArray => _data is List<Value>;
    internal bool IsDictionary => _data is Dictionary<Value, Value>;
    private List<Value> List => (List<Value>)_data;
    private Dictionary<Value, Value> Dictionary => (Dictionary<Value, Value>)_data;
    private bool IsNumeric => _data is int or long or double;

    public static implicit operator Value(int value) => new(value);
    public static implicit operator Value(long value) => value is >= int.MinValue and <= int.MaxValue ? new Value((int)value) : new Value(value);
    public static implicit operator Value(double value) => new(value);
    public static implicit operator Value(string value) => new(value);
    public static implicit operator Value(bool value) => new(value);
    public static implicit operator int(Value value) => (int)value.AsDouble();
    public static implicit operator double(Value value) => value.AsDouble();
    public static implicit operator string(Value value) => value.ToString();
    public static implicit operator bool(Value value) => value._data switch
    {
        null => false,
        bool b => b,
        int n => n != 0,
        long n => n != 0,
        double n => n != 0,
        string s => s.Length != 0,
        _ => true
    };

    private double AsDouble() => _data switch
    {
        int n => n,
        long n => n,
        double n => n,
        bool b => b ? 1 : 0,
        string s when double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) => n,
        _ => 0
    };

    public override string ToString() => _data switch
    {
        null => "",
        bool b => b ? "true" : "false",
        List<Value> list => "[" + string.Join(", ", list) + "]",
        Dictionary<Value, Value> dictionary => "{" + string.Join(", ", dictionary.Select(pair => $"{pair.Key}: {pair.Value}")) + "}",
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => _data.ToString()
    };

    public bool Equals(Value other)
    {
        if (IsNumeric && other.IsNumeric) return AsDouble().Equals(other.AsDouble());
        if (ReferenceEquals(_data, other._data)) return true;
        if (IsArray && other.IsArray) return List.SequenceEqual(other.List);
        if (IsDictionary && other.IsDictionary)
            return Dictionary.Count == other.Dictionary.Count &&
                   Dictionary.All(pair => other.Dictionary.TryGetValue(pair.Key, out var value) && value.Equals(pair.Value));
        return Equals(_data, other._data);
    }

    public override bool Equals(object obj) => obj is Value value && Equals(value);
    public override int GetHashCode() => IsNumeric ? AsDouble().GetHashCode() : (_data?.GetHashCode() ?? 0);
    public static bool operator ==(Value a, Value b) => a.Equals(b);
    public static bool operator !=(Value a, Value b) => !a.Equals(b);
    public static bool operator <(Value a, Value b) => a.AsDouble() < b.AsDouble();
    public static bool operator >(Value a, Value b) => b < a;
    public static bool operator <=(Value a, Value b) => !(a > b);
    public static bool operator >=(Value a, Value b) => !(a < b);

    public static Value operator +(Value a, Value b)
    {
        if (a.IsArray && b.IsArray) return new Value(a.List.Concat(b.List).ToList());
        if (a._data is string || b._data is string) return a.ToString() + b.ToString();
        return Numeric(a, b, a.AsDouble() + b.AsDouble());
    }

    public static Value operator -(Value a, Value b) => Numeric(a, b, a.AsDouble() - b.AsDouble());
    public static Value operator -(Value a) => Numeric(a, 0, -a.AsDouble());
    public static Value operator *(Value a, Value b) => Numeric(a, b, a.AsDouble() * b.AsDouble());
    public static Value operator /(Value a, Value b) => Numeric(a, b, a.AsDouble() / b.AsDouble());
    public static Value operator %(Value a, Value b) => Numeric(a, b, a.AsDouble() % b.AsDouble());
    public static Value operator &(Value a, Value b) => (int)a & (int)b;
    public static Value operator |(Value a, Value b) => (int)a | (int)b;
    public static Value operator <<(Value a, int b) => (int)a << b;
    public static Value operator >>(Value a, int b) => (int)a >> b;
    public static Value operator ++(Value a) => a + 1;
    public static Value operator --(Value a) => a - 1;
    private static Value Numeric(Value a, Value b, double result) =>
        a._data is double || b._data is double || !double.IsFinite(result) ? new Value(result) : (long)result;

    internal Value this[Value key]
    {
        get => Get(key);
        set
        {
            if (IsDictionary) Dictionary[key] = value;
            else List[NormalizeIndex(key)] = value;
        }
    }

    internal void Set(Value key, Value value) => this[key] = value;
    internal long AsLong() => _data is long exact ? exact : (long)AsDouble();
    internal int UnicodeAt(int index) => char.ConvertToUtf32(ToString(), index);
    internal int Count(Value value) => IsArray ? List.Count(x => x == value) : 0;

    private int NormalizeIndex(int index) => index < 0 ? Size() + index : index;
    internal int Size() => _data switch
    {
        List<Value> list => list.Count,
        Dictionary<Value, Value> dictionary => dictionary.Count,
        string s => s.Length,
        _ => 0
    };
    internal bool IsEmpty() => Size() == 0;
    internal bool Has(Value value) => IsDictionary ? Dictionary.ContainsKey(value) : IsArray && List.Contains(value);
    internal bool Contains(Value value) => _data is string s ? s.Contains(value.ToString(), StringComparison.Ordinal) : Has(value);
    internal Value Get(Value key, Value fallback = default)
    {
        if (IsDictionary) return Dictionary.TryGetValue(key, out var value) ? value : fallback;
        int i = NormalizeIndex(key);
        if (i < 0 || i >= Size()) return fallback;
        if (IsArray) return List[i];
        return _data is string s ? s.Substring(i, 1) : fallback;
    }

    internal void Add(Value value) => List.Add(value);
    internal void AddRange(Value values) => List.AddRange(values);
    internal void PushFront(Value value) => List.Insert(0, value);
    internal void Insert(int index, Value value) => List.Insert(index, value);
    internal Value PopBack() => PopAt(-1);
    internal Value PopFront() => PopAt(0);
    internal Value PopAt(int index)
    {
        index = NormalizeIndex(index);
        if (index < 0 || index >= Size()) return default;
        var value = List[index];
        List.RemoveAt(index);
        return value;
    }

    internal Value Back() => Get(-1);
    internal Value Front() => Get(0);
    internal int Find(Value value) => IsArray ? List.IndexOf(value) : -1;
    internal bool Erase(Value value) => IsDictionary ? Dictionary.Remove(value) : IsArray && List.Remove(value);
    internal void Clear()
    {
        if (IsArray) List.Clear();
        else if (IsDictionary) Dictionary.Clear();
    }

    internal Value Copy(bool deep = false)
    {
        if (IsArray) return new Value(deep ? List.Select(x => x.Copy(true)).ToList() : new List<Value>(List));
        if (IsDictionary) return new Value(deep ? Dictionary.ToDictionary(x => x.Key, x => x.Value.Copy(true)) : new Dictionary<Value, Value>(Dictionary));
        return this;
    }

    internal Value Keys() => IsDictionary ? new Value(Dictionary.Keys.ToList()) : Values.A();
    internal Value ValuesList() => IsDictionary ? new Value(Dictionary.Values.ToList()) : Values.A();
    internal void Merge(Value values, bool overwrite = false)
    {
        foreach (var key in values)
            if (overwrite || !Has(key)) this[key] = values[key];
    }

    internal Value Slice(int begin, int end = int.MaxValue)
    {
        begin = Math.Clamp(NormalizeIndex(begin), 0, Size());
        end = Math.Clamp(NormalizeIndex(end), begin, Size());
        return new Value(List.GetRange(begin, end - begin));
    }

    internal Value Filter(Func<Value, bool> predicate) => new(List.Where(predicate).ToList());
    internal Value Map(Func<Value, Value> projection) => new(List.Select(projection).ToList());
    internal bool Any(Func<Value, bool> predicate) => List.Any(predicate);
    internal bool All(Func<Value, bool> predicate) => List.All(predicate);
    internal Value Split(string separator) => Values.A(ToString().Split(separator).Select(x => (Value)x).ToArray());
    internal string Substring(int from, int count = int.MaxValue)
    {
        string value = this;
        from = Math.Clamp(from, 0, value.Length);
        return value.Substring(from, Math.Clamp(count, 0, value.Length - from));
    }
    internal bool StartsWith(string text) => ToString().StartsWith(text, StringComparison.Ordinal);
    internal bool EndsWith(string text) => ToString().EndsWith(text, StringComparison.Ordinal);
    internal string Replace(string from, string to) => ToString().Replace(from, to, StringComparison.Ordinal);
    internal string ToLower() => ToString().ToLowerInvariant();
    internal string ToUpper() => ToString().ToUpperInvariant();
    internal int ToInt() => this;
    internal bool IsValidInt() => int.TryParse(ToString(), out _);
    internal Value HexDecode() => Values.A(Convert.FromHexString(ToString()).Select(x => (Value)(int)x).ToArray());

    public IEnumerator<Value> GetEnumerator()
    {
        if (IsDictionary) return Dictionary.Keys.GetEnumerator();
        if (IsArray) return List.GetEnumerator();
        return Enumerable.Empty<Value>().GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    internal static Value FromVariant(Variant value) => value.VariantType switch
    {
        Variant.Type.Nil => default,
        Variant.Type.Bool => value.AsBool(),
        Variant.Type.Int => value.AsInt64(),
        Variant.Type.Float => value.AsDouble(),
        Variant.Type.String or Variant.Type.StringName => value.AsString(),
        Variant.Type.Array => new Value(value.AsGodotArray().Select(FromVariant).ToList()),
        Variant.Type.Dictionary => new Value(value.AsGodotDictionary().ToDictionary(x => FromVariant(x.Key), x => FromVariant(x.Value))),
        _ => throw new ArgumentException($"Unsupported backend value of type {value.VariantType}.")
    };

    internal Variant ToVariant() => _data switch
    {
        null => default,
        bool b => b,
        int n => n,
        long n => n,
        double n => n,
        string s => s,
        List<Value> => ToArray(),
        Dictionary<Value, Value> => ToDictionary(),
        _ => throw new InvalidOperationException("Unsupported backend value.")
    };

    internal GDictionary ToDictionary()
    {
        var result = new GDictionary();
        if (IsDictionary)
            foreach (var pair in Dictionary) result.Add(pair.Key.ToVariant(), pair.Value.ToVariant());
        return result;
    }

    internal GArray ToArray()
    {
        var result = new GArray();
        if (IsArray)
            foreach (var value in List) result.Add(value.ToVariant());
        return result;
    }
}

internal static class Values
{
    internal static Value Empty => default;
    internal static Value A(params Value[] items) => new(new List<Value>(items));
    internal static Value D(params (Value Key, Value Value)[] items)
    {
        var dictionary = new Dictionary<Value, Value>();
        foreach (var (key, value) in items) dictionary[key] = value;
        return new Value(dictionary);
    }

    internal static Value ReadJson(string path)
    {
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        if (file == null) throw new InvalidOperationException($"Cannot open {path}: {FileAccess.GetOpenError()}.");
        var parsed = Value.FromVariant(Json.ParseString(file.GetAsText()));
        if (parsed.IsNull) throw new InvalidOperationException($"Invalid JSON at {path}.");
        return parsed;
    }

    internal static int Int(Value value) => value;
    internal static double Float(Value value) => value;
    internal static Value Str(Value value) => value.ToString();
    internal static bool Bool(Value value) => value;
    internal static bool Bool(GodotObject value) => value != null;
    internal static bool Bool(Abilities.AbilityResolver value) => value != null;
    internal static bool Bool(Abilities.AbilitySet value) => value != null;
    internal static bool Has(Value collection, Value value) => collection.Has(value);
    internal static object Scalar(Value value) => value.Scalar;
    internal static Value Max(Value a, Value b) => a >= b ? a : b;
    internal static Value Min(Value a, Value b) => a <= b ? a : b;
    internal static Value Clamp(Value value, Value min, Value max) => Max(min, Min(value, max));
    internal static Value Abs(Value value) => value < 0 ? -value : value;
    internal static IEnumerable<Value> Iterate(Value value) => value.Scalar is int or long ? Range(0, value) : value;
    internal static Value Range(int stop) => Range(0, stop);
    internal static Value Range(int start, int stop, int step = 1)
    {
        var values = A();
        for (int i = start; step > 0 ? i < stop : i > stop; i += step) values.Add(i);
        return values;
    }
}

