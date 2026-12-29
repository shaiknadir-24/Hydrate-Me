using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading.Tasks;
using System.Text.Json;

namespace HydrateMe.NativeHost
{
    class Program
    {
        private static NamedPipeClientStream? pipeClient;

        static async Task Main(string[] args)
        {
            // Connect to the main WinUI 3 Desktop App via Named Pipes
            pipeClient = new NamedPipeClientStream(".", "HydrateMePipe", PipeDirection.InOut, PipeOptions.Asynchronous);
            try
            {
                // Timeout after 5 seconds if desktop app is not running
                await pipeClient.ConnectAsync(5000);
            }
            catch (Exception)
            {
                // The desktop app is not running. Exit the host.
                return;
            }

            Task pipeReadTask = Task.Run(ReadFromPipe);
            Task stdinReadTask = Task.Run(ReadFromChrome);

            await Task.WhenAny(pipeReadTask, stdinReadTask);
        }

        static void ReadFromChrome()
        {
            Stream stdin = Console.OpenStandardInput();
            while (true)
            {
                byte[] lengthBytes = new byte[4];
                int bytesRead = stdin.Read(lengthBytes, 0, 4);
                if (bytesRead < 4) break; // Connection closed

                int length = BitConverter.ToInt32(lengthBytes, 0);
                byte[] buffer = new byte[length];
                stdin.Read(buffer, 0, length);
                
                // Forward the exact JSON payload to the WinUI Desktop App
                if (pipeClient != null && pipeClient.IsConnected)
                {
                    byte[] payloadLength = BitConverter.GetBytes(length);
                    pipeClient.Write(payloadLength, 0, 4);
                    pipeClient.Write(buffer, 0, length);
                }
            }
        }

        static void ReadFromPipe()
        {
            Stream stdout = Console.OpenStandardOutput();
            while (true)
            {
                byte[] lengthBytes = new byte[4];
                int bytesRead = pipeClient!.Read(lengthBytes, 0, 4);
                if (bytesRead < 4) break; // Pipe closed

                int length = BitConverter.ToInt32(lengthBytes, 0);
                byte[] buffer = new byte[length];
                pipeClient.Read(buffer, 0, length);
                
                // Forward the exact JSON payload to Chrome
                stdout.Write(lengthBytes, 0, 4);
                stdout.Write(buffer, 0, length);
                stdout.Flush();
            }
        }
    }
}
