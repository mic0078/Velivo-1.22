// Żywa mgławica Velivo Orbit. Kompilacja: ps_2_0 -> velivo-orbit/mglawica/mglawica.ps. Obrazy: mglawica-orbit.py
sampler2D Mgla : register(s0);
sampler2D Gwiazdy : register(s1);
sampler2D Szum : register(s2);
float4 M : register(c0);            // która część mgławicy: skala x, y i przesunięcie x, y
float4 F : register(c1);            // falowanie gazu: cos, sin (razy siła) i proporcje boków
float4 A : register(c2);            // cztery warstwy gwiazd: skala x, y i przesunięcie x, y
float4 B : register(c3);
float4 C : register(c4);
float4 D : register(c5);
float4 W : register(c6);            // jasność warstw
float4 T : register(c7);            // migotanie: skala x, y i przesunięcie x, y
float4 K : register(c8);            // siła gwiazd; w jasnym wyglądzie mniejsza
float4 main(float2 uv : TEXCOORD) : COLOR
{
  float2 m = uv * M.xy + M.zw, n = tex2D(Szum, frac(m)).rg - 0.5;
  float3 o = tex2D(Mgla, m + float2(n.x * F.x + n.y * F.y, (n.y * F.x - n.x * F.y) * F.z)).rgb;
  float3 g = tex2D(Gwiazdy, frac(uv * A.xy + A.zw)).rgb * W.x + tex2D(Gwiazdy, frac(uv * B.xy + B.zw)).rgb * W.y + tex2D(Gwiazdy, frac(uv * C.xy + C.zw)).rgb * W.z + tex2D(Gwiazdy, frac(uv * D.xy + D.zw)).rgb * W.w;
  float t = tex2D(Szum, frac(uv * T.xy + T.zw)).b;
  return float4(saturate(o + g * K.rgb * (0.35 + 1.5 * t * t)), 1);
}
