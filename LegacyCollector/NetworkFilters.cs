using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace KeeneticObserver;

internal sealed class NetworkFilters
{
    internal static readonly NetworkFilters Empty = new([]);
    private readonly (uint Network, uint Mask)[] ranges;
    internal string Text { get; }
    internal bool IsEmpty => ranges.Length == 0;
    internal bool SupportsTcpCheck => ranges.Length == 1 && ranges[0].Mask >= 0xffffff00u;

    private NetworkFilters((uint Network, uint Mask)[] ranges)
    {
        this.ranges = ranges;
        Text = string.Join(", ", ranges.Select(range =>
        {
            var bytes = new byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(bytes, range.Network);
            return new IPAddress(bytes) + "/" + System.Numerics.BitOperations.PopCount(range.Mask);
        }));
    }

    internal static NetworkFilters Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return Empty;
        var entries = text.Split(new[] { ',', ';' }, StringSplitOptions.TrimEntries);
        var ranges = entries.Select(ParseRange).Distinct().OrderBy(r => r.Network).ThenBy(r => r.Mask);
        return new NetworkFilters(ranges.ToArray());
    }

    internal static (uint Network, uint Mask) ParseRange(string text)
    {
        var parts = text.Trim().Split('/');
        if (parts.Length != 2 || !TryAddress(parts[0], out uint address) ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int prefix) ||
            prefix < 0 || prefix > 32)
            throw new FormatException("Invalid IPv4 CIDR / Некорректная сеть IPv4 CIDR: " + text);
        uint mask = prefix == 0 ? 0u : uint.MaxValue << (32 - prefix);
        if ((address & mask) != address)
            throw new FormatException("Use the network address / Укажите адрес начала сети: " + text);
        return (address, mask);
    }

    private static bool TryAddress(string text, out uint value)
    {
        value = 0;
        if (!IPAddress.TryParse(text, out var address) || address.AddressFamily != AddressFamily.InterNetwork ||
            address.ToString() != text) return false;
        value = BinaryPrimitives.ReadUInt32BigEndian(address.GetAddressBytes());
        return true;
    }

    internal bool Contains(string text)
    {
        if (IsEmpty || !TryAddress(text, out uint address)) return false;
        foreach (var range in ranges)
            if ((address & range.Mask) == range.Network) return true;
        return false;
    }

    internal string DestinationMatch(string address) => IsEmpty ? "UNFILTERED" : Contains(address) ? "YES" : "NO";
}
