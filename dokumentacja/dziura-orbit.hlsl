// Czarna dziura Velivo Orbit. Kompilacja: ps_2_0 -> velivo-orbit/dziura/dziura.ps. Obrazy: dziura-orbit.py
sampler2D Mapa : register(s0);
sampler2D Stale : register(s1);
sampler2D Wzor : register(s2);
sampler2D Barwy : register(s3);
float4 O : register(c0);            // obrót dwóch odmian gazu: cos, sin, cos, sin
float4 J : register(c1);            // jasność, gęstość, zewnętrzny brzeg dysku, odwrotność szerokości jego zaniku
float4 S : register(c2);            // siła pierścienia i poświaty
float4 main(float2 uv : TEXCOORD) : COLOR
{
  float4 m = tex2D(Mapa, uv), s = tex2D(Stale, uv);
  float2 p = m.xy * 2 - 1;
  float2 a = float2(p.x * O.x - p.y * O.y, p.x * O.y + p.y * O.x) * 0.5 + 0.5, b = float2(p.x * O.z - p.y * O.w, p.x * O.w + p.y * O.z) * 0.5 + 0.5;
  float n = tex2D(Wzor, a).r * 0.62 + tex2D(Wzor, b).g * 0.38;
  float r2 = dot(p, p) + 0.0001, ir = rsqrt(r2), r = r2 * ir * 7.3;
  float d = saturate((r - 2.25) * 2.22) * saturate((J.z - r) * J.w) * (0.3 + 1.45 * n * n) * (1 - 0.27 * p.x * ir);
  float k = saturate(d * J.y) * m.z;
  float3 o = tex2D(Barwy, float2(d * J.x * ir, 0.5)).rgb * k;
  float w = 1 - k, sw = 1 - s.x, h = s.z * S.y * w * sw;
  o += s.y * S.x * (1 - 0.6 * k) * float3(1, 0.86, 0.62) + h * float3(0.72, 0.36, 1);
  return float4(saturate(o), saturate(1 - w * sw + h * 0.6 + s.y * S.x));
}
