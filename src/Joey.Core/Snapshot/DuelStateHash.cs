using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace Joey.Core;

/// <summary>
/// Online sync check (O01): SHA-256 of the canonical <see cref="DuelSnapshot"/> JSON plus a canonical dump of
/// every private field of the duel (RNG state, modifiers, effect registries). Two processes that ran the same
/// decks, seed and intents must agree at every settled point.
/// <para>Canonical rules: a card is written as its occurrence (never its reference or object hash); sets and
/// dictionaries are sorted by their canonical text, so string hash randomization between processes does not
/// matter; lists, queues and arrays keep their order. The action queue (gate, trace, continuations), weak
/// identity tables and every delegate are left out: the queue is idle at a settled point and its presentation gate differs per host.</para>
/// </summary>
public static class DuelStateHash
{
    public static string Compute(Duel duel) => Hash(Canonical(duel));

    public static string Hash(string canonical) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));

    /// <summary>The hashed text: snapshot JSON, a newline, then one <c>field = value</c> line per private field.
    /// Diff two of these to find the first divergence.</summary>
    public static string Canonical(Duel duel)
    {
        var text = new StringBuilder(DuelSnapshot.Capture(duel).ToJson()).Append('\n');
        foreach (var field in Fields(typeof(Duel)))
        {
            if (Excluded(field.FieldType)) continue;
            text.Append(field.Name).Append(" = ");
            Write(text, field.GetValue(duel), duel, new(ReferenceEqualityComparer.Instance), 0);
            text.Append('\n');
        }
        return text.ToString();
    }

    private const int MaxDepth = 32;

    private static IEnumerable<FieldInfo> Fields(Type type)
    {
        var fields = new List<FieldInfo>();
        for (var t = type; t is not null && t != typeof(object); t = t.BaseType)
            fields.AddRange(t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                // A compiler-generated iterator keeps the creating thread's id: the server and the App run on different threads.
                .Where(f => f.Name != "<>l__initialThreadId"));
        return fields.OrderBy(f => f.DeclaringType!.FullName, StringComparer.Ordinal).ThenBy(f => f.Name, StringComparer.Ordinal);
    }

    private static bool Excluded(Type type) =>
        typeof(Delegate).IsAssignableFrom(type) || typeof(ActionQueue).IsAssignableFrom(type) ||
        typeof(IPresentationGate).IsAssignableFrom(type) || typeof(IDuelCommandExecutor).IsAssignableFrom(type) ||
        typeof(Duel).IsAssignableFrom(type) || type == typeof(Type) || typeof(MemberInfo).IsAssignableFrom(type) ||
        // Identity side tables: their entries live as long as the garbage collector keeps a key, not duel state.
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(System.Runtime.CompilerServices.ConditionalWeakTable<,>) ||
        typeof(WeakReference).IsAssignableFrom(type) ||
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(WeakReference<>);

    internal static string Text(object? value, Duel duel)
    {
        var text = new StringBuilder();
        Write(text, value, duel, new(ReferenceEqualityComparer.Instance), 0);
        return text.ToString();
    }

    private static void Write(StringBuilder text, object? value, Duel duel, HashSet<object> visiting, int depth)
    {
        switch (value)
        {
            case null: text.Append("null"); return;
            case Card card:
                text.Append(duel.OccurrenceOf(card) is long occurrence ? $"#{occurrence}:" : "res:").Append(card.Id);
                return;
            case string s: text.Append('"').Append(s.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append('"'); return;
            case Enum e: text.Append(e.GetType().Name).Append('.').Append(e); return;
            case IFormattable f when value.GetType().IsPrimitive || value is decimal:
                text.Append(f.ToString(null, CultureInfo.InvariantCulture)); return;
            case bool b: text.Append(b ? "true" : "false"); return;
            case char c: text.Append((int)c); return;
        }
        var type = value.GetType();
        if (Excluded(type)) { text.Append('-'); return; }
        if (depth >= MaxDepth) { text.Append("<deep>"); return; }
        if (IsEmptyRuntimeEnumerator(value, type)) { text.Append(type.Name).Append("{empty}"); return; }
        bool reference = !type.IsValueType;
        if (reference && !visiting.Add(value)) { text.Append("<cycle>"); return; }
        try
        {
            if (value is IDictionary dictionary)
            {
                var entries = new List<string>();
                foreach (DictionaryEntry entry in dictionary)
                    entries.Add(Nested(entry.Key, duel, visiting, depth) + "=" + Nested(entry.Value, duel, visiting, depth));
                AppendSorted(text, entries, '{', '}');
            }
            else if (IsSet(type))
            {
                var items = new List<string>();
                foreach (var item in (IEnumerable)value) items.Add(Nested(item, duel, visiting, depth));
                AppendSorted(text, items, '<', '>');
            }
            else if (value is IEnumerable sequence)
            {
                text.Append('[');
                bool first = true;
                foreach (var item in sequence)
                {
                    if (!first) text.Append(',');
                    first = false;
                    Write(text, item, duel, visiting, depth + 1);
                }
                text.Append(']');
            }
            else
            {
                text.Append(type.Name).Append('{');
                bool first = true;
                foreach (var field in Fields(type))
                {
                    if (Excluded(field.FieldType)) continue;
                    if (!first) text.Append(',');
                    first = false;
                    text.Append(field.Name).Append(':');
                    Write(text, field.GetValue(value), duel, visiting, depth + 1);
                }
                text.Append('}');
            }
        }
        finally
        {
            if (reference) visiting.Remove(value);
        }
    }

    /// <summary>
    /// The runtime shares one enumerator for every empty array of a type (<c>SZGenericArrayEnumerator&lt;T&gt;</c>),
    /// so its position field carries over from whatever enumerated an empty array before, in this duel or in another
    /// one of the same process (a server's earlier matches). It has nothing to enumerate either way: hash it as empty.
    /// </summary>
    private static bool IsEmptyRuntimeEnumerator(object value, Type type) =>
        value is IEnumerator && type.Assembly == typeof(object).Assembly &&
        type.GetField("_endIndex", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(value) is 0;

    private static string Nested(object? value, Duel duel, HashSet<object> visiting, int depth)
    {
        var text = new StringBuilder();
        Write(text, value, duel, visiting, depth + 1);
        return text.ToString();
    }

    private static void AppendSorted(StringBuilder text, List<string> items, char open, char close)
    {
        items.Sort(StringComparer.Ordinal);
        text.Append(open).AppendJoin(',', items).Append(close);
    }

    private static bool IsSet(Type type) =>
        type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ISet<>) ||
            i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IReadOnlySet<>));
}
