using System.Collections.Generic;
using Tmds.DBus;

namespace NinjaSync.Infrastructure.SecretService;

/// <summary>
/// Proxy D-Bus para org.freedesktop.Secret.Service.
/// Gerado pelo Tmds.DBus.Generator a partir do XML oficial org.freedesktop.Secrets.xml.
/// </summary>
[DBusInterface("org.freedesktop.Secret.Service")]
public interface ISecretService : IDBusObject
{
    [DBusMethod("OpenSession")]
    Task<(object output, string result)> OpenSessionAsync(string algorithm, object input, CancellationToken cancellationToken = default);

    [DBusMethod("SearchItems")]
    Task<(string[] unlocked, string[] locked)> SearchItemsAsync(Dictionary<string, string> attributes, CancellationToken cancellationToken = default);

    [DBusMethod("Unlock")]
    Task<(string[] unlocked, string prompt)> UnlockAsync(string[] objects, CancellationToken cancellationToken = default);

    [DBusMethod("GetSecrets")]
    Task<(string session, (string session, byte[] parameters, byte[] value, string content_type)[] secrets)> GetSecretsAsync(string[] items, string session, CancellationToken cancellationToken = default);

    [DBusMethod("CreateCollection")]
    Task<(string collection, string prompt)> CreateCollectionAsync(
        Dictionary<string, object> properties,
        string alias,
        CancellationToken cancellationToken = default);

    [DBusProperty("Collections")]
    string[] Collections { get; }
}

/// <summary>
/// Proxy D-Bus para org.freedesktop.Secret.Collection.
/// </summary>
[DBusInterface("org.freedesktop.Secret.Collection")]
public interface ISecretCollection : IDBusObject
{
    [DBusMethod("CreateItem")]
    Task<(string item, string prompt)> CreateItemAsync(
        Dictionary<string, object> properties,
        (string session, byte[] parameters, byte[] value, string content_type) secret,
        bool replace,
        CancellationToken cancellationToken = default);

    [DBusMethod("Delete")]
    Task<string> DeleteAsync(CancellationToken cancellationToken = default);

    [DBusMethod("SearchItems")]
    Task<string[]> SearchItemsAsync(Dictionary<string, string> attributes, CancellationToken cancellationToken = default);

    [DBusProperty("Locked")]
    bool Locked { get; }

    [DBusProperty("Label")]
    string Label { get; }
}

/// <summary>
/// Proxy D-Bus para org.freedesktop.Secret.Item.
/// </summary>
[DBusInterface("org.freedesktop.Secret.Item")]
public interface ISecretItem : IDBusObject
{
    [DBusMethod("Delete")]
    Task<string> DeleteAsync(CancellationToken cancellationToken = default);

    [DBusMethod("GetSecret")]
    Task<(string session, byte[] parameters, byte[] value, string content_type)> GetSecretAsync(string session, CancellationToken cancellationToken = default);

    [DBusMethod("SetSecret")]
    Task SetSecretAsync((string session, byte[] parameters, byte[] value, string content_type) secret, CancellationToken cancellationToken = default);

    [DBusProperty("Locked")]
    bool Locked { get; }

    [DBusProperty("Attributes")]
    Dictionary<string, string> Attributes { get; }

    [DBusProperty("Label")]
    string Label { get; }
}

/// <summary>
/// Proxy D-Bus para org.freedesktop.Secret.Session.
/// </summary>
[DBusInterface("org.freedesktop.Secret.Session")]
public interface ISecretSession : IDBusObject
{
    [DBusMethod("Close")]
    Task CloseAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Proxy D-Bus para org.freedesktop.Secret.Prompt.
/// </summary>
[DBusInterface("org.freedesktop.Secret.Prompt")]
public interface ISecretPrompt : IDBusObject
{
    [DBusMethod("Prompt")]
    Task PromptAsync(string window_id, CancellationToken cancellationToken = default);

    [DBusMethod("Dismiss")]
    Task DismissAsync(CancellationToken cancellationToken = default);

    [DBusSignal("Completed")]
    event Action<bool, object> Completed;
}
