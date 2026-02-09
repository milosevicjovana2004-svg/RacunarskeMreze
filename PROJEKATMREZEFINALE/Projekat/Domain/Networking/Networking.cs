using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Formatters.Binary;
using System.Text;

namespace Hotel.Domain.Networking
{
   
    public static class NetConfig
    {
        public const int UdpGuestPort = 50032;  
        public const int TcpStaffPort = 50005;   

        
        public const int BufferSize = 8192;

        public const int SelectTimeoutUs = 200_000; 
        public const int PollTimeoutUs = 200_000;   
    }

    
    public enum MessageType
    {
        None = 0,

        
        Guest_RequestFreeApartments = 10,
        Server_FreeApartmentsList = 11,
        Guest_RequestReservation = 12,
        Server_ReservationApproved = 13,
        Server_ReservationRejected = 14,

        
        Guest_SendGuestList = 20,
        Server_GuestListAccepted = 21,

        
        Guest_Order = 30,
        Guest_Alarm = 31,

        
        Server_TaskAssigned = 40,
        Staff_TaskDone = 41,

        
        Server_BillingInfo = 50,
        Guest_PayByCard = 51,
        Server_CheckoutDone = 52,

        Guest_Checkout = 60,
        Server_Bill = 61,


        Ping = 90,
        Pong = 91,
        Error = 99
    }

 
    [Serializable]
    public class Envelope
    {
        public MessageType Type { get; set; } = MessageType.None;

  
        public string Text { get; set; } = "";

    
        public byte[] Payload { get; set; } = Array.Empty<byte>();

   
        public string ReservationId { get; set; } = "";
        public int ApartmentNumber { get; set; } = 0;

        public override string ToString()
        {
            return $"Envelope[{Type}] TextLen={Text?.Length ?? 0}, PayloadLen={Payload?.Length ?? 0}, ResId={ReservationId}, Apt={ApartmentNumber}";
        }
    }

  
    public static class NetSerializer
    {
     

        public static byte[] SerializeObject<T>(T obj)
        {
            try
            {
                if (obj == null)
                {
                    return Array.Empty<byte>();
                }


                var bf = new BinaryFormatter();
                using (var ms = new MemoryStream())
                {
                    bf.Serialize(ms, obj);
                    return ms.ToArray();
                }

            }
            catch
            {
                return Array.Empty<byte>();
            }
        }

      
        public static T DeserializeObject<T>(byte[] data) where T : new()
        {
            try
            {
                if (data == null || data.Length == 0)
                {
                    return new T();
                }


                var bf = new BinaryFormatter();
                using (var ms = new MemoryStream(data))
                {
                    object o = bf.Deserialize(ms);
                    if (o is T typed)
                    {
                        return typed;
                    }
                }


                return new T();
            }
            catch
            {
                return new T();
            }
        }

        
        public static byte[] ToBytes(string s)
        {
            try
            {
                if (s == null) return Array.Empty<byte>();
                return Encoding.UTF8.GetBytes(s);
            }
            catch
            {
                return Array.Empty<byte>();
            }
        }

        public static string FromBytes(byte[] data)
        {
            try
            {
                if (data == null || data.Length == 0) return "";
                return Encoding.UTF8.GetString(data);
            }
            catch
            {
                return "";
            }
        }
    }


    public static class Safe
    {
        public static int ToInt(string s, int def = 0)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(s)) return def;
                int x;
                if (int.TryParse(s.Trim(), out x)) return x;
                return def;
            }
            catch
            {
                return def;
            }
        }

        public static decimal ToDecimal(string s, decimal def = 0m)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(s)) return def;
                decimal x;
                if (decimal.TryParse(s.Trim(), out x)) return x;
                return def;
            }
            catch
            {
                return def;
            }
        }

        public static DateTime ToDateTime(string s, DateTime def)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(s)) return def;
                DateTime dt;
                if (DateTime.TryParse(s.Trim(), out dt)) return dt;
                return def;
            }
            catch
            {
                return def;
            }
        }

        public static string ReadLineNonNull()
        {
            try
            {
                return Console.ReadLine() ?? "";
            }
            catch
            {
                return "";
            }
        }

        public static List<T> EmptyList<T>()
        {
            try
            {
                return new List<T>();
            }
            catch
            {
               
                return new List<T>();
            }
        }

        public static double ToDouble(string s, double def)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(s)) return def;
                string t = s.Trim().Replace(',', '.');

                double v;
                if (double.TryParse(t, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out v))
                    return v;
                if (double.TryParse(s.Trim(), out v))
                    return v;

                return def;
            }
            catch
            {
                return def;
            }
        }

    }
}
