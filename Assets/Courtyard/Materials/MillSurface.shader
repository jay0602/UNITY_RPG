Shader "Courtyard/Mill Surface" {
Properties { _Tint ("Tint", Color) = (1,1,1,1) _MainTex ("Surface", 2D) = "white" {} _Scale ("Cycles per metre",Float)=0.25 _Flow ("Flow speed",Float)=0 }
SubShader { Tags {"RenderType"="Opaque"} LOD 200
CGPROGRAM
#pragma surface surf Standard fullforwardshadows
#pragma target 3.0
sampler2D _MainTex;
fixed4 _Tint;
float _Scale, _Flow;
struct Input { float3 worldPos; float3 worldNormal; };
void surf(Input IN, inout SurfaceOutputStandard o) {
 float3 p=IN.worldPos*_Scale;
 float3 w=pow(abs(IN.worldNormal),4); w/=max(dot(w,float3(1,1,1)),0.001);
 float2 drift=float2(0,_Time.y*_Flow);
 o.Albedo=tex2D(_MainTex,p.zy).rgb*w.x+tex2D(_MainTex,(_Flow>0 ? p.zx : p.xz)+drift).rgb*w.y+tex2D(_MainTex,p.xy).rgb*w.z;
 o.Albedo *= _Tint.rgb;
 o.Smoothness=_Flow>0 ? 0.72 : 0.14;
}
ENDCG
} FallBack "Diffuse"
}