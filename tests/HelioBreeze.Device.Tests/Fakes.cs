using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using HelioBreeze.Device;
using HelioBreeze.Device.Simulation;

namespace HelioBreeze.Device.Tests;

/// <summary>easyControls Modbus TCP server on a free loopback port, backed by a <see cref="SimulatedEasyControls"/>.</summary>
internal sealed class FakeEasyControlsServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _loop;

    public FakeEasyControlsServer(SimulatedEasyControls unit)
    {
        Unit = unit;
        _listener.Start();
        _loop = AcceptAsync();
    }

    public SimulatedEasyControls Unit { get; }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>Number of Modbus requests received.</summary>
    public int Requests { get; private set; }

    /// <summary>Closes the connection without answering when a written text (variable name or assignment) matches.</summary>
    public Func<string, bool> DropConnectionOn { get; set; } = _ => false;

    /// <summary>Rejects a read of this variable with Modbus exception 2 (illegal address).</summary>
    public string? UnsupportedVariable { get; set; }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        await _loop.ContinueWith(_ => { });
    }

    private async Task AcceptAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
            await ServeAsync(client.GetStream());
        }
    }

    private async Task ServeAsync(NetworkStream stream)
    {
        var requested = string.Empty;
        var header = new byte[7];
        while (true)
        {
            try
            {
                await stream.ReadExactlyAsync(header, _stop.Token);
            }
            catch (Exception ex) when (ex is EndOfStreamException or IOException)
            {
                return;
            }

            Requests++;
            var pdu = new byte[BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4)) - 1];
            await stream.ReadExactlyAsync(pdu, _stop.Token);
            byte[] reply;
            if (pdu[0] == HeliosProtocol.WriteMultipleRegisters)
            {
                var text = Encoding.ASCII.GetString(pdu, 6, pdu[5]).TrimEnd('\0');
                if (DropConnectionOn(text))
                    return;
                if (text.Split('=') is [var name, var value])
                    reply = Unit.Write(name, value) ? pdu[..5] : [(byte)(pdu[0] | 0x80), 3];
                else
                {
                    requested = text;
                    reply = pdu[..5];
                }
            }
            else
            {
                var count = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(3));
                var data = new byte[count * 2];
                Encoding.ASCII.GetBytes($"{requested}={Unit.Read(requested)}").AsSpan().CopyTo(data);
                reply = requested == UnsupportedVariable
                    ? [HeliosProtocol.ReadHoldingRegisters | 0x80, 2]
                    : [HeliosProtocol.ReadHoldingRegisters, (byte)data.Length, .. data];
            }

            var frame = new byte[7 + reply.Length];
            header.AsSpan(0, 4).CopyTo(frame);
            BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(4), (ushort)(reply.Length + 1));
            frame[6] = header[6];
            reply.CopyTo(frame, 7);
            await stream.WriteAsync(frame, _stop.Token);
        }
    }
}

/// <summary>Answers every HTTP request with 200 and the given Server header, like the easyControls web interface.</summary>
internal sealed class FakeWebServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _loop;

    public FakeWebServer(string server)
    {
        _listener.Start();
        _loop = ServeAsync(Encoding.ASCII.GetBytes($"HTTP/1.0 200 OK\r\nServer: {server}\r\nContent-Type: text/html\r\n\r\n<html></html>"));
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        await _loop.ContinueWith(_ => { });
    }

    private async Task ServeAsync(byte[] response)
    {
        var buffer = new byte[4096];
        while (!_stop.IsCancellationRequested)
        {
            using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
            var stream = client.GetStream();
            var head = string.Empty;
            while (!head.Contains("\r\n\r\n", StringComparison.Ordinal))
            {
                var read = await stream.ReadAsync(buffer, _stop.Token);
                if (read == 0)
                    break;
                head += Encoding.ASCII.GetString(buffer, 0, read);
            }

            await stream.WriteAsync(response, _stop.Token);
        }
    }
}
