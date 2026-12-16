using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Nodes;

internal static class Protocol
{
    internal const int Limit = 1024 * 1024;
    internal static async Task<JsonObject> Read(Stream stream, CancellationToken ct)
    {
        byte[] header = new byte[4];
        await stream.ReadExactlyAsync(header, ct);
        int size = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (size is < 2 or > Limit) throw new InvalidDataException("Invalid frame size");
        byte[] bytes = new byte[size];
        await stream.ReadExactlyAsync(bytes, ct);
        return JsonNode.Parse(bytes, documentOptions:new JsonDocumentOptions { MaxDepth=32 }) as JsonObject
            ?? throw new InvalidDataException("Expected object");
    }
    internal static async Task Write(Stream stream, object frame, CancellationToken ct)
    {
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(frame);
        if (body.Length > Limit) throw new InvalidDataException("Oversized response");
        byte[] header = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(header, body.Length);
        await stream.WriteAsync(header, ct);
        await stream.WriteAsync(body, ct);
        await stream.FlushAsync(ct);
    }
}
