using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

using Hotel.Domain.Models;
using Hotel.Domain.Models.Enums;
using Hotel.Domain.Networking;

namespace Hotel
{
    internal static class Hotel
    {
        // UDP
        private static Socket _udp;
        private static IPEndPoint _udpBindEp;

        // TCP
        private static Socket _tcpListen;
        private static readonly List<Socket> _staffClients = new List<Socket>();

        // Guests: ReservationId -> endpoint
        private static readonly Dictionary<string, EndPoint> _guestEndpointsByReservationId = new Dictionary<string, EndPoint>();

        // Data
        private static readonly List<Apartman> _apartmani = new List<Apartman>();
        private static readonly Dictionary<string, Rezervacija> _rezervacije = new Dictionary<string, Rezervacija>();

        // Billing
        private class OrderLine
        {
            public string Name;
            public int Qty;
            public double UnitPrice;
        }

        private static readonly Dictionary<string, List<OrderLine>> _ordersByReservationId = new Dictionary<string, List<OrderLine>>();
        private static readonly Dictionary<string, DateTime> _checkInByReservationId = new Dictionary<string, DateTime>();

        public static void Main(string[] args)
        {
            try
            {
                Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine("[MAIN] " + ex.Message);
            }
        }

        private static void Run()
        {
            Console.WriteLine("============================== HOTEL SERVER ==============================");

            InitDemoApartments();

            bool okUdp = InitUdp();
            bool okTcp = InitTcp();

            if (!okUdp) Console.WriteLine("UDP nije inicijalizovan.");
            if (!okTcp) Console.WriteLine("TCP nije inicijalizovan.");

            if (!okUdp && !okTcp)
            {
                Console.WriteLine("Nema soketa za rad. Kraj.");
                return;
            }

            Console.WriteLine("UDP port: " + NetConfig.UdpGuestPort);
            Console.WriteLine("TCP port: " + NetConfig.TcpStaffPort);
            Console.WriteLine("Komanda: Q (gasi server)");
            Console.WriteLine();

            bool running = true;
            while (running)
            {
                HandleUdpOnce();
                HandleTcpSelectOnce();

                if (Console.KeyAvailable)
                {
                    ConsoleKeyInfo key = Console.ReadKey(true);
                    if (key.Key == ConsoleKey.Q)
                        running = false;
                }
            }

            ShutdownAll();
            Console.WriteLine("Server ugasen.");
        }

        private static void InitDemoApartments()
        {
            try
            {
                _apartmani.Clear();

                _apartmani.Add(new Apartman { Broj = 101, Sprat = 1, Klasa = KlasaApartmana.Klasa1, MaxGostiju = 2, TrenutnoGostiju = 0, Stanje = StanjeApartmana.Prazan, Alarm = StanjeAlarma.Normalno });
                _apartmani.Add(new Apartman { Broj = 102, Sprat = 1, Klasa = KlasaApartmana.Klasa1, MaxGostiju = 3, TrenutnoGostiju = 0, Stanje = StanjeApartmana.Prazan, Alarm = StanjeAlarma.Normalno });
                _apartmani.Add(new Apartman { Broj = 201, Sprat = 2, Klasa = KlasaApartmana.Klasa2, MaxGostiju = 3, TrenutnoGostiju = 0, Stanje = StanjeApartmana.Prazan, Alarm = StanjeAlarma.Normalno });
                _apartmani.Add(new Apartman { Broj = 202, Sprat = 2, Klasa = KlasaApartmana.Klasa2, MaxGostiju = 4, TrenutnoGostiju = 0, Stanje = StanjeApartmana.Prazan, Alarm = StanjeAlarma.Normalno });
                _apartmani.Add(new Apartman { Broj = 301, Sprat = 3, Klasa = KlasaApartmana.Klasa3, MaxGostiju = 4, TrenutnoGostiju = 0, Stanje = StanjeApartmana.Prazan, Alarm = StanjeAlarma.Normalno });

                Console.WriteLine("Ucitano apartmana: " + _apartmani.Count);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[InitDemoApartments] " + ex.Message);
            }
        }

        private static bool InitUdp()
        {
            try
            {
                if (_udp != null) _udp.Close();
                _udp = null;

                _udp = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                _udp.Blocking = false;

                _udpBindEp = new IPEndPoint(IPAddress.Any, NetConfig.UdpGuestPort);
                _udp.Bind(_udpBindEp);

                return true;
            }
            catch (SocketException ex)
            {
                Console.WriteLine("[SOCKET: InitUdp] " + ex.SocketErrorCode);
                if (_udp != null) _udp.Close();
                _udp = null;
                return false;
            }
        }

