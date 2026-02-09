using System;
using System.Collections.Generic;
using Hotel.Domain.Models.Enums;

namespace Hotel.Domain.Models
{
    [Serializable]
    public class Apartman
    {
        public int Broj { get; set; } = 0;
        public int Sprat { get; set; } = 0;

        public KlasaApartmana Klasa { get; set; }

        public int MaxGostiju { get; set; } = 0;
        public int TrenutnoGostiju { get; set; } = 0;

        public StanjeApartmana Stanje { get; set; } = StanjeApartmana.Prazan;
        public StanjeAlarma Alarm { get; set; } = StanjeAlarma.Normalno;

        public List<Gost> Gosti { get; set; } = new List<Gost>();

        public override string ToString()
        {
            return $"Apartman {Broj} (sprat {Sprat}), {Klasa}, max {MaxGostiju}, stanje {Stanje}, alarm {Alarm}";
        }
    }
}
