using System.Net;
using System.Net.Sockets;

namespace MauiH5Shell.Core.Printing;

public sealed class TcpReceiptPrinter
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public async Task SendAsync(string host, int port, byte[] payload, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (!IsValidHost(host))
        {
            throw new ArgumentException("A valid printer IP address or hostname is required.", nameof(host));
        }

        if (port is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port));
        }

        if (payload.Length is < 1 or > EscPosReceipt.MaximumBytes)
        {
            throw new ArgumentException("The print job has an invalid size.", nameof(payload));
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        await gate.WaitAsync(timeout.Token);
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(host, port, timeout.Token);
            await using var stream = client.GetStream();
            await stream.WriteAsync(payload, timeout.Token);
        }
        finally
        {
            gate.Release();
        }
    }

    public static bool IsValidHost(string? host)
    {
        if (string.IsNullOrWhiteSpace(host) || host != host.Trim())
        {
            return false;
        }

        if (IPAddress.TryParse(host, out var address))
        {
            return !address.Equals(IPAddress.Any) && !address.Equals(IPAddress.IPv6Any) &&
                !address.Equals(IPAddress.Broadcast) && !address.IsIPv6Multicast &&
                !(address.AddressFamily == AddressFamily.InterNetwork && address.GetAddressBytes()[0] is >= 224 and <= 239);
        }

        return Uri.CheckHostName(host) == UriHostNameType.Dns;
    }
}