        private static bool InitTcp()
        {
            try
            {
                if (_tcpListen != null) _tcpListen.Close();
                _tcpListen = null;

                _tcpListen = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                _tcpListen.Blocking = false;

                _tcpListen.Bind(new IPEndPoint(IPAddress.Any, NetConfig.TcpStaffPort));
                _tcpListen.Listen(15);

                return true;
            }
            catch (SocketException ex)
            {
                Console.WriteLine("[SOCKET: InitTcp] " + ex.SocketErrorCode);
                if (_tcpListen != null) _tcpListen.Close();
                _tcpListen = null;
                return false;
            }
        }

        private static void HandleUdpOnce()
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

            EndPoint remote = new IPEndPoint(IPAddress.Any, 0);
            byte[] buf = new byte[NetConfig.BufferSize];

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

            if (r <= 0) return;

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

            Console.WriteLine("[UDP] " + remote.ToString() + " -> " + env.Type + " | " + (env.Text ?? ""));

            HandleGuestEnvelope(env, remote);
        }

        private static void HandleGuestEnvelope(Envelope env, EndPoint guestEp)
        {
            if (env == null) env = new Envelope();
            if (guestEp == null) return;

            if (env.Type == MessageType.Guest_RequestFreeApartments)
            {
                string list = BuildFreeApartmentsListText();
                TrySendUdp(new Envelope { Type = MessageType.Server_FreeApartmentsList, Text = list }, guestEp);
                return;
            }

            if (env.Type == MessageType.Guest_RequestReservation)
            {
                int k = 0;
                int brGostiju = 0;

                try
                {
                    string t = env.Text ?? "";
                    string[] parts = t.Split('|');
                    if (parts.Length >= 3)
                    {
                        k = Safe.ToInt(parts[1], 0);
                        brGostiju = Safe.ToInt(parts[2], 0);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[RES PARSE] " + ex.Message);
                    k = 0;
                    brGostiju = 0;
                }

                KlasaApartmana kl = (KlasaApartmana)k;

                Apartman chosen = FindFreeApartment(kl, brGostiju);
                if (chosen.Broj == 0)
                {
                    TrySendUdp(new Envelope
                    {
                        Type = MessageType.Server_ReservationRejected,
                        Text = "REJECT|Nema slobodnih apartmana za trazenu klasu i broj gostiju."
                    }, guestEp);
                    return;
                }

                string resId = "";
                try
                {
                    resId = Guid.NewGuid().ToString("N");
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[RESID] " + ex.Message);
                    resId = "" + DateTime.Now.Ticks;
                }

                Rezervacija rez = new Rezervacija();
                rez.RezervacijaId = resId;
                rez.BrojApartmana = chosen.Broj;
                rez.Trazenaklasa = kl;
                rez.BrojGostiju = brGostiju;
                rez.Aktivna = true;

                try
                {
                    _rezervacije[resId] = rez;
                    _guestEndpointsByReservationId[resId] = guestEp;
                    _checkInByReservationId[resId] = DateTime.Now;
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[RES STORE] " + ex.Message);
                }

                try
                {
                    chosen.Stanje = StanjeApartmana.Zauzet;
                    chosen.TrenutnoGostiju = brGostiju;
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[APT UPDATE] " + ex.Message);
                }

                TrySendUdp(new Envelope
                {
                    Type = MessageType.Server_ReservationApproved,
                    ReservationId = resId,
                    ApartmentNumber = chosen.Broj,
                    Text = "APPROVED|" + resId + "|" + chosen.Broj
                }, guestEp);

                BroadcastTaskToStaff("ZADATAK|REZERVACIJA|" + chosen.Broj + "|Pripremiti apartman / minibar po potrebi.");
                return;
            }

            if (env.Type == MessageType.Guest_Alarm)
            {
                int apt = 0;
                try { apt = env.ApartmentNumber; } catch { apt = 0; }

                TrySetApartmentAlarm(apt, true);

                string opis = env.Text ?? "";
                BroadcastTaskToStaff("ZADATAK|ALARM|" + apt + "|" + opis);

                TrySendUdp(new Envelope
                {
                    Type = MessageType.Pong,
                    Text = "ALARM_RECEIVED|" + apt
                }, guestEp);
                return;
            }

            if (env.Type == MessageType.Guest_Order)
            {
                int apt = 0;
                try { apt = env.ApartmentNumber; } catch { apt = 0; }

                string resId = env.ReservationId ?? "";
                string info = env.Text ?? "";

                StoreOrder(resId, info);

                BroadcastTaskToStaff("ZADATAK|NARUDZBINA|" + apt + "|" + info);

                TrySendUdp(new Envelope
                {
                    Type = MessageType.Pong,
                    Text = "ORDER_RECEIVED|" + apt
                }, guestEp);
                return;
            }

            if (env.Type == MessageType.Guest_Checkout)
            {
                HandleCheckout(env, guestEp);
                return;
            }

            TrySendUdp(new Envelope
            {
                Type = MessageType.Error,
                Text = "NEPODRZAN_TIP|" + env.Type
            }, guestEp);
        }

        private static void HandleCheckout(Envelope env, EndPoint guestEp)
        {
            string resId = env.ReservationId ?? "";
            if (string.IsNullOrWhiteSpace(resId))
            {
                TrySendUdp(new Envelope { Type = MessageType.Error, Text = "CHECKOUT|Nedostaje ReservationId" }, guestEp);
                return;
            }

            Rezervacija rez = new Rezervacija();
            bool found = false;

            try
            {
                if (_rezervacije.ContainsKey(resId))
                {
                    rez = _rezervacije[resId];
                    found = true;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[CHECKOUT FIND] " + ex.Message);
                found = false;
            }

            if (!found || rez == null || rez.BrojApartmana == 0)
            {
                TrySendUdp(new Envelope { Type = MessageType.Error, Text = "CHECKOUT|Nepostojeca rezervacija" }, guestEp);
                return;
            }

            string bill = BuildBillText(resId, rez);
            try
            {
                rez.Aktivna = false;
                _rezervacije[resId] = rez;
            }
            catch (Exception ex)
            {
                Console.WriteLine("[CHECKOUT REZ UPDATE] " + ex.Message);
            }
            try
            {
                for (int i = 0; i < _apartmani.Count; i++)
                {
                    Apartman a = _apartmani[i];
                    if (a != null && a.Broj == rez.BrojApartmana)
                    {
                        a.Stanje = StanjeApartmana.Prazan;
                        a.TrenutnoGostiju = 0;
                        a.Alarm = StanjeAlarma.Normalno;
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[CHECKOUT FREE APT] " + ex.Message);
            }

            try
            {
                if (_guestEndpointsByReservationId.ContainsKey(resId))
                    _guestEndpointsByReservationId.Remove(resId);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[CHECKOUT EP REMOVE] " + ex.Message);
            }

            TrySendUdp(new Envelope
            {
                Type = MessageType.Server_Bill,
                ReservationId = resId,
                ApartmentNumber = rez.BrojApartmana,
                Text = bill
            }, guestEp);

            BroadcastTaskToStaff("ZADATAK|ODJAVA|" + rez.BrojApartmana + "|Gost odjavljen. Proveriti apartman.");
        }

        private static bool TrySendUdp(Envelope env, EndPoint ep)
        {
            if (_udp == null) return false;
            if (ep == null) return false;
            if (env == null) env = new Envelope();

            byte[] data = NetSerializer.SerializeObject(env);
            if (data == null) data = new byte[0];

            int sent = 0;
            try
            {
                sent = _udp.SendTo(data, ep);
            }
            catch (SocketException ex)
            {
                Console.WriteLine("[SOCKET: UDP SendTo] " + ex.SocketErrorCode);
                sent = 0;
            }

            return sent > 0;
        }

        private static void HandleTcpSelectOnce()
        {
            if (_tcpListen == null) return;

            List<Socket> readList = new List<Socket>();
            readList.Add(_tcpListen);

            for (int i = 0; i < _staffClients.Count; i++)
            {
                Socket s = _staffClients[i];
                if (s != null) readList.Add(s);
            }

            try
            {
                Socket.Select(readList, null, null, NetConfig.SelectTimeoutUs);
            }
            catch (SocketException ex)
            {
                Console.WriteLine("[SOCKET: TCP Select] " + ex.SocketErrorCode);
                return;
            }

            for (int i = 0; i < readList.Count; i++)
            {
                Socket s = readList[i];
                if (s == null) continue;

                if (s == _tcpListen)
                {
                    AcceptStaffClient();
                    continue;
                }

                int avail = 0;
                try
                {
                    avail = s.Available;
                }
                catch (SocketException ex)
                {
                    Console.WriteLine("[SOCKET: Staff Available] " + ex.SocketErrorCode);
                    RemoveStaffSocket(s);
                    continue;
                }

                if (avail < 4)
                {
                    if (IsSocketDead(s)) RemoveStaffSocket(s);
                    continue;
                }

                Envelope env = TryReceiveTcpEnvelope(s);
                bool empty = (env.Type == MessageType.None)
                             && (string.IsNullOrEmpty(env.Text))
                             && (env.Payload == null || env.Payload.Length == 0);

                if (empty)
                {
                    if (IsSocketDead(s)) RemoveStaffSocket(s);
                    continue;
                }

                Console.WriteLine("[TCP] STAFF -> " + env.Type + " | " + (env.Text ?? ""));
                HandleStaffEnvelope(s, env);
            }
        }

        private static void AcceptStaffClient()
        {
            Socket client = null;
            try
            {
                client = _tcpListen.Accept();
            }
            catch (SocketException ex)
            {
                Console.WriteLine("[SOCKET: AcceptStaff] " + ex.SocketErrorCode);
                client = null;
            }

            if (client == null) return;

            try
            {
                client.Blocking = true;
            }
            catch (SocketException ex)
            {
                Console.WriteLine("[SOCKET: Staff Blocking] " + ex.SocketErrorCode);
            }

            _staffClients.Add(client);

            string who = (client.RemoteEndPoint != null) ? client.RemoteEndPoint.ToString() : "";
            Console.WriteLine("[TCP] Staff connected: " + who);
        }

        private static void HandleStaffEnvelope(Socket staffSocket, Envelope env)
        {
            if (env == null) env = new Envelope();

            if (env.Type == MessageType.Ping)
            {
                TrySendTcpEnvelope(staffSocket, new Envelope { Type = MessageType.Pong, Text = "WELCOME" });
                return;
            }

            if (env.Type == MessageType.Staff_TaskDone)
            {
                string t = env.Text ?? "";
                Console.WriteLine("[TASK DONE] " + t);

                int apt = ExtractApartmentFromTaskText(t);
                if (apt != 0) TrySetApartmentAlarm(apt, false);
                return;
            }

            TrySendTcpEnvelope(staffSocket, new Envelope { Type = MessageType.Error, Text = "NEPODRZANO|" + env.Type });
        }

        private static void BroadcastTaskToStaff(string taskText)
        {
            if (string.IsNullOrWhiteSpace(taskText)) taskText = "ZADATAK|PRAZNO";

            Envelope env = new Envelope
            {
                Type = MessageType.Server_TaskAssigned,
                Text = taskText
            };

            for (int i = _staffClients.Count - 1; i >= 0; i--)
            {
                Socket s = _staffClients[i];
                if (s == null)
                {
                    _staffClients.RemoveAt(i);
                    continue;
                }

                bool ok = TrySendTcpEnvelope(s, env);
                if (!ok) RemoveStaffSocket(s);
            }
        }

        private static bool TrySendTcpEnvelope(Socket s, Envelope env)
        {
            if (s == null) return false;
            if (env == null) env = new Envelope();

            byte[] payload = NetSerializer.SerializeObject(env);
            if (payload == null) payload = new byte[0];

            int len = payload.Length;
            byte[] lenBytes = BitConverter.GetBytes(len);

            if (!SendAll(s, lenBytes)) return false;
            if (len > 0) return SendAll(s, payload);

            return true;
        }

        private static Envelope TryReceiveTcpEnvelope(Socket s)
        {
            if (s == null) return new Envelope();

            byte[] lenBuf = ReceiveExactly(s, 4);
            if (lenBuf == null || lenBuf.Length != 4) return new Envelope();

            int len = 0;
            try
            {
                len = BitConverter.ToInt32(lenBuf, 0);
            }
            catch
            {
                return new Envelope();
            }

            if (len <= 0 || len > 5_000_000) return new Envelope();

            byte[] payload = ReceiveExactly(s, len);
            if (payload == null || payload.Length != len) return new Envelope();

            Envelope env = NetSerializer.DeserializeObject<Envelope>(payload);
            if (env == null) env = new Envelope();
            return env;
        }

        private static bool SendAll(Socket s, byte[] data)
        {
            if (s == null) return false;
            if (data == null) return false;

            try
            {
                int total = 0;
                while (total < data.Length)
                {
                    int sent = s.Send(data, total, data.Length - total, SocketFlags.None);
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

        private static byte[] ReceiveExactly(Socket s, int n)
        {
            if (s == null) return new byte[0];
            if (n <= 0) return new byte[0];

            try
            {
                byte[] buf = new byte[n];
                int read = 0;

                while (read < n)
                {
                    int r = s.Receive(buf, read, n - read, SocketFlags.None);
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

        private static bool IsSocketDead(Socket s)
        {
            if (s == null) return true;

            try
            {
                bool read = s.Poll(0, SelectMode.SelectRead);
                int avail = s.Available;
                if (read && avail == 0) return true;
                return false;
            }
            catch (SocketException ex)
            {
                Console.WriteLine("[SOCKET: IsSocketDead] " + ex.SocketErrorCode);
                return true;
            }
        }

        private static void RemoveStaffSocket(Socket s)
        {
            if (s == null) return;

            string who = (s.RemoteEndPoint != null) ? s.RemoteEndPoint.ToString() : "";
            Console.WriteLine("[TCP] Removing staff socket: " + who);

            _staffClients.Remove(s);

            try { s.Shutdown(SocketShutdown.Both); }
            catch (SocketException ex) { Console.WriteLine("[SOCKET: Shutdown staff] " + ex.SocketErrorCode); }

            try { s.Close(); }
            catch (SocketException ex) { Console.WriteLine("[SOCKET: Close staff] " + ex.SocketErrorCode); }

            try { s.Dispose(); }
            catch (SocketException ex) { Console.WriteLine("[SOCKET: Dispose staff] " + ex.SocketErrorCode); }
        }

   
        private static string BuildFreeApartmentsListText()
        {
            try
            {
                List<string> parts = new List<string>();

                for (int i = 0; i < _apartmani.Count; i++)
                {
                    Apartman a = _apartmani[i];
                    if (a == null) continue;

                    if (a.Stanje != StanjeApartmana.Prazan) continue;

                    string item = a.Broj + "," + (int)a.Klasa + "," + a.MaxGostiju;
                    parts.Add(item);
                }

                if (parts.Count == 0) return "NEMA_SLOBODNIH";
                return string.Join("|", parts.ToArray());
            }
            catch (Exception ex)
            {
                Console.WriteLine("[BuildFreeApartmentsListText] " + ex.Message);
                return "NEMA_SLOBODNIH";
            }
        }

        private static Apartman FindFreeApartment(KlasaApartmana klasa, int brGostiju)
        {
            try
            {
                for (int i = 0; i < _apartmani.Count; i++)
                {
                    Apartman a = _apartmani[i];
                    if (a == null) continue;

                    bool ok = (a.Stanje == StanjeApartmana.Prazan)
                              && a.Klasa.Equals(klasa)
                              && (a.MaxGostiju >= brGostiju);

                    if (ok) return a;
                }

                return new Apartman();
            }
            catch (Exception ex)
            {
                Console.WriteLine("[FindFreeApartment] " + ex.Message);
                return new Apartman();
            }
        }

        private static void TrySetApartmentAlarm(int aptNumber, bool active)
        {
            if (aptNumber == 0) return;

            try
            {
                for (int i = 0; i < _apartmani.Count; i++)
                {
                    Apartman a = _apartmani[i];
                    if (a == null) continue;

                    if (a.Broj == aptNumber)
                    {
                        a.Alarm = active ? StanjeAlarma.Aktivirano : StanjeAlarma.Normalno;
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[TrySetApartmentAlarm] " + ex.Message);
            }
        }

        private static int ExtractApartmentFromTaskText(string taskText)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(taskText)) return 0;

                string[] p = taskText.Split('|');
                for (int i = 0; i < p.Length; i++)
                {
                    int x = Safe.ToInt(p[i], 0);
                    if (x >= 1 && x <= 10000)
                    {
                        if (i > 0)
                        {
                            string prev = p[i - 1];
                            if (prev == "ALARM" || prev == "NARUDZBINA" || prev == "REZERVACIJA" || prev == "ODJAVA")
                                return x;
                        }
                    }
                }
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("[ExtractApartmentFromTaskText] " + ex.Message);
                return 0;
            }
        }

        private static void StoreOrder(string reservationId, string orderText)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(reservationId)) return;

                string stavka = "N/A";
                int qty = 1;
                double price = 0.0;

                try
                {
                    string t = orderText ?? "";
                    string[] p = t.Split('|');
                    if (p.Length >= 5)
                    {
                        stavka = p[2];
                        qty = Safe.ToInt(p[3], 1);
                        price = Safe.ToDouble(p[4], 0.0);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[StoreOrder PARSE] " + ex.Message);
                }

                if (qty <= 0) qty = 1;
                if (price < 0) price = 0.0;
                if (stavka == null) stavka = "N/A";

                if (!_ordersByReservationId.ContainsKey(reservationId))
                    _ordersByReservationId[reservationId] = new List<OrderLine>();

                _ordersByReservationId[reservationId].Add(new OrderLine
                {
                    Name = stavka,
                    Qty = qty,
                    UnitPrice = price
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine("[StoreOrder] " + ex.Message);
            }
        }

        private static string BuildBillText(string resId, Rezervacija rez)
        {
            try
            {
                int nights = 1;

                try
                {
                    if (_checkInByReservationId.ContainsKey(resId))
                    {
                        DateTime inTime = _checkInByReservationId[resId];
                        int d = (DateTime.Now.Date - inTime.Date).Days;
                        if (d <= 0) d = 1;
                        nights = d;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[BILL nights] " + ex.Message);
                    nights = 1;
                }

                double basePerNight = 50.0;
                try
                {
                    if (rez.Trazenaklasa == KlasaApartmana.Klasa1) basePerNight = 50.0;
                    else if (rez.Trazenaklasa == KlasaApartmana.Klasa2) basePerNight = 80.0;
                    else basePerNight = 120.0;
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[BILL rate] " + ex.Message);
                    basePerNight = 50.0;
                }

                double baseTotal = basePerNight * nights;

                List<OrderLine> lines = null;
                try
                {
                    if (_ordersByReservationId.ContainsKey(resId))
                        lines = _ordersByReservationId[resId];
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[BILL orders get] " + ex.Message);
                    lines = null;
                }

                double ordersTotal = 0.0;
                if (lines != null)
                {
                    for (int i = 0; i < lines.Count; i++)
                    {
                        OrderLine l = lines[i];
                        if (l == null) continue;

                        ordersTotal += (l.Qty * l.UnitPrice);
                    }
                }

                double grand = baseTotal + ordersTotal;

                string txt =
                    "RACUN\n" +
                    "Rezervacija: " + resId + "\n" +
                    "Apartman: " + rez.BrojApartmana + "\n" +
                    "Klasa: " + rez.Trazenaklasa + "\n" +
                    "Nocenja: " + nights + "\n" +
                    "Smestaj (" + basePerNight + " x " + nights + "): " + baseTotal + "\n" +
                    "Narudzbine:\n";

                if (lines == null || lines.Count == 0)
                {
                    txt += " - (nema)\n";
                }
                else
                {
                    for (int i = 0; i < lines.Count; i++)
                    {
                        OrderLine l = lines[i];
                        if (l == null) continue;
                        txt += " - " + (l.Name ?? "") + " x" + l.Qty + " @ " + l.UnitPrice + "\n";
                    }
                }

                txt += "Ukupno narudzbine: " + ordersTotal + "\n";
                txt += "UKUPNO: " + grand + "\n";

                // cleanup
                if (_ordersByReservationId.ContainsKey(resId)) _ordersByReservationId.Remove(resId);
                if (_checkInByReservationId.ContainsKey(resId)) _checkInByReservationId.Remove(resId);

                return txt;
            }
            catch (Exception ex)
            {
                Console.WriteLine("[BuildBillText] " + ex.Message);
                return "";
            }
        }


        private static void ShutdownAll()
        {
            for (int i = _staffClients.Count - 1; i >= 0; i--)
            {
                Socket s = _staffClients[i];
                _staffClients.RemoveAt(i);

                if (s == null) continue;

                try { s.Shutdown(SocketShutdown.Both); }
                catch (SocketException ex) { Console.WriteLine("[SOCKET: staff shutdown] " + ex.SocketErrorCode); }

                try { s.Close(); }
                catch (SocketException ex) { Console.WriteLine("[SOCKET: staff close] " + ex.SocketErrorCode); }

                try { s.Dispose(); }
                catch (SocketException ex) { Console.WriteLine("[SOCKET: staff dispose] " + ex.SocketErrorCode); }
            }

            if (_tcpListen != null)
            {
                try { _tcpListen.Close(); }
                catch (SocketException ex) { Console.WriteLine("[SOCKET: listen close] " + ex.SocketErrorCode); }
                _tcpListen = null;
            }

            if (_udp != null)
            {
                try { _udp.Close(); }
                catch (SocketException ex) { Console.WriteLine("[SOCKET: udp close] " + ex.SocketErrorCode); }
                _udp = null;
            }
        }
    }
}
