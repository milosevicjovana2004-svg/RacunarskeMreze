using System;
using Hotel.Domain.Models.Enums;

namespace Hotel.Domain.Models
{
    [Serializable]
    public class Gost
    {
        public string Ime { get; set; } = "";
        public string Prezime { get; set; } = "";
        public Pol Pol { get; set; }
        public DateTime DatumRodjenja { get; set; } = DateTime.MinValue;
        public string BrojPasosa { get; set; } = "";

        public override string ToString()
        {
            return $"{Ime} {Prezime} ({Pol}), Pasos: {BrojPasosa}";
        }
    }
}
