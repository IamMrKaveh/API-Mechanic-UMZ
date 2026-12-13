using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Tests.TestInfrastructure.Fakes;

public sealed class FakeClamAvServer : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _loop;

    public FakeClamAvServer()
    {
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _loop = Task.Run(AcceptLoopAsync);
    }

    public int Port { get; }

    public string Response { get; set; } = "stream: OK";

    private bool _disposed;

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;
        _disposed = true;

        _cts.Cancel();
        _listener.Stop();
        try
        {
            await _loop;
        }
        catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException)
        {
        }
        _cts.Dispose();
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_cts.Token);
            }
            catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException)
            {
                break;
            }

            _ = HandleClientAsync(client);
        }
    }

    private async Task HandleClientAsync(TcpClient client)
    {
        using (client)
        {
            var stream = client.GetStream();
            var header = new byte[10];
            if (!await ReadExactAsync(stream, header))
                return;

            var lengthBuffer = new byte[4];
            while (true)
            {
                if (!await ReadExactAsync(stream, lengthBuffer))
                    return;

                var chunkLength = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(lengthBuffer);
                if (chunkLength == 0)
                    break;

                var chunk = new byte[chunkLength];
                if (!await ReadExactAsync(stream, chunk))
                    return;
            }

            var responseBytes = Encoding.ASCII.GetBytes(Response + '\0');
            await stream.WriteAsync(responseBytes, _cts.Token);
            await stream.FlushAsync(_cts.Token);
        }
    }

    private async Task<bool> ReadExactAsync(NetworkStream stream, byte[] buffer)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset), _cts.Token);
            if (read == 0)
                return false;
            offset += read;
        }

        return true;
    }
}
