// Skok przez tunel Velivo Orbit: siatka, świetlne smugi i punkty pędzą ku patrzącemu. Kompilacja: ps_2_0 -> velivo-orbit/tunel/tunel.ps
sampler2D Rdzen : register(s0);    // fioletowe wnętrze na końcu tunelu, środek obrazu = koniec tunelu
sampler2D Smugi : register(s1);    // w poziomie kąt dookoła, w pionie głębia
sampler2D Siatka : register(s2);
float4 S : register(c0);           // środek tunelu (część ekranu), proporcje ekranu, moc
float4 W : register(c1);           // wygięcie tunelu x, y; skręt siatki; -
float4 D : register(c2);           // przesunięcie w głębi: siatka, trzy warstwy smug
float4 main(float2 uv : TEXCOORD) : COLOR
{
  float2 p = (uv - S.xy) * float2(S.z, 1);
  float w = saturate(1 - dot(p, p) * 0.75);
  p -= W.xy * (w * w);
  float r2 = dot(p, p) + 0.00002, ir = rsqrt(r2), r = r2 * ir, z = 0.30 * ir;
  float2 q = abs(p);
  float x = min(q.x, q.y) / max(q.x, q.y), x2 = x * x;
  float a = ((-0.0074001 * x2 + 0.0253557) * x2 - 0.0521429) * x2 * x + x * 0.1591549;
  a = q.y > q.x ? 0.25 - a : a;
  a = p.x < 0 ? 0.5 - a : a;
  a = p.y < 0 ? 1 - a : a;
  float4 A = float4(a * 2 + z * W.z, a, a * 2 + 0.37, a + 0.61), Z = z * float4(0.52, 0.20, 0.27, 0.13) + D;
  A = frac(A) * 0.96875 + 0.015625; Z = frac(Z);
  float3 o = tex2D(Siatka, float2(A.x, Z.x)).rgb * (1.15 - 0.55 * saturate(r));
  o += tex2D(Smugi, float2(A.y, Z.y)).rgb + tex2D(Smugi, float2(A.z, Z.z)).rgb * 0.7 + tex2D(Smugi, float2(A.w, Z.w)).rgb;
  o *= saturate(r * 5 - 0.1);
  o += tex2D(Rdzen, p * 0.9 + 0.5).rgb;
  o += float3(0.006, 0.010, 0.055);
  return float4(saturate(o * S.w), 1);
}
