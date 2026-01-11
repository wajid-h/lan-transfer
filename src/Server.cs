using System.Net;
using System.Net.Sockets;
using System.Text;


class Server
{

    public static List<FileInfo>  ShareableFiles = []; 

    public static FileInfo[] GetShareableFiles(DirectoryInfo directory)
    {
        return directory.GetFiles("*", SearchOption.AllDirectories);
    }


    public static void Main(string[] args)
    {
        DirectoryInfo d_info = new("share");
        if (d_info.Exists)
        Console.WriteLine($"Share directory: {d_info.FullName}");
        else
        {
            Console.WriteLine($"Share directory could not be initialized, goodbye!");
            return;

        }
        ShareableFiles = [..GetShareableFiles(d_info)];
        Console.WriteLine("Share directory active.");
        Console.WriteLine("Server starting..");
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine("Server running at  127.0.1:8080");
        Console.ResetColor();
        RunServer("127.0.0.1" , 8080);

    }   

    public static async void RunServer(string ipAddress,  ushort port)
    {
        IPAddress address =  IPAddress.Parse(ipAddress);
        IPEndPoint endpoint = new (address, port);

        Socket server  =  new (address.AddressFamily, SocketType.Stream, ProtocolType.Tcp  );
            
        server.Bind(endpoint);

        server.Listen();

        while (true)
        {
            Socket clientSocket =   server.Accept();
            byte[]  recievedBuffer =  new byte[1024];   
            clientSocket.Receive(recievedBuffer, SocketFlags.None); 
            string requestContent  =  Encoding.ASCII.GetString(recievedBuffer);
            string[]  headers =  requestContent.Split("\r\n");     
            string[]  requestLine = headers[0].Split(" ");

            string requestFile = requestLine[1];

            Console.WriteLine($"Looking for file: {requestFile} ");

            FileInfo? f_info =  GetCachedFile(requestFile);

            if(f_info != null)
            {   
                FileStream reader = f_info.OpenRead();
                
                long  fileLength =  reader.Length;
                byte[] sendBuff =  new byte[fileLength];
                reader.ReadExactly(sendBuff);
                clientSocket.Send(sendBuff, SocketFlags.None);
                clientSocket.Send(Encoding.ASCII.GetBytes("200 OK"));   

            }
            else
                clientSocket.Send(Encoding.ASCII.GetBytes("404 NOT FOUND"));
            
            
            clientSocket.Close();
        }

    }   

    public static FileInfo? GetCachedFile(string name)
    {
        string fileName =  name.Replace("/", "");
        return ShareableFiles.Find(q =>  q.Name == fileName);
    }
}

