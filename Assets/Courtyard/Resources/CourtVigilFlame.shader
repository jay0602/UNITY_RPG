Shader "Courtyard/VigilFlame"
{
    Properties { _Color ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; fixed4 color:COLOR; };
            Output vert(Input v)
            {
                Output o; o.pos=UnityObjectToClipPos(v.vertex); o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.uv=v.uv; o.color=v.color; return o;
            }
            half4 frag(Output i):SV_Target
            {
                float t=_Time.y;
                float p=dot(i.world,float3(1.7,2.1,1.2));
                float ripple=sin(p*3-t*5)*.11+sin(p*6+t*3)*.055;
                float edge=abs(i.uv.y*2-1);
                float veil=saturate((1-edge+ripple)*3);
                float core=pow(saturate(1-edge),4);
                float sparks=pow(saturate(sin(p*8-t*9)),12);
                return half4(lerp(half3(.21,.91,.62),half3(1,1,.95),core+sparks*.24)*i.color.rgb,veil*(.54+core*.41)*i.color.a);
            }
            ENDCG
        }
    }
}
