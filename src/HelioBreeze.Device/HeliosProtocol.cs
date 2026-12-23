using System.Buffers.Binary;
using System.Text;

namespace HelioBreeze.Device;

/// <summary>
/// The easyControls dialect of Modbus TCP (Helios document 82269): variables are exchanged as NUL-terminated ASCII text
/// in the holding registers starting at register 1 (protocol address 0).
/// </summary>
/// <remarks>
/// Reading a variable means writing its name ("v00104") and then reading the registers back, which return "v00104=10.0".
/// Writing means writing "v00102=3". The unit keeps the requested variable per connection, so a read pair must not be
/// interleaved with other requests on the same connection.
/// </remarks>
public static class HeliosProtocol
{
    /// <summary>Modbus function "read holding registers".</summary>
    public const byte ReadHoldingRegisters = 3;

    /// <summary>Modbus function "write multiple registers".</summary>
    public const byte WriteMultipleRegisters = 16;

    /// <summary>
    /// Registers read per variable. The controller requests 40 bytes for the variables it queries,
    /// including the NUL terminator and zero padding.
    /// </summary>
    public const ushort ReadRegisterCount = 20;

    /// <summary>Length of the Modbus TCP header (MBAP) without the unit id.</summary>
    private const int MbapLength = 6;

    /// <summary>Encodes text as NUL-terminated ASCII padded to whole 16-bit registers.</summary>
    /// <param name="text">Variable name or "name=value" assignment.</param>
    /// <returns>The register payload, an even number of bytes.</returns>
    /// <exception cref="ArgumentException">The text contains non-printable or non-ASCII characters or is too long for one request.</exception>
    public static byte[] EncodeText(string text)
    {
        if (text.Any(c => c is < ' ' or > '~'))
            throw new ArgumentException("Helios variables are plain ASCII.", nameof(text));
        var length = text.Length + 1;
        length += length % 2;
        if (length > 2 * 123)
            throw new ArgumentException("Text is too long for one Modbus request.", nameof(text));

        var bytes = new byte[length];
        Encoding.ASCII.GetBytes(text, bytes);
        return bytes;
    }

    /// <summary>Extracts the value from a read response ("v00104=10.0").</summary>
    /// <param name="variable">The requested variable name.</param>
    /// <param name="registers">Register bytes returned by the unit.</param>
    /// <returns>The value text after '='.</returns>
    /// <exception cref="HeliosException">The response belongs to a different variable or is malformed.</exception>
    public static string DecodeValue(string variable, ReadOnlySpan<byte> registers)
    {
        var end = registers.IndexOf((byte)0);
        var text = Encoding.ASCII.GetString(end < 0 ? registers : registers[..end]);
        var prefix = variable + "=";
        return text.StartsWith(prefix, StringComparison.Ordinal)
            ? text[prefix.Length..]
            : throw new HeliosException(HeliosErrorKind.Protocol, $"Helios unit answered '{text}' when asked for {variable}.");
    }

    /// <summary>Builds a "write multiple registers" request starting at protocol address 0.</summary>
    /// <param name="transactionId">Modbus transaction id.</param>
    /// <param name="unitId">Modbus unit id.</param>
    /// <param name="payload">Register payload from <see cref="EncodeText"/>.</param>
    /// <returns>The complete Modbus TCP frame.</returns>
    public static byte[] BuildWrite(ushort transactionId, byte unitId, ReadOnlySpan<byte> payload)
    {
        var pdu = new byte[6 + payload.Length];
        pdu[0] = WriteMultipleRegisters;
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(1), 0);
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(3), (ushort)(payload.Length / 2));
        pdu[5] = (byte)payload.Length;
        payload.CopyTo(pdu.AsSpan(6));
        return Frame(transactionId, unitId, pdu);
    }

    /// <summary>Builds a "read holding registers" request starting at protocol address 0.</summary>
    /// <param name="transactionId">Modbus transaction id.</param>
    /// <param name="unitId">Modbus unit id.</param>
    /// <param name="count">Number of registers to read.</param>
    /// <returns>The complete Modbus TCP frame.</returns>
    public static byte[] BuildRead(ushort transactionId, byte unitId, ushort count)
    {
        var pdu = new byte[5];
        pdu[0] = ReadHoldingRegisters;
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(1), 0);
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(3), count);
        return Frame(transactionId, unitId, pdu);
    }

    /// <summary>Reads one Modbus TCP response from a stream and returns its PDU (function code onwards).</summary>
    /// <param name="stream">Connected stream.</param>
    /// <param name="transactionId">Expected transaction id.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The response PDU.</returns>
    /// <exception cref="HeliosException">The unit answered with a Modbus exception or an unexpected frame.</exception>
    /// <exception cref="EndOfStreamException">The connection closed mid-frame.</exception>
    public static async Task<byte[]> ReadResponseAsync(Stream stream, ushort transactionId, CancellationToken cancellationToken)
    {
        var header = new byte[MbapLength + 1];
        await stream.ReadExactlyAsync(header, cancellationToken);
        var length = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4));
        if (length < 2 || length > 256)
            throw new HeliosException(HeliosErrorKind.Protocol, "Helios unit sent a malformed Modbus frame.");

        var pdu = new byte[length - 1];
        await stream.ReadExactlyAsync(pdu, cancellationToken);
        if (BinaryPrimitives.ReadUInt16BigEndian(header) != transactionId)
            throw new HeliosException(HeliosErrorKind.Protocol, "Helios unit answered out of order.");
        if ((pdu[0] & 0x80) != 0)
        {
            if (pdu.Length != 2)
                throw new HeliosException(HeliosErrorKind.Protocol, "Helios unit sent a malformed Modbus exception.");
            throw new HeliosException(HeliosErrorKind.Protocol, $"Helios unit rejected the request (Modbus exception {pdu[1]}).")
            {
                ModbusExceptionCode = pdu[1],
            };
        }
        return pdu;
    }

    /// <summary>Prepends the MBAP header to a PDU.</summary>
    private static byte[] Frame(ushort transactionId, byte unitId, ReadOnlySpan<byte> pdu)
    {
        var frame = new byte[MbapLength + 1 + pdu.Length];
        BinaryPrimitives.WriteUInt16BigEndian(frame, transactionId);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(2), 0);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(4), (ushort)(pdu.Length + 1));
        frame[MbapLength] = unitId;
        pdu.CopyTo(frame.AsSpan(MbapLength + 1));
        return frame;
    }
}
