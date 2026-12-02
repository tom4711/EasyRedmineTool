namespace EasyRedmineTool.iOS;

using EasyRedmineTool.Core.Services.Interfaces;

using Foundation;

using Security;

/// <summary>
/// Generic-password items in the iOS Keychain. "AfterFirstUnlockThisDeviceOnly": readable while the app runs in the
/// background, never synced to iCloud and not restored onto another device (the app then asks for the key again).
/// </summary>
internal sealed class KeychainSecretStore : ISecretStore
{
    // Keychain service name, kept at the pre-rebrand name so stored API keys survive the update.
    private const string Service = "EasyRedmineTool";

    public string? Get(string key)
    {
        var match = SecKeyChain.QueryAsRecord(Query(key), out var status);
        return status switch
        {
            SecStatusCode.Success => match?.ValueData?.ToString(NSStringEncoding.UTF8),
            SecStatusCode.ItemNotFound => null,
            _ => throw new InvalidOperationException($"Keychain read failed ({status}).")
        };
    }

    public void Set(string key, string value)
    {
        var data = NSData.FromString(value, NSStringEncoding.UTF8);
        var record = Query(key);
        record.ValueData = data;
        record.Accessible = SecAccessible.AfterFirstUnlockThisDeviceOnly;
        var status = SecKeyChain.Add(record);
        if (status == SecStatusCode.DuplicateItem)
        {
            // The attributes to change must not contain kSecClass (SecRecord(SecKind) adds it), otherwise
            // SecItemUpdate fails with errSecNoSuchAttr. An empty SecRecord carries only the new value.
            status = SecKeyChain.Update(Query(key), new SecRecord { ValueData = data });
        }

        if (status != SecStatusCode.Success) throw new InvalidOperationException($"Keychain write failed ({status}).");
    }

    public void Remove(string key)
    {
        var status = SecKeyChain.Remove(Query(key));
        if (status is not (SecStatusCode.Success or SecStatusCode.ItemNotFound))
            throw new InvalidOperationException($"Keychain delete failed ({status}).");
    }

    private static SecRecord Query(string key) => new(SecKind.GenericPassword) { Service = Service, Account = key };
}
