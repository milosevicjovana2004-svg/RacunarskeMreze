using System;
using Hotel.Domain.Models.Enums;

namespace Hotel.Domain.Models
{
    [Serializable]
    public class Osoblje
    {
        public int Id { get; set; } = 0;
        public string Ime { get; set; } = "";
        public string Prezime { get; set; } = "";
        public Pol Pol { get; set; }
        public FunkcijaOsoblja Funkcija { get; set; }

        public override string ToString()
        {
            return $"#{Id} {Ime} {Prezime} ({Funkcija})";
        }
    }
}
