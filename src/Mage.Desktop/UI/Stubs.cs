using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using System;

namespace mage.UI;

/// <summary>
/// Marks a class as a code-only placeholder created by WP-Integration so that every work-package branch compiles
/// while the real window is being ported (see docs/UI-API.md). The owning work package deletes the stub file, adds the real
/// <c>.axaml/.axaml.cs</c> and keeps every public member listed in the stub's header comment.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface)]
public sealed class StubAttribute : Attribute
{
    public StubAttribute(string owner) => Owner = owner;
    /// <summary>The work package that replaces the stub (WP-Main, WP-Editors-Misc, ...).</summary>
    public string Owner { get; }
}

/// <summary>Visual placeholder content for stub windows and controls ("STUB - replaced by WP-xyz").</summary>
public static class StubInfo
{
    public static string OwnerOf(Type type)
        => ((StubAttribute)Attribute.GetCustomAttribute(type, typeof(StubAttribute), false))?.Owner ?? "?";

    private static Control CreateContent(Type type)
        => new TextBlock
        {
            Text = type.Name + "\n\nSTUB (WP-Integration) - replaced by " + OwnerOf(type),
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Avalonia.Thickness(16),
            Opacity = 0.7,
        };

    /// <summary>Sets title, size and placeholder content of a stub window. Never throws.</summary>
    public static void Apply(Window window)
    {
        Type type = window.GetType();
        window.Title = type.Name + " (stub)";
        window.Width = 360;
        window.Height = 160;
        window.Content = CreateContent(type);
    }

    /// <summary>Sets the placeholder content of a stub user control. Never throws.</summary>
    public static void Apply(UserControl control)
    {
        control.Content = CreateContent(control.GetType());
    }

    /// <summary>All classes marked with <see cref="StubAttribute"/> in the desktop assembly.</summary>
    public static System.Collections.Generic.IEnumerable<Type> AllStubTypes()
    {
        foreach (Type t in typeof(StubInfo).Assembly.GetTypes())
            if (Attribute.IsDefined(t, typeof(StubAttribute), false)) yield return t;
    }

    /// <summary>
    /// Creates an instance of a stub type through its constructor with the fewest parameters, passing defaults
    /// (<c>FormMain.Instance</c> for FormMain parameters, "" for strings, 0 / null otherwise). Stub constructors never throw.
    /// Returns null for interfaces / types without a usable constructor.
    /// </summary>
    public static object Instantiate(Type type)
    {
        if (type.IsInterface || type.IsAbstract) return null;
        if (type.IsValueType) return Activator.CreateInstance(type);
        System.Reflection.ConstructorInfo ctor = null;
        foreach (var c in type.GetConstructors())
            if (ctor == null || c.GetParameters().Length < ctor.GetParameters().Length) ctor = c;
        if (ctor == null) return null;
        var parameters = ctor.GetParameters();
        var args = new object[parameters.Length];
        for (int i = 0; i < args.Length; i++)
        {
            Type pt = parameters[i].ParameterType;
            if (pt == typeof(FormMain)) args[i] = FormMain.Instance;
            else if (pt == typeof(string)) args[i] = "";
            else if (pt.IsValueType) args[i] = Nullable.GetUnderlyingType(pt) != null ? null : Activator.CreateInstance(pt);
            else if (pt.IsArray) args[i] = Array.CreateInstance(pt.GetElementType(), new int[pt.GetArrayRank()]);
            else if (pt == typeof(System.Collections.Generic.List<Options.OptionsPage>)) args[i] = new System.Collections.Generic.List<Options.OptionsPage>();
            else args[i] = null;
        }
        return ctor.Invoke(args);
    }
}
