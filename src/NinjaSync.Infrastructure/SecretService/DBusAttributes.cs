using System;

namespace NinjaSync.Infrastructure.SecretService;

/// <summary>
/// Marca um método de interface proxy como método D-Bus.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class DBusMethodAttribute : Attribute
{
    public string? Name { get; set; }
    public DBusMethodAttribute() { }
    public DBusMethodAttribute(string name) => Name = name;
}

/// <summary>
/// Marca uma propriedade de interface proxy como propriedade D-Bus.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
public sealed class DBusPropertyAttribute : Attribute
{
    public string? Name { get; set; }
    public DBusPropertyAttribute() { }
    public DBusPropertyAttribute(string name) => Name = name;
}

/// <summary>
/// Marca um evento de interface proxy como sinal D-Bus.
/// </summary>
[AttributeUsage(AttributeTargets.Event, AllowMultiple = false)]
public sealed class DBusSignalAttribute : Attribute
{
    public string? Name { get; set; }
    public DBusSignalAttribute() { }
    public DBusSignalAttribute(string name) => Name = name;
}
