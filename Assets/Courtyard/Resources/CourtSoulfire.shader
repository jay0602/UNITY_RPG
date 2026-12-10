Shader "Courtyard/Soulfire" {
SubShader {
    Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
    Cull Off ZWrite Off Blend One OneMinusSrcAlpha
    Pass {
        CGPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #include "UnityCG.cginc"
        struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
        struct Output { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
        Output vert(Input v) {
            Output o; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv*2-1; o.color=v.color; return o;
        }
        half4 frag(Output i):SV_Target {
            half r=dot(i.uv,i.uv);
            half edge=saturate(1-r);
            half alpha=edge*edge*i.color.a;
            half hot=pow(edge,7);
            return half4((i.color.rgb*(1+hot*.45)+half3(.28,.13,.30)*hot)*alpha,alpha);
        }
        ENDCG
    }
}
}
