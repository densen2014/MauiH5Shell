namespace MauiH5Shell.Core.Printing;

public sealed class BleChunkWriter
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public async Task SendAsync(
        ReadOnlyMemory<byte> payload,
        int maximumChunkSize,
        Func<ReadOnlyMemory<byte>, CancellationToken, Task> writeAsync,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(writeAsync);
        if (payload.IsEmpty || payload.Length > EscPosReceipt.MaximumBytes)
        {
            throw new ArgumentException("The print job has an invalid size.", nameof(payload));
        }

        if (maximumChunkSize is < 1 or > 512)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumChunkSize));
        }

        await gate.WaitAsync(cancellationToken);
        try
        {
            for (var offset = 0; offset < payload.Length; offset += maximumChunkSize)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var count = Math.Min(maximumChunkSize, payload.Length - offset);
                await writeAsync(payload.Slice(offset, count), cancellationToken);
            }
        }
        finally
        {
            gate.Release();
        }
    }
}
