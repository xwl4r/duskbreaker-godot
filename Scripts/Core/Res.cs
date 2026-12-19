using System.Collections.Generic;
using Godot;

namespace Duskbreaker.Core;

/// <summary>Cached shaders and short material construction.</summary>
public static class Res
{
    private static readonly Dictionary<string, Shader> Shaders = new();
    public static Shader Shader(string name) => Shaders.TryGetValue(name, out var s) ? s : Shaders[name] = GD.Load<Shader>($"res://Shaders/{name}.gdshader");

    public static ShaderMaterial Mat(string shader, params (string Key, Variant Value)[] values)
    {
        var m = new ShaderMaterial { Shader = Shader(shader) }; foreach (var (k, v) in values) m.SetShaderParameter(k, v); return m;
    }

    /// <summary>Not called Set: GodotObject.Set would win overload resolution and silently do nothing.</summary>
    public static void Param(this ShaderMaterial m, string key, Variant value) => m.SetShaderParameter(key, value);
    public static Vector3 Rgb(this Color c) => new(c.R, c.G, c.B);
}
