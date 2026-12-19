using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Duskbreaker.Combat;
using Duskbreaker.Controls;
using Godot;

namespace Duskbreaker.Core;

/// <summary>Interface text in 15 languages: i18n/keys.txt names the lines of every i18n/&lt;language&gt;.txt.</summary>
public static partial class Loc
{
    public static readonly (string Code, string Name)[] Languages =
    {
        ("ar", "العربية"), ("en", "English"), ("es", "Español"), ("fr", "Français"), ("pt", "Português"), ("de", "Deutsch"), ("it", "Italiano"), ("tr", "Türkçe"), ("id", "Indonesia"), ("ru", "Русский"), ("ur", "اردو"), ("hi", "हिन्दी"), ("ja", "日本語"), ("ko", "한국어"), ("zh", "中文"),
    };
    private static readonly Dictionary<string, string> Table = new();
    private static string[]? _keys; private static readonly Dictionary<string, string> Plain = new(); private static int _glyphs = -1; // texts without arguments, kept until the language or a button name changes
    public static string Language { get; private set; } = "";
    public static bool Rtl => Language is "ar" or "ur";
    public static event Action? Changed;

    public static string[] Keys => _keys ??= Read("keys").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    private static string Read(string name) { using var f = FileAccess.Open($"res://i18n/{name}.txt", FileAccess.ModeFlags.Read) ?? throw new InvalidOperationException($"i18n/{name}.txt is missing"); return f.GetAsText(); }
    public static string[] Lines(string lang) => Read(lang).ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');

    /// <summary>The device's language on first launch, if the game has it.</summary>
    public static string Guess() { string os = OS.GetLocaleLanguage(); foreach (var (c, _) in Languages) if (c == os) return c; return "en"; }

    public static void Load(string lang)
    {
        if (Array.FindIndex(Languages, l => l.Code == lang) < 0) lang = "en"; Table.Clear(); Plain.Clear(); var en = Lines("en"); var own = Lines(lang);
        for (int i = 0; i < Keys.Length; i++) Table[Keys[i]] = i < own.Length && own[i].Length > 0 ? own[i] : en[i];
        Language = lang; TranslationServer.SetLocale(lang); Changed?.Invoke();
    }

    /// <summary>Text for a key with {0} filled in and button marks like [a] turned into names or controller symbols. Unknown keys come back as they are.</summary>
    public static string T(string key, params object[] args)
    {
        if (args.Length == 0) { if (_glyphs != Glyphs.Version) { Plain.Clear(); _glyphs = Glyphs.Version; } if (Plain.TryGetValue(key, out var hit)) return hit; }
        if (!Table.TryGetValue(key, out var s)) return key;
        for (int i = 0; i < args.Length; i++) s = s.Replace("{" + i + "}", args[i].ToString());
        s = Mark().Replace(s, m => Glyphs.Inline(m.Groups[1].Value)); if (args.Length == 0) Plain[key] = s; return s;
    }

    [GeneratedRegex(@"\[([acjgstdux])\]")] private static partial Regex Mark();
}
