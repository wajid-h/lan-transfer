using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Collections.Generic;
using System.IO.Compression;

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

                string requestPath = requestLine[1].Trim('/');

                Console.WriteLine($"Request: {requestPath}");

                var file = GetCachedFile(requestPath);
                var dir = GetDirectory(requestPath);

                if (file != null)
                {
                    SendFile(clientSocket, file);
                }
                else if (dir != null)
                {
                    SendDirectoryAsZip(clientSocket, dir);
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
            $"Content-Disposition: attachment; filename=\"{file.Name}\"\r\n" +
            "Connection: close\r\n\r\n";

        client.Send(Encoding.ASCII.GetBytes(header));

        byte[] chunk = new byte[65536];
        int bytesRead;

        while ((bytesRead = fs.Read(chunk, 0, chunk.Length)) > 0)
        {
            int totalSent = 0;
            while (totalSent < bytesRead)
            {
                int sent = client.Send(chunk, totalSent, bytesRead - totalSent, SocketFlags.None);
                totalSent += sent;
            }
        }
    }

    public static void SendDirectoryAsZip(Socket client, DirectoryInfo dir)
    {
        string tempZip = Path.GetTempFileName() + ".zip";

        try
        {
            ZipFile.CreateFromDirectory(dir.FullName, tempZip);

            using FileStream fs = new(tempZip, FileMode.Open, FileAccess.Read);

            string header =
                "HTTP/1.1 200 OK\r\n" +
                $"Content-Length: {fs.Length}\r\n" +
                $"Content-Disposition: attachment; filename=\"{dir.Name}.zip\"\r\n" +
                "Connection: close\r\n\r\n";

            client.Send(Encoding.ASCII.GetBytes(header));

            byte[] buffer = new byte[65536];
            int read;

            while ((read = fs.Read(buffer, 0, buffer.Length)) > 0)
            {
                client.Send(buffer, 0, read, SocketFlags.None);
            }
        }
        finally
        {
            if (File.Exists(tempZip))
                File.Delete(tempZip);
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
        string fileName = Path.GetFileName(name);

        return ShareableFiles.Find(q =>
            q.Name.Equals(fileName, StringComparison.OrdinalIgnoreCase));
    }

    public static DirectoryInfo? GetDirectory(string name)
    {
        DirectoryInfo baseDir = new("share");

        foreach (var dir in baseDir.GetDirectories("*", SearchOption.AllDirectories))
        {
            if (dir.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                return dir;
        }

        return null;
    }
}