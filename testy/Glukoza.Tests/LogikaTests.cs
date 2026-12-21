using System;
using Xunit;
using VelivoGlukoza;

namespace Glukoza.Tests
{
    public class GodzinaTests
    {
        [Theory]
        [InlineData("23", 23, 0)] [InlineData("8", 8, 0)] [InlineData("0", 0, 0)] [InlineData("2330", 23, 30)] [InlineData("830", 8, 30)]
        [InlineData("23:30", 23, 30)] [InlineData("23.30", 23, 30)] [InlineData("23,30", 23, 30)] [InlineData(" 7:05 ", 7, 5)]
        public void Poprawne(string s, int h, int m) { Assert.True(Logika.Godzina(s, out var t)); Assert.Equal(new TimeSpan(h, m, 0), t); }

        [Theory]
        [InlineData("24")] [InlineData("25:00")] [InlineData("23:60")] [InlineData("")] [InlineData("abc")] [InlineData(null)] [InlineData("12345")]
        public void Bledne(string s) => Assert.False(Logika.Godzina(s, out _));

        [Fact]
        public void KilkaGodzin_PosortowaneBezPowtorzenIBledow() => Assert.Equal(new[] { new TimeSpan(8, 0, 0), new TimeSpan(20, 0, 0) }, Logika.Godziny("20:00, 8,abc,0800,,20"));
    }

    public class DniPrzypomnieniaTests
    {
        [Fact]
        public void DniTygodnia_PoniedzialekToPierwszy()
        {
            var pn = new DateTime(2026, 12, 14); Assert.Equal(DayOfWeek.Monday, pn.DayOfWeek);
            Assert.True(Logika.Dzis("1000000", null, 0, pn)); Assert.False(Logika.Dzis("1000000", null, 0, pn.AddDays(1)));
            Assert.True(Logika.Dzis("0000001", null, 0, pn.AddDays(6)));
        }
        [Fact]
        public void CoNDni_OdStartu()
        {
            Assert.True(Logika.Dzis("0000000", "2026-12-01", 14, new DateTime(2026, 12, 15)));
            Assert.False(Logika.Dzis("0000000", "2026-12-01", 14, new DateTime(2026, 12, 14)));
            Assert.False(Logika.Dzis("0000000", "2026-12-01", 14, new DateTime(2026, 11, 17)));   // przed startem
        }
    }

    public class StanDawkiTests
    {
        static readonly DateTime Occ = new DateTime(2026, 12, 14, 23, 15, 0);

        [Fact] public void Nowa_BezStanu_Ustawione() => Assert.Null(Logika.Stan(null, Occ));

        [Fact]
        public void Przyjeta_ZGodzina_TylkoTaDawka()
        {
            var z = Logika.Zrob(null, Occ, "p", new DateTime(2026, 12, 14, 23, 16, 0));
            var st = Logika.Stan(z, Occ); Assert.Equal("p", st[1]); Assert.Equal("23:16", st[2]);
            Assert.Null(Logika.Stan(z, Occ.AddHours(-12)));   // druga godzina tego dnia czeka osobno
            Assert.Null(Logika.Stan(z, Occ.AddDays(1)));       // jutro od nowa
        }

        [Fact]
        public void Pominieta_ZastepujePoprzedniStan()
        {
            var t = new DateTime(2026, 12, 14, 23, 20, 0);
            var z = Logika.Zrob(Logika.Zrob(null, Occ, "p", t), Occ, "s", t);
            Assert.Equal("s", Logika.Stan(z, Occ)[1]); Assert.DoesNotContain(";", z);
        }

        [Fact]
        public void StareStanyUsuwane_PoTrzechDniach()
        {
            var z = Logika.Zrob(null, Occ.AddDays(-5), "p", Occ.AddDays(-5));
            z = Logika.Zrob(z, Occ, "u", Occ);
            Assert.Null(Logika.Stan(z, Occ.AddDays(-5))); Assert.Equal("u", Logika.Stan(z, Occ)[1]);
        }

        [Fact] public void DawnyZapis_SamaData_CalyDzien() => Assert.NotNull(Logika.Stan("2026-12-14", Occ));
    }

    public class InsulinaTests
    {
        [Fact]
        public void KazdaInsulinaZListy_PoczatekCaloscKoniecZero_Malejaco()
        {
            foreach (var (n, (td, tp)) in Logika.DzialanieDomyslne)
            {
                Assert.Equal(1, Logika.Pozostalo(0, td, tp), 6); Assert.Equal(0, Logika.Pozostalo(td, td, tp), 6); Assert.Equal(0, Logika.Pozostalo(td + 5, td, tp), 6);
                double pop = 1;
                for (double h = 0.25; h < td; h += 0.25) { var r = Logika.Pozostalo(h, td, tp); Assert.InRange(r, 0, 1); Assert.True(r <= pop + 1e-9, $"{n}: rośnie po {h} h"); pop = r; }
            }
        }

