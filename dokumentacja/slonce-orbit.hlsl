// Słońce Velivo Orbit: powierzchnia gwiazdy. Kompilacja: ps_2_0 -> velivo-orbit/kule/slonce.ps. Płomienie wokół: slonce-korona-orbit.hlsl
sampler2D Tlo : register(s0);       // powierzchnia dookoła kuli: plamy, dwie siatki żyłek; w pionie wprost wysokość
float4 U : register(c0);            // obrót, ćwierć średnicy w punktach (gładki brzeg)
float4 A : register(c1);            // przesunięcia czterech próbek żyłek w poziomie
float4 B : register(c2);            // i w pionie
float4 W : register(c3);            // udział pierwszej i drugiej fali żyłek; jasność środka i przyrost ku brzegowi
float4 J : register(c4);            // rozjaśnienie: barwa dodana do wszystkiego i ile zostaje własnej barwy
float4 main(float2 uv : TEXCOORD) : COLOR
{
  float2 p = uv * 2 - 1;
  float r2 = dot(p, p);
  float s = p.x * rsqrt(1.0001 - p.y * p.y), a = abs(s);
  float k = 0.25 - sqrt(saturate(1 - a)) * (0.24999 + a * (-0.033759 + a * (0.011819 - 0.0029809 * a)));
  k = s < 0 ? -k : k;
  float4 x = frac(k + A) * 0.96875 + 0.015625, y = uv.y + B;
  float pl = tex2D(Tlo, float2(frac(k + U.x) * 0.96875 + 0.015625, uv.y)).r;
  float z = tex2D(Tlo, float2(x.x, y.x)).g * tex2D(Tlo, float2(x.y, y.y)).b * W.x + tex2D(Tlo, float2(x.z, y.z)).g * tex2D(Tlo, float2(x.w, y.w)).b * W.y;
  float h = (pl * pl * pl * 0.62 + z * (0.42 + pl)) * (W.z + W.w * r2) + r2 * r2 * r2 * 0.62 + 0.02;
  float e = 1 - r2;
  h += 0.9 * exp2(-2500 * e * e);
  float3 o = saturate(h * float3(2.1, 1.426, 1.215) - float3(0, 0.294, 0.918)) * J.w + J.rgb;
  float al = saturate(e * U.y + 0.5);
  return float4(saturate(o) * al, al);
}
