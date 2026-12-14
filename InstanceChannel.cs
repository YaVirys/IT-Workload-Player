using System.IO.Pipes;
using System.Security.Principal;
using System.Text;

namespace ITWorkload.MediaAgent;

public static class InstanceChannel
{
    public static string Name => "ITWorkloadMedia-" + WindowsIdentity.GetCurrent().User!.Value;
    public static bool Send(string command)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", Name, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(2500);
            using var writer = new StreamWriter(client, Encoding.UTF8, leaveOpen: true) { AutoFlush = true };
            writer.WriteLine(command);
            return true;
        }
        catch (TimeoutException) { return false; }
        catch (IOException) { return false; }
    }
    public static async Task Listen(Action<string> received, CancellationToken cancellation)
    {
        while (!cancellation.IsCancellationRequested)
        {
            try
            {
                using var server = new NamedPipeServerStream(Name, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync(cancellation);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                timeout.CancelAfter(TimeSpan.FromSeconds(2));
                using var reader = new StreamReader(server, Encoding.UTF8, leaveOpen: true);
                // Only a short local control message; never accept arbitrary commands or paths.
                var buffer = new char[32];
                var count = 0;
                while (count < buffer.Length)
                {
                    var read = await reader.ReadAsync(buffer.AsMemory(count), timeout.Token);
                    if (read == 0) break;
                    count += read;
                    if (Array.IndexOf(buffer, '\n', 0, count) >= 0) break;
                }
                var command = new string(buffer, 0, count).Trim('\uFEFF', '\r', '\n');
                if (command is "show" or "shutdown") received(command);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { break; }
            catch (OperationCanceledException) { }
            catch (IOException) { }
        }
    }
}

