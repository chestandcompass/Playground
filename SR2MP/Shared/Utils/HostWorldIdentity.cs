namespace SR2MP.Shared.Utils;

internal static class HostWorldIdentity
{
    internal static string Resolve(string? metadataName, string? selectedName)
    {
        // The save explicitly selected from isolated host storage is authoritative.
        // Imported saves can retain older metadata inside their native payload.
        var name = !string.IsNullOrEmpty(selectedName) ? selectedName : metadataName;
        if (string.IsNullOrEmpty(name)) throw new InvalidOperationException("Host world metadata is not ready.");
        return name;
    }
}
