// Kula centralna Velivo Orbit: powierzchnia obraca się wokół pionowej osi jak planeta, światło stoi w miejscu. Kompilacja: ps_2_0 -> velivo-orbit/kule/kula.ps
sampler2D Swiatlo : register(s0);   // barwa światła dla każdego kierunku powierzchni
sampler2D Barwa : register(s1);     // powierzchnia dookoła kuli; w pionie wprost wysokość
sampler2D Relief : register(s2);    // nachylenie w prawo i w dół; trzecia: do połowy cień zagłębień, dalej własne świecenie
float4 U : register(c0);            // obrót 0-1, ćwierć średnicy w punktach (gładki brzeg)
float4 O : register(c1);            // obrót samego światła: cos, sin, -sin, cos
float4 J : register(c2);            // rozjaśnienie: barwa dodana do wszystkiego i ile zostaje własnej barwy
float4 S : register(c3);            // środek kuli i przyrost ku brzegowi
float4 main(float2 uv : TEXCOORD) : COLOR
{
  float2 p = uv * 2 - 1;
  float r2 = dot(p, p);
  float z = sqrt(saturate(1 - r2));
  float ci = rsqrt(1.0001 - p.y * p.y);
  float s = p.x * ci, zc = z * ci, a = abs(s);
  float k = 0.25 - sqrt(saturate(1 - a)) * (0.24999 + a * (-0.033759 + a * (0.011819 - 0.0029809 * a)));
  float2 t = float2(frac((s < 0 ? -k : k) + 0.5 - U.x) * 0.96875 + 0.015625, uv.y);
  float4 b = tex2D(Barwa, t), q = tex2D(Relief, t);
  float2 g = q.xy * 3 - 1.50588;
  float3 n = float3(p, z);
  n.xz += float2(-zc, s) * g.x + p.y * g.y * float2(s, zc);
  n.y -= g.y / ci;
  n = normalize(n) * 0.498;
  float2 m = float2(dot(n.xy, O.xy), dot(n.xy, O.zw)) + 0.5;
  float c2 = q.z * 2;
  float3 o = b.rgb * (tex2D(Swiatlo, m).rgb * saturate(c2) + saturate(c2 - 1)) * (S.x + S.y * r2 * r2);
  o = o * J.w + J.rgb;
  float al = saturate((1 - r2) * U.y + 0.5);
  return float4(saturate(o) * al, al);
}
