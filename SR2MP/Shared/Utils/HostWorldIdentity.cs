namespace SR2MP.Shared.Utils;

internal static class HostWorldIdentity
{
    internal static string Resolve(string? metadataName, string? selectedName)
    {
        if (!string.IsNullOrEmpty(metadataName) && !string.IsNullOrEmpty(selectedName) && metadataName != selectedName)
            throw new InvalidOperationException("The selected host world is still loading.");
        var name = !string.IsNullOrEmpty(metadataName) ? metadataName : selectedName;
        if (string.IsNullOrEmpty(name)) throw new InvalidOperationException("Host world metadata is not ready.");
        return name;
    }
}
