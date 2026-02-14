using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Battleships.Common;

public class MessageHandler
{
    private readonly NetworkStream _stream;

    private const int MaxMessageBytes = 1024 * 1024;

    public MessageHandler(NetworkStream stream)
    {
        _stream = stream;
    }

  
    public async Task SendAsync(GameMessageDTO message)
    {
        try
        {
            var json = JsonSerializer.Serialize(message);
            var data = Encoding.UTF8.GetBytes(json);

            if (data.Length > MaxMessageBytes)
                return;

            var length = BitConverter.GetBytes(data.Length);

            await _stream.WriteAsync(length, 0, length.Length);
            await _stream.WriteAsync(data, 0, data.Length);
            try { await _stream.FlushAsync(); } catch { }
        }
        catch (IOException) { }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
    }

    public async Task<GameMessageDTO?> ReceiveAsync()
    {
        try
        {
            var lengthBuffer = new byte[4];
            bool okLen = await ReadExactlyAsync(_stream, lengthBuffer, 0, 4);
            if (!okLen) return null;

            int length = BitConverter.ToInt32(lengthBuffer, 0);

            if (length <= 0 || length > MaxMessageBytes)
            {
                return null;
            }

            var dataBuffer = new byte[length];
            bool okData = await ReadExactlyAsync(_stream, dataBuffer, 0, length);
            if (!okData) return null;

            var json = Encoding.UTF8.GetString(dataBuffer);
            return JsonSerializer.Deserialize<GameMessageDTO>(json);
        }
        catch (IOException)
        {
            return null;
        }
        catch (SocketException)
        {
            return null;
        }
        catch (ObjectDisposedException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task<bool> ReadExactlyAsync(NetworkStream stream, byte[] buffer, int offset, int count)
    {
        int totalRead = 0;
        while (totalRead < count)
        {
            int read = await stream.ReadAsync(buffer, offset + totalRead, count - totalRead);
            if (read == 0)
                return false;

            totalRead += read;
        }
        return true;
    }
}
