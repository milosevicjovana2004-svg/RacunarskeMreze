using System;

namespace Hotel.Domain.Models
{
    [Serializable]
    public class Narudzbina
    {
        public string RezervacijaId { get; set; } = "";
        public int BrojApartmana { get; set; } = 0;

        public string Stavka { get; set; } = "";   
        public int Kolicina { get; set; } = 0;
        public decimal CenaUkupno { get; set; } = 0m;

        public DateTime Vreme { get; set; } = DateTime.Now;

        public override string ToString()
        {
            return $"Narudzbina: {Stavka} x{Kolicina} = {CenaUkupno}";
        }
    }
}
