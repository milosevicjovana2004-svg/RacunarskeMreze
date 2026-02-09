using System;

namespace Hotel.Domain.Models
{
    [Serializable]
    public class Alarm
    {
        public string RezervacijaId { get; set; } = "";
        public int BrojApartmana { get; set; } = 0;

        public bool Aktiviran { get; set; } = false;
        public string Opis { get; set; } = "";

        public DateTime Vreme { get; set; } = DateTime.Now;

        public override string ToString()
        {
            return $"Alarm apt {BrojApartmana} aktiviran={Aktiviran} ({Opis})";
        }
    }
}
