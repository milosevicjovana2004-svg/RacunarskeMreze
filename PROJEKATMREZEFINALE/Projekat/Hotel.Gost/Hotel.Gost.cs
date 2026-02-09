using System;
using System.Net;
using System.Net.Sockets;

using Hotel.Domain.Networking;

namespace Hotel.Gost
{
    internal static class GostApp
    {
        private static Socket _udp;
        private static IPEndPoint _serverEp;

        private static string _reservationId = "";
        private static int _apartmentNumber = 0;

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

            Console.WriteLine("============================== HOTEL GOST ==============================");
            Console.WriteLine("Server IP (ENTER za 127.0.0.1):");
            string inp = Safe.ReadLineNonNull();
            if (!string.IsNullOrWhiteSpace(inp))
                serverIp = inp.Trim();

            if (!InitUdp(serverIp, NetConfig.UdpGuestPort))
            {
                Console.WriteLine("Neuspesna inicijalizacija UDP-a. Kraj.");
                return;
            }

            Console.WriteLine("UDP spreman. Server: " + _serverEp.Address + ":" + _serverEp.Port);
            Console.WriteLine();

            bool running = true;
            while (running)
            {
                PollReceiveOnce();

                PrintMenu();
                Console.Write("> ");
                string cmd = Safe.ReadLineNonNull().Trim().ToUpperInvariant();

                if (cmd == "Q")
                {
                    running = false;
                }
                else if (cmd == "1")
                {
                    RequestFreeApartments();
                    PollReceiveMultiple(6);
                }
                else if (cmd == "2")
                {
                    RequestReservation();
                    PollReceiveMultiple(10);
                }
                else if (cmd == "3")
                {
                    SendAlarm();
                    PollReceiveMultiple(6);
                }
                else if (cmd == "4")
                {
                    SendOrder();
                    PollReceiveMultiple(6);
                }
                else if (cmd == "5")
                {
                    Checkout();
                    PollReceiveMultiple(12);
                }
                else
                {
                    Console.WriteLine("Nepoznata komanda.");
                }
            }

            CloseUdp();
            Console.WriteLine("Izlaz.");
        }

        private static void PrintMenu()
        {
            Console.WriteLine();
            Console.WriteLine("Komande:");
            Console.WriteLine("  1 - Zatrazi listu slobodnih apartmana");
            Console.WriteLine("  2 - Zatrazi rezervaciju (klasa + broj gostiju)");
            Console.WriteLine("  3 - Posalji ALARM");
            Console.WriteLine("  4 - Posalji NARUDZBINU");
            Console.WriteLine("  5 - ODJAVI SE (racun)");
            Console.WriteLine("  Q - Izlaz");
            Console.WriteLine();
            if (!string.IsNullOrWhiteSpace(_reservationId))
            {
                Console.WriteLine("Aktivna rezervacija: " + _reservationId + " | Apartman: " + _apartmentNumber);
            }
        }

        private static bool InitUdp(string serverIp, int serverPort)
        {
            try
            {
                CloseUdp();

                _udp = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                _udp.Blocking = false;

                IPAddress ip = IPAddress.Loopback;
                try
                {
                    ip = IPAddress.Parse(serverIp);
                }
                catch
                {
                    ip = IPAddress.Loopback;
                }

                _serverEp = new IPEndPoint(ip, serverPort);

                _udp.Bind(new IPEndPoint(IPAddress.Any, 0));

                return true;
            }
            catch (SocketException ex)
            {
                Console.WriteLine("[SOCKET: InitUdp] " + ex.SocketErrorCode);
                CloseUdp();
                return false;
            }
        }

        private static void RequestFreeApartments()
        {
            Envelope env = new Envelope
            {
                Type = MessageType.Guest_RequestFreeApartments,
                Text = "FREE_APTS"
            };

            bool ok = TrySend(env);
            Console.WriteLine(ok ? "Poslat zahtev za slobodne apartmane." : "Neuspesno slanje.");
        }

        private static void RequestReservation()
        {
            Console.WriteLine("Unesi klasu apartmana (1/2/3):");
            int k = Safe.ToInt(Safe.ReadLineNonNull(), 0);

            Console.WriteLine("Unesi broj gostiju:");
            int brGostiju = Safe.ToInt(Safe.ReadLineNonNull(), 0);

            Envelope env = new Envelope
            {
                Type = MessageType.Guest_RequestReservation,
                Text = "RESERVE|" + k + "|" + brGostiju
            };

            bool ok = TrySend(env);
            Console.WriteLine(ok ? "Poslat zahtev za rezervaciju." : "Neuspesno slanje.");
        }

        private static void SendAlarm()
        {
            Console.WriteLine("Unesi broj apartmana (ako znas, inace 0):");
            int apt = Safe.ToInt(Safe.ReadLineNonNull(), 0);

            Console.WriteLine("Opis alarma:");
            string opis = Safe.ReadLineNonNull();

            Envelope env = new Envelope
            {
                Type = MessageType.Guest_Alarm,
                ApartmentNumber = apt,
                ReservationId = _reservationId ?? "",
                Text = "ALARM|" + apt + "|" + (opis ?? "")
            };

            bool ok = TrySend(env);
            Console.WriteLine(ok ? "Poslat alarm." : "Neuspesno slanje alarma.");
        }

