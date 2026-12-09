using System.Net;
using System.Net.Sockets;
using MauiH5Shell.Core.Printing;

namespace MauiH5Shell.Core.Tests;

public class TcpReceiptPrinterTests
{
    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("10.2.3.4", true)]
    [InlineData("172.31.0.1", true)]
    [InlineData("172.32.0.1", true)]
    [InlineData("192.168.1.1", true)]
    [InlineData("169.254.1.1", true)]
    [InlineData("8.8.8.8", true)]
    [InlineData("::1", true)]
    [InlineData("2001:4860:4860::8888", true)]
    [InlineData("printer.example.com", true)]
    [InlineData("localhost", true)]
    [InlineData("0.0.0.0", false)]
    [InlineData("::", false)]
    [InlineData("255.255.255.255", false)]
    [InlineData("224.0.0.1", false)]
    [InlineData("ff02::1", false)]
    [InlineData("https://printer.example.com", false)]
    [InlineData("printer.example.com:9100", false)]
    [InlineData(" printer.example.com", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void ValidatesPrinterHosts(string? value, bool expected)
    {
        Assert.Equal(expected, TcpReceiptPrinter.IsValidHost(value));
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("localhost")]
    public async Task SendsExactBytesToLocalListener(string host)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var bytes = new EscPosReceipt().Line("TEST").ToArray();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var accept = listener.AcceptTcpClientAsync(timeout.Token);
        await new TcpReceiptPrinter().SendAsync(host, port, bytes, timeout.Token);
        using var connection = await accept;
        var received = new byte[bytes.Length];
        await connection.GetStream().ReadExactlyAsync(received, timeout.Token);
        Assert.Equal(bytes, received);
    }

    [Fact]
    public async Task SendsExactBytesToIpv6Listener()
    {
        if (!Socket.OSSupportsIPv6)
        {
            return;
        }

        using var listener = new TcpListener(IPAddress.IPv6Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        byte[] bytes = [1, 2, 3];
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var accept = listener.AcceptTcpClientAsync(timeout.Token);
        await new TcpReceiptPrinter().SendAsync("::1", port, bytes, timeout.Token);
        using var connection = await accept;
        var received = new byte[bytes.Length];
        await connection.GetStream().ReadExactlyAsync(received, timeout.Token);
        Assert.Equal(bytes, received);
    }

    [Fact]
    public async Task RejectsInvalidTargetsAndPayloads()
    {
        var printer = new TcpReceiptPrinter();
        await Assert.ThrowsAsync<ArgumentException>(() => printer.SendAsync("https://example.com", 9100, [1]));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => printer.SendAsync("127.0.0.1", 0, [1]));
        await Assert.ThrowsAsync<ArgumentException>(() => printer.SendAsync("127.0.0.1", 9100, []));
        await Assert.ThrowsAsync<ArgumentException>(() => printer.SendAsync("127.0.0.1", 9100, new byte[EscPosReceipt.MaximumBytes + 1]));
    }

    [Fact]
    public async Task PropagatesCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new TcpReceiptPrinter().SendAsync("127.0.0.1", 9100, [1], cancellation.Token));
    }
}
