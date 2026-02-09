using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

using Hotel.Domain.Networking;

namespace Hotel.Osoblje
{
    internal static class OsobljeApp
    {
        private static Socket _sock;
        private static readonly List<string> _pendingTasks = new List<string>();

        public static void Main(string[] args)
        {
            try
            {
                Run(args);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[MAIN] " + ex.Message);
            }
        }

        private static void Run(string[] args)
        {
            string serverIp = "127.0.0.1";
            if (args != null && args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
                serverIp = args[0].Trim();

            Console.WriteLine("======================== HOTEL OSOBLJE ========================");
            Console.WriteLine("Server IP (ENTER za 127.0.0.1):");
            string inp = Safe.ReadLineNonNull();
            if (!string.IsNullOrWhiteSpace(inp)) serverIp = inp.Trim();

            Console.WriteLine("Unesi ID osoblja (broj):");
            int staffId = Safe.ToInt(Safe.ReadLineNonNull(), 0);

            Console.WriteLine("Unesi ime:");
            string ime = Safe.ReadLineNonNull();

            Console.WriteLine("Unesi prezime:");
            string prezime = Safe.ReadLineNonNull();

            if (!ConnectBlocking(serverIp, NetConfig.TcpStaffPort))
            {
                Console.WriteLine("Neuspesno povezivanje. Kraj.");
                return;
            }

            Console.WriteLine("Povezan na server: " + serverIp + ":" + NetConfig.TcpStaffPort);

            TrySend(new Envelope
            {
                Type = MessageType.Ping,
                Text = "STAFF|" + staffId + "|" + ime + "|" + prezime
            });

            Console.WriteLine();
            Console.WriteLine("Komande:");
            Console.WriteLine("  T  - prikazi primljene zadatke");
            Console.WriteLine("  D  - oznaci zadatak kao zavrsen (salje serveru)");
            Console.WriteLine("  Q  - izlaz");
            Console.WriteLine();

            bool running = true;
            while (running)
            {
                PollReceive();

                if (Console.KeyAvailable)
                {
                    ConsoleKeyInfo key = Console.ReadKey(true);

                    if (key.Key == ConsoleKey.Q) running = false;
                    else if (key.Key == ConsoleKey.T) PrintTasks();
                    else if (key.Key == ConsoleKey.D) MarkDoneAndSend(staffId, ime, prezime);
                }

                WaitSmall();
            }

            CloseSocket();
            Console.WriteLine("Izlaz.");
        }

        private static void WaitSmall()
        {
            if (_sock == null) return;

            try
            {                _sock.Poll(50_000, SelectMode.SelectRead);
            }
            catch (SocketException ex)
            {
                Console.WriteLine("[SOCKET: WaitSmall] " + ex.SocketErrorCode);
            }
        }

        private static bool ConnectBlocking(string ip, int port)
        {
            try
            {
                CloseSocket();

                _sock = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

                IPAddress addr = IPAddress.Loopback;
                try { addr = IPAddress.Parse(ip); }
                catch { addr = IPAddress.Loopback; }

                _sock.Connect(new IPEndPoint(addr, port));
                _sock.Blocking = true;

                return true;
            }
            catch (SocketException ex)
            {
                Console.WriteLine("[SOCKET: Connect] " + ex.SocketErrorCode);
                CloseSocket();
                return false;
            }
        }

        private static void PollReceive()
        {
            if (_sock == null) return;

            bool readable = false;
            try
            {
                readable = _sock.Poll(NetConfig.PollTimeoutUs, SelectMode.SelectRead);
            }
            catch (SocketException ex)
            {
                Console.WriteLine("[SOCKET: PollReceive Poll] " + ex.SocketErrorCode);
                readable = false;
            }

            if (!readable) return;

            int avail = 0;
            try
            {
                avail = _sock.Available;
            }
            catch (SocketException ex)
            {
                Console.WriteLine("[SOCKET: Available] " + ex.SocketErrorCode);
                CloseSocket();
                return;
            }

            if (avail == 0)
            {
                CloseSocket();
                return;
            }

            Envelope env = TryReceive();
            bool empty = (env.Type == MessageType.None)
                         && (string.IsNullOrEmpty(env.Text))
                         && (env.Payload == null || env.Payload.Length == 0);

            if (empty) return;

            HandleEnvelope(env);
        }

        private static void HandleEnvelope(Envelope env)
        {
            if (env == null) env = new Envelope();

            if (env.Type == MessageType.Server_TaskAssigned)
            {
                string taskText = env.Text ?? "";
                if (taskText.Length == 0) taskText = "[ZADATAK] (prazan tekst)";

                _pendingTasks.Add(taskText);

                Console.WriteLine();
                Console.WriteLine("Primljen zadatak: " + taskText);
                Console.WriteLine("Pritisni T da vidis listu zadataka.");
                return;
            }

            if (env.Type == MessageType.Error)
            {
                Console.WriteLine();
                Console.WriteLine("SERVER ERROR: " + (env.Text ?? ""));
                return;
            }

            if (env.Type != MessageType.Pong)
            {
                Console.WriteLine();
                Console.WriteLine("Primljeno: " + env.Type + " | " + (env.Text ?? ""));
            }
        }

        private static void PrintTasks()
        {
            Console.WriteLine();
            Console.WriteLine("=========================== ZADACI (" + _pendingTasks.Count + ") ===========================");
            for (int i = 0; i < _pendingTasks.Count; i++)
                Console.WriteLine((i + 1) + ") " + _pendingTasks[i]);
            Console.WriteLine("==================================================================");
        }

        private static void MarkDoneAndSend(int staffId, string ime, string prezime)
        {
            if (_pendingTasks.Count == 0)
            {
                Console.WriteLine("Nema zadataka.");
                return;
            }

            PrintTasks();
            Console.WriteLine("Unesi broj zadatka koji je zavrsen:");
            int idx = Safe.ToInt(Safe.ReadLineNonNull(), 0) - 1;

            if (idx < 0 || idx >= _pendingTasks.Count)
            {
                Console.WriteLine("Nevalidan broj.");
                return;
            }

            string task = _pendingTasks[idx];
            _pendingTasks.RemoveAt(idx);

            Envelope env = new Envelope
            {
                Type = MessageType.Staff_TaskDone,
                Text = "DONE|" + staffId + "|" + (ime ?? "") + "|" + (prezime ?? "") + "|" + task
            };

            bool ok = TrySend(env);
            Console.WriteLine(ok ? "Poslato serveru (TaskDone)." : "Neuspesno slanje potvrde.");
        }

        private static bool TrySend(Envelope env)
        {
            if (_sock == null) return false;
            if (env == null) env = new Envelope();

            byte[] payload = NetSerializer.SerializeObject(env);
            if (payload == null) payload = new byte[0];

            int len = payload.Length;
            byte[] lenBytes = BitConverter.GetBytes(len);

            if (!SendAll(lenBytes)) return false;
            if (len > 0) return SendAll(payload);

            return true;
        }

        private static Envelope TryReceive()
        {
            if (_sock == null) return new Envelope();

            byte[] lenBuf = ReceiveExactly(4);
            if (lenBuf == null || lenBuf.Length != 4) return new Envelope();

            int len = 0;
            try { len = BitConverter.ToInt32(lenBuf, 0); }
            catch { return new Envelope(); }

            if (len <= 0 || len > 5_000_000) return new Envelope();

            byte[] payload = ReceiveExactly(len);
            if (payload == null || payload.Length != len) return new Envelope();

            Envelope env = NetSerializer.DeserializeObject<Envelope>(payload);
            if (env == null) env = new Envelope();
            return env;
        }

        private static bool SendAll(byte[] data)
        {
            if (_sock == null) return false;
            if (data == null) return false;

            try
            {
                int total = 0;
                while (total < data.Length)
                {
                    int sent = _sock.Send(data, total, data.Length - total, SocketFlags.None);
                    if (sent <= 0) return false;
                    total += sent;
                }

                return true;
            }
            catch (SocketException ex)
            {
                Console.WriteLine("[SOCKET: SendAll] " + ex.SocketErrorCode);
                return false;
            }
        }

        private static byte[] ReceiveExactly(int n)
        {
            if (_sock == null) return new byte[0];
            if (n <= 0) return new byte[0];

            try
            {
                byte[] buf = new byte[n];
                int read = 0;

                while (read < n)
                {
                    int r = _sock.Receive(buf, read, n - read, SocketFlags.None);
                    if (r <= 0) return new byte[0];
                    read += r;
                }

                return buf;
            }
            catch (SocketException ex)
            {
                Console.WriteLine("[SOCKET: ReceiveExactly] " + ex.SocketErrorCode);
                return new byte[0];
            }
        }

        private static void CloseSocket()
        {
            if (_sock == null) return;

            try { _sock.Shutdown(SocketShutdown.Both); }
            catch (SocketException ex) { Console.WriteLine("[SOCKET: Shutdown] " + ex.SocketErrorCode); }

            try { _sock.Close(); }
            catch (SocketException ex) { Console.WriteLine("[SOCKET: Close] " + ex.SocketErrorCode); }

            try { _sock.Dispose(); }
            catch (SocketException ex) { Console.WriteLine("[SOCKET: Dispose] " + ex.SocketErrorCode); }

            _sock = null;
        }
    }
}