        private static void SendOrder()
        {
            if (string.IsNullOrWhiteSpace(_reservationId))
            {
                Console.WriteLine("Nemate aktivnu rezervaciju. Prvo uradite rezervaciju (2).");
                return;
            }

            Console.WriteLine("Stavka:");
            string stavka = Safe.ReadLineNonNull();

            Console.WriteLine("Kolicina:");
            int kol = Safe.ToInt(Safe.ReadLineNonNull(), 1);

            Console.WriteLine("Cena po komadu (npr 3.5):");
            double cena = Safe.ToDouble(Safe.ReadLineNonNull(), 0.0);

            Envelope env = new Envelope
            {
                Type = MessageType.Guest_Order,
                ApartmentNumber = _apartmentNumber,
                ReservationId = _reservationId ?? "",
                Text = "ORDER|" + _apartmentNumber + "|" + (stavka ?? "") + "|" + kol + "|" + cena
            };

            bool ok = TrySend(env);
            Console.WriteLine(ok ? "Poslata narudzbina." : "Neuspesno slanje narudzbine.");
        }

        private static void Checkout()
        {
            if (string.IsNullOrWhiteSpace(_reservationId))
            {
                Console.WriteLine("Nemate aktivnu rezervaciju za odjavu.");
                return;
            }

            Envelope env = new Envelope
            {
                Type = MessageType.Guest_Checkout,
                ReservationId = _reservationId ?? "",
                ApartmentNumber = _apartmentNumber,
                Text = "CHECKOUT"
            };

            bool ok = TrySend(env);
            Console.WriteLine(ok ? "Zahtev za odjavu poslat (cekam racun)..." : "Neuspesno slanje odjave.");
        }

        private static bool TrySend(Envelope env)
        {
            if (_udp == null) return false;
            if (_serverEp == null) return false;
            if (env == null) env = new Envelope();

            byte[] data = NetSerializer.SerializeObject(env);
            if (data == null) data = new byte[0];

            int sent = 0;
            try
            {
                sent = _udp.SendTo(data, _serverEp);
            }
            catch (SocketException ex)
            {
                Console.WriteLine("[SOCKET: UDP SendTo] " + ex.SocketErrorCode);
                sent = 0;
            }

            return sent > 0;
        }

        private static void PollReceiveOnce()
        {
            if (_udp == null) return;

            bool readable = false;
            try
            {
                readable = _udp.Poll(NetConfig.PollTimeoutUs, SelectMode.SelectRead);
            }
            catch (SocketException ex)
            {
                Console.WriteLine("[SOCKET: UDP Poll] " + ex.SocketErrorCode);
                readable = false;
            }

            if (!readable) return;

            Envelope env = TryReceive();
            bool empty = (env.Type == MessageType.None)
                         && (string.IsNullOrEmpty(env.Text))
                         && (env.Payload == null || env.Payload.Length == 0);

            if (!empty)
                HandleIncoming(env);
        }

        private static void PollReceiveMultiple(int attempts)
        {
            if (attempts <= 0) attempts = 1;

            for (int i = 0; i < attempts; i++)
                PollReceiveOnce();
        }

        private static Envelope TryReceive()
        {
            if (_udp == null) return new Envelope();

            byte[] buf = new byte[NetConfig.BufferSize];
            EndPoint remote = new IPEndPoint(IPAddress.Any, 0);

            int r = 0;
            try
            {
                r = _udp.ReceiveFrom(buf, ref remote);
            }
            catch (SocketException ex)
            {
                Console.WriteLine("[SOCKET: UDP ReceiveFrom] " + ex.SocketErrorCode);
                r = 0;
            }

            if (r <= 0) return new Envelope();

            byte[] data = new byte[r];
            try
            {
                Buffer.BlockCopy(buf, 0, data, 0, r);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[UDP Copy] " + ex.Message);
                data = new byte[0];
            }

            Envelope env = NetSerializer.DeserializeObject<Envelope>(data);
            if (env == null) env = new Envelope();
            return env;
        }

        private static void HandleIncoming(Envelope env)
        {
            PrintEnvelope(env);

            if (env.Type == MessageType.Server_ReservationApproved)
            {
                if (!string.IsNullOrWhiteSpace(env.ReservationId))
                    _reservationId = env.ReservationId;

                if (env.ApartmentNumber != 0)
                    _apartmentNumber = env.ApartmentNumber;
            }

            // racun
            if (env.Type == MessageType.Server_Bill)
            {
                Console.WriteLine();
                Console.WriteLine("============================== RACUN ==============================");
                Console.WriteLine(env.Text ?? "");
                Console.WriteLine("===================================================================");
                _reservationId = "";
                _apartmentNumber = 0;
            }
        }

        private static void PrintEnvelope(Envelope env)
        {
            Console.WriteLine();
            Console.WriteLine("============================== ODGOVOR OD SERVERA ==============================");
            Console.WriteLine("Tip: " + env.Type);
            Console.WriteLine("Text: " + (env.Text ?? ""));
            if (env.ApartmentNumber != 0) Console.WriteLine("Apartman: " + env.ApartmentNumber);
            if (!string.IsNullOrWhiteSpace(env.ReservationId)) Console.WriteLine("Rezervacija: " + env.ReservationId);
            Console.WriteLine("================================================================================");
        }

        private static void CloseUdp()
        {
            if (_udp != null)
            {
                try { _udp.Close(); }
                catch (SocketException ex) { Console.WriteLine("[SOCKET: UDP Close] " + ex.SocketErrorCode); }
                _udp = null;
            }

            _serverEp = null;
        }
    }
}
