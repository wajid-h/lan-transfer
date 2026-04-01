using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Collections.Generic;

class Server
{
    public static List<FileInfo> ShareableFiles = new();

    public static FileInfo[] GetShareableFiles(DirectoryInfo directory)
    {
        return directory.GetFiles("*", SearchOption.AllDirectories);
    }

    public static void Main(string[] args)
    {
        DirectoryInfo d_info = new("share");

        if (!d_info.Exists)
        {
            Console.WriteLine("Share directory could not be initialized, goodbye!");
            return;
        }

        Console.WriteLine($"Share directory: {d_info.FullName}");

        ShareableFiles = new List<FileInfo>(GetShareableFiles(d_info));

        Console.WriteLine("Share directory active.");
        Console.WriteLine("Server starting...\n");

        PrintLANAddresses(8080);

        RunServer(IPAddress.Any, 8080);
    }

    public static void PrintLANAddresses(int port)
    {
        var host = Dns.GetHostEntry(Dns.GetHostName());

        Console.ForegroundColor = ConsoleColor.Green;

        foreach (var ip in host.AddressList)
        {
            if (ip.AddressFamily == AddressFamily.InterNetwork)
            {
                Console.WriteLine($"Server running at http://{ip}:{port}");
            }
        }

        Console.ResetColor();
        Console.WriteLine();
    }

    public static void RunServer(IPAddress ipAddress, ushort port)
    {
        IPEndPoint endpoint = new(ipAddress, port);

        Socket server = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

        server.Bind(endpoint);
        server.Listen(10);

        Console.WriteLine("Listening for connections...\n");

        while (true)
        {
            Socket clientSocket = server.Accept();

            try
            {
                byte[] buffer = new byte[1024];
                int received = clientSocket.Receive(buffer);

                string request = Encoding.ASCII.GetString(buffer, 0, received);

                string[] lines = request.Split("\r\n");
                string[] requestLine = lines[0].Split(" ");

                string requestFile = requestLine[1];

                Console.WriteLine($"Request: {requestFile}");

                FileInfo? f_info = GetCachedFile(requestFile);

                if (f_info != null)
                {
                    SendFile(clientSocket, f_info);
                }
                else
                {
                    Send404(clientSocket);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
            }

            clientSocket.Close();
        }
    }

    public static void SendFile(Socket client, FileInfo file)
    {
        using FileStream fs = new(file.FullName, FileMode.Open, FileAccess.Read, FileShare.Read,
                                  bufferSize: 65536, useAsync: false);

        long fileSize = fs.Length;
        string header =
            "HTTP/1.1 200 OK\r\n" +
            $"Content-Length: {fileSize}\r\n" +
            "Connection: close\r\n\r\n";

        client.Send(Encoding.ASCII.GetBytes(header));
        client.SendBufferSize = 65536;

        byte[] chunk = new byte[65536]; // 64 KB chunks
        int bytesRead;
        while ((bytesRead = fs.Read(chunk, 0, chunk.Length)) > 0)
        {
            int totalSent = 0;
            while (totalSent < bytesRead) // guard against partial sends
            {
                int sent = client.Send(chunk, totalSent, bytesRead - totalSent, SocketFlags.None);
                totalSent += sent;
            }
        }
    }

    public static void Send404(Socket client)
    {
        string header =
            "HTTP/1.1 404 Not Found\r\n" +
            "Content-Length: 0\r\n" +
            "Connection: close\r\n\r\n";

        client.Send(Encoding.ASCII.GetBytes(header));
    }

    public static FileInfo? GetCachedFile(string name)
    {
        string fileName = name.Replace("/", "");
        return ShareableFiles.Find(q => q.Name.Equals(fileName, StringComparison.OrdinalIgnoreCase));
    }
}