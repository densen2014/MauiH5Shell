using System.Net;
using System.Net.Sockets;

namespace MauiH5Shell.Core.Printing;

public sealed class TcpReceiptPrinter
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public async Task SendAsync(IPAddress address, int port, byte[] payload, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(payload);
        if (!IsLocalAddress(address))
        {
            throw new ArgumentException("Only local IPv4 printer addresses are supported.", nameof(address));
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
            using var client = new TcpClient(AddressFamily.InterNetwork);
            await client.ConnectAsync(address, port, timeout.Token);
            await using var stream = client.GetStream();
            await stream.WriteAsync(payload, timeout.Token);
        }
        finally
        {
            gate.Release();
        }
    }

    public static bool IsLocalAddress(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.AddressFamily != AddressFamily.InterNetwork)
        {
            return false;
        }

        var octets = address.GetAddressBytes();
        return octets[0] == 10 ||
            (octets[0] == 172 && octets[1] is >= 16 and <= 31) ||
            (octets[0] == 192 && octets[1] == 168) ||
            (octets[0] == 169 && octets[1] == 254) ||
            octets[0] == 127;
    }
}
