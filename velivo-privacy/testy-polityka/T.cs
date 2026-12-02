using System; using System.Linq; using VelivoPrivacy;
static class T {
 static int bad=0; static void Is(bool c,string m){ Console.WriteLine((c?"OK   ":"BŁĄD ")+m); if(!c)bad++; }
 static int Main(){
  Is(Wfp.RozmiarFiltra==200,"FWPM_FILTER0 = 200 B ("+Wfp.RozmiarFiltra+")");
  Is(Wfp.RozmiarWarunku==40,"FWPM_FILTER_CONDITION0 = 40 B ("+Wfp.RozmiarWarunku+")");
  Is(Wfp.RozmiarPodwarstwy==72,"FWPM_SUBLAYER0 = 72 B ("+Wfp.RozmiarPodwarstwy+")");
  var k=new Konfiguracja{Wlaczona=true,Lan=true,Endpointy={"162.159.192.1:2408","[2606:4700::1]:2408"},Iptv={"203.0.113.5"},Aplikacje={@"C:\a\Velivo.exe",@"C:\b\VelivoTV.exe"}};
  var p=Polityka.Zbuduj(k,1234);
  var blok=p.Where(r=>r.Nazwa.StartsWith("blokada główna")).ToList();
  Is(blok.Count==2&&blok.Any(r=>r.V6)&&blok.Any(r=>!r.V6),"blokada główna v4 i v6");
  Is(blok.All(r=>r.Akcja==Akcja.Blokuj&&r.Adres==null&&r.Port==0&&r.Luid==0&&r.Aplikacja==null),"blokada główna bez warunków (blokuje wszystko)");
  Is(p.Where(r=>r.Akcja==Akcja.Zezwol).All(r=>r.Waga>Polityka.WBlok),"każde zezwolenie ma wyższą wagę niż blokada główna");
  Is(p.Where(r=>r.Nazwa.StartsWith("DNS")).All(r=>r.Akcja==Akcja.Blokuj&&r.Waga>Polityka.WIptv&&r.Waga>Polityka.WLan),"DNS zablokowany przed IPTV i siecią lokalną");
  Is(p.Where(r=>r.Nazwa.StartsWith("tunel")).All(r=>r.Waga>Polityka.WDns&&r.Luid==1234),"zezwolenie dla tunelu przed blokadą DNS (DNS w tunelu działa)");
  Is(p.Count(r=>r.Nazwa.StartsWith("DNS"))==8,"DNS: 4 porty x v4/v6");
  Is(p.Where(r=>r.Nazwa.StartsWith("IPTV")).Count()==2&&p.Where(r=>r.Nazwa.StartsWith("IPTV")).All(r=>r.Aplikacja!=null&&r.Prefiks==32&&!r.V6),"IPTV: tylko adres z listy i tylko wskazany program");
  Is(p.Where(r=>r.Nazwa.StartsWith("zestawienie")).All(r=>r.Protokol==17&&r.Port==2408&&r.Adres!=null),"zestawienie tunelu: tylko UDP do adresu i portu WARP");
  Is(p.Any(r=>r.Nazwa.StartsWith("zestawienie")&&r.V6),"endpoint IPv6 w warstwie v6");
  var bezT=Polityka.Zbuduj(k,0);
  Is(!bezT.Any(r=>r.Nazwa.StartsWith("tunel")),"brak interfejsu tunelu = brak zezwolenia (internet stoi)");
  var bezL=Polityka.Zbuduj(new Konfiguracja{Wlaczona=true,Lan=false},1);
  Is(!bezL.Any(r=>r.Nazwa.StartsWith("sieć lokalna")),"bez „Sieć domowa wprost” brak wyjątków sieci lokalnej");
  var s=Polityka.ZbudujStart(k);
  Is(s.All(r=>r.Aplikacja==null&&r.Luid==0)&&s.Any(r=>r.Nazwa.StartsWith("blokada")),"zestaw startowy: blokada, bez programów i interfejsów");
  Is(!s.Any(r=>r.Nazwa.StartsWith("tunel")||r.Nazwa.StartsWith("IPTV")),"zestaw startowy bez tunelu i IPTV");
  Console.WriteLine(bad==0?"WSZYSTKO OK":"BŁĘDÓW: "+bad); return bad;
 }}
