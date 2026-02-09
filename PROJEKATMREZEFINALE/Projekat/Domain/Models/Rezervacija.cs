using System;
using System.Collections.Generic;
using Hotel.Domain.Models.Enums;

namespace Hotel.Domain.Models
{
    [Serializable]
    public class Rezervacija
    {
        public string RezervacijaId { get; set; } = ""; // npr. GUID string
        public int BrojApartmana { get; set; } = 0;

        public KlasaApartmana Trazenaklasa { get; set; }
        public int BrojGostiju { get; set; } = 0;

        public int BrojNoci { get; set; } = 0;
        public int PreostaloNoci { get; set; } = 0;

        public List<Gost> ListaGostiju { get; set; } = new List<Gost>();

        public bool Aktivna { get; set; } = false;

        public override string ToString()
        {
            return $"Rez[{RezervacijaId}] apt {BrojApartmana}, gosti {BrojGostiju}, noci {BrojNoci}/{PreostaloNoci}, aktivna={Aktivna}";
        }
    }
}