        [Theory]   // szybka (NovoRapid 4 h, szczyt 1,25 h) – po godzinie działa jeszcze większość, po 3 h niewiele
        [InlineData(1, 0.70, 0.90)] [InlineData(2, 0.30, 0.60)] [InlineData(3, 0.03, 0.25)]
        public void NovoRapid_Orientacyjnie(double h, double min, double max) => Assert.InRange(Logika.Pozostalo(h, 4, 1.25), min, max);

        [Fact]
        public void BazowaBezSzczytu_Rownomiernie()
        {
            Assert.Equal(0.5, Logika.Pozostalo(12, 24, 0), 6); Assert.Equal(0.75, Logika.Pozostalo(6, 24, 0), 6);
        }

        [Fact]
        public void NieznanaInsulina_WgRodzaju()
        {
            Assert.Equal((24.0, 0.0), Logika.Domyslne("XYZ", "dluga")); Assert.Equal((4.0, 1.25), Logika.Domyslne("XYZ", "szybka"));
            Assert.Equal((18.0, 0.0), Logika.Domyslne("levemir", "dluga"));   // wielkość liter bez znaczenia
        }
    }

    public class SensorTests
    {
        static readonly DateTime Start = new DateTime(2026, 12, 3, 19, 13, 42);   // sensor właściciela (Libre 2 Plus)

        [Fact]
        public void LibrePlus15Dni_JakTelefon()
        {
            var teraz = new DateTime(2026, 12, 14, 23, 16, 0);
            Assert.Equal(new DateTime(2026, 12, 18, 19, 13, 42), Logika.SensorKoniec(Start, 15));
            var zost = Logika.SensorKoniec(Start, 15) - teraz; Assert.Equal(3, zost.Days); Assert.Equal(19, zost.Hours);
            Assert.Equal(12, Logika.SensorDzien(Start, 15, teraz));
        }
        [Fact]
        public void DzienPracy_W_Zakresie()
        {
            Assert.Equal(1, Logika.SensorDzien(Start, 14, Start.AddMinutes(5)));
            Assert.Equal(14, Logika.SensorDzien(Start, 14, Start.AddDays(20)));
        }
        [Fact] public void TypSensora() { Assert.Equal(15, Logika.SensorDniDlaTypu(3)); Assert.Equal(0, Logika.SensorDniDlaTypu(null)); Assert.Equal(0, Logika.SensorDniDlaTypu(1)); }
    }

    public class ZakresTests
    {
        static double Mg(double mmol) => mmol * 18.018;
        [Theory]
        [InlineData(2.9, 0)] [InlineData(3.0, 1)] [InlineData(3.8, 1)] [InlineData(3.9, 2)] [InlineData(10.0, 2)] [InlineData(10.1, 3)] [InlineData(13.9, 3)] [InlineData(14.0, 4)]
        public void Granice(double mmol, int strefa) => Assert.Equal(strefa, Logika.Strefa(Mg(mmol)));

        [Fact]
        public void OdczytNieaktualnyPo15Minutach()
        {
            var c = new DateTime(2026, 12, 14, 22, 0, 0);
            Assert.False(Logika.Stary(c, c.AddMinutes(15))); Assert.True(Logika.Stary(c, c.AddMinutes(16))); Assert.False(Logika.Stary(null, c));
        }
    }
}

namespace Glukoza.Tests
{
    public class SensorEtapTests
    {
        static readonly DateTime Start = new DateTime(2026, 12, 3, 19, 13, 0);   // koniec (15 dni): 18.12 19:13
        [Theory]
        [InlineData(2026, 12, 15, 23, 59, 0)]  // 3 dni przed dniem końca
        [InlineData(2026, 12, 16, 0, 1, 1)]    // 2 dni przed (dniem kalendarza, nie 48 h)
        [InlineData(2026, 12, 16, 12, 0, 1)]
        [InlineData(2026, 12, 17, 8, 0, 2)]    // dzień przed
        [InlineData(2026, 12, 18, 0, 5, 3)]    // dzień końca
        [InlineData(2026, 12, 17, 23, 0, 2)]   // późny wieczór dzień przed (20 h do końca)
        [InlineData(2026, 12, 18, 19, 14, 4)]  // po końcu
        public void Etapy(int r, int m, int d, int h, int min, int etap) => Assert.Equal(etap, VelivoGlukoza.Logika.SensorEtap(Start, 15, new DateTime(r, m, d, h, min, 0)));
    }
}
