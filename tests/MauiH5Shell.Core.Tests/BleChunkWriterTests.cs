using MauiH5Shell.Core.Printing;

namespace MauiH5Shell.Core.Tests;

public class BleChunkWriterTests
{
    [Fact]
    public async Task BlogExamplePreservesCompleteReceipt()
    {
        var bytes = new EscPosReceipt().Line("BLE TEST").Feed(2).ToArray();
        var writer = new BleChunkWriter();
        var chunks = new List<byte[]>();

        await writer.SendAsync(bytes, 8, (chunk, cancellationToken) =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            chunks.Add(chunk.ToArray());
            return Task.CompletedTask;
        });

        Assert.All(chunks, chunk => Assert.InRange(chunk.Length, 1, 8));
        Assert.Equal(bytes, chunks.SelectMany(chunk => chunk).ToArray());
    }

    [Fact]
    public async Task WritesOrderedChunksUsingProvidedLimit()
    {
        var chunks = new List<byte[]>();
        await new BleChunkWriter().SendAsync(new byte[] { 1, 2, 3, 4, 5 }, 2, (chunk, _) =>
        {
            chunks.Add(chunk.ToArray());
            return Task.CompletedTask;
        });
        Assert.Equal(3, chunks.Count);
        Assert.Equal(new byte[] { 1, 2 }, chunks[0]);
        Assert.Equal(new byte[] { 3, 4 }, chunks[1]);
        Assert.Equal(new byte[] { 5 }, chunks[2]);
    }

    [Fact]
    public async Task StopsImmediatelyAndPropagatesWriteFailure()
    {
        var calls = 0;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new BleChunkWriter().SendAsync(new byte[] { 1, 2, 3 }, 1, (_, _) =>
            {
                calls++;
                if (calls == 2)
                {
                    throw new InvalidOperationException("write failed");
                }

                return Task.CompletedTask;
            }));
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task ReleasesGateAfterFailure()
    {
        var writer = new BleChunkWriter();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            writer.SendAsync(new byte[] { 1 }, 1, (_, _) => throw new InvalidOperationException()));
        var called = false;
        await writer.SendAsync(new byte[] { 2 }, 1, (_, _) =>
        {
            called = true;
            return Task.CompletedTask;
        });
        Assert.True(called);
    }

    [Fact]
    public async Task RejectsInvalidChunkSizeAndEmptyJob()
    {
        var writer = new BleChunkWriter();
        static Task Write(ReadOnlyMemory<byte> _, CancellationToken token) => Task.CompletedTask;
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => writer.SendAsync(new byte[] { 1 }, 0, Write));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => writer.SendAsync(new byte[] { 1 }, 513, Write));
        await Assert.ThrowsAsync<ArgumentException>(() => writer.SendAsync(ReadOnlyMemory<byte>.Empty, 1, Write));
    }

    [Fact]
    public async Task CancellationPreventsLaterChunks()
    {
        using var cancellation = new CancellationTokenSource();
        var calls = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new BleChunkWriter().SendAsync(new byte[] { 1, 2 }, 1, (_, _) =>
            {
                calls++;
                cancellation.Cancel();
                return Task.CompletedTask;
            }, cancellation.Token));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task SerializesConcurrentJobs()
    {
        var writer = new BleChunkWriter();
        var firstChunkStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new List<byte>();
        async Task Write(ReadOnlyMemory<byte> chunk, CancellationToken token)
        {
            calls.Add(chunk.Span[0]);
            if (chunk.Span[0] == 1)
            {
                firstChunkStarted.SetResult();
                await releaseFirst.Task.WaitAsync(token);
            }
        }

        var first = writer.SendAsync(new byte[] { 1, 2 }, 1, Write);
        await firstChunkStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second = writer.SendAsync(new byte[] { 3, 4 }, 1, Write);
        Assert.False(second.IsCompleted);
        releaseFirst.SetResult();
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, calls);
    }
}
