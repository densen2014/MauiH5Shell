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
    [InlineData("172.32.0.1", false)]
    [InlineData("192.168.1.1", true)]
    [InlineData("169.254.1.1", true)]
    [InlineData("8.8.8.8", false)]
    [InlineData("::1", false)]
    public void AllowsOnlySupportedLocalAddresses(string value, bool expected)
    {
        Assert.Equal(expected, TcpReceiptPrinter.IsLocalAddress(IPAddress.Parse(value)));
    }

    [Fact]
    public async Task SendsExactBytesToLocalListener()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var bytes = new EscPosReceipt().Line("TEST").ToArray();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var accept = listener.AcceptTcpClientAsync(timeout.Token);
        await new TcpReceiptPrinter().SendAsync(IPAddress.Loopback, port, bytes, timeout.Token);
        using var connection = await accept;
        var received = new byte[bytes.Length];
        await connection.GetStream().ReadExactlyAsync(received, timeout.Token);
        Assert.Equal(bytes, received);
    }

    [Fact]
    public async Task RejectsInvalidTargetsAndPayloads()
    {
        var printer = new TcpReceiptPrinter();
        await Assert.ThrowsAsync<ArgumentException>(() => printer.SendAsync(IPAddress.Parse("8.8.8.8"), 9100, [1]));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => printer.SendAsync(IPAddress.Loopback, 0, [1]));
        await Assert.ThrowsAsync<ArgumentException>(() => printer.SendAsync(IPAddress.Loopback, 9100, []));
    }

    [Fact]
    public async Task PropagatesCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new TcpReceiptPrinter().SendAsync(IPAddress.Loopback, 9100, [1], cancellation.Token));
    }
}
