// Słońce Velivo Orbit: płomienie i poświata wokół gwiazdy, uciekają na zewnątrz. Kompilacja: ps_2_0 -> velivo-orbit/kule/korona.ps
sampler2D Plomienie : register(s0); // płytka bez szwu: języki ognia, kłęby
float4 S : register(c0);            // skala czterech próbek (malejąca skala = ruch na zewnątrz)
float4 A : register(c1);            // przesunięcia języków
float4 B : register(c2);            // przesunięcia kłębów
float4 W : register(c3);            // udziały czterech próbek
float4 C : register(c4);            // jak bardzo ścisnąć płomienie, gdy do krawędzi jest mało miejsca (1 = wcale)
float4 main(float2 uv : TEXCOORD) : COLOR
{
  float2 p = uv * 2.72 - 1.36;
  float r = length(p), e = saturate((r - 1) * C.x);
  p *= pow(r + 0.001, -0.35);
  float4 a = frac(p.xyxy * S.xxyy + A) * 0.96875 + 0.015625, b = frac(p.xyxy * S.zzww + B) * 0.96875 + 0.015625;
  float n = tex2D(Plomienie, a.xy).r * W.x + tex2D(Plomienie, a.zw).r * W.y + tex2D(Plomienie, b.xy).g * W.z + tex2D(Plomienie, b.zw).g * W.w;
  float3 g = exp2(e * float3(-4.9, -60.6, -5.2)) * float3(0.95, 0.7, 0.42);
  float h = saturate(n - 0.34 - e * 3.1) * g.x + g.y;
  float k = saturate(1.224 - e * 3.4);
  float3 o = saturate(h * float3(2.1, 1.426, 1.215) - float3(0, 0.294, 0.918));
  o.rg = max(o.rg, g.z * k * float2(1, 0.05));
  o *= saturate(k * 2.5) * saturate(r * 40 - 38);
  return float4(o, o.r);
}
