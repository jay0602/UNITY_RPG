Shader "Courtyard/DrunkenBlur"
{
    Properties { _MainTex ("Scene", 2D)="white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Strength;
            half4 frag(v2f_img i):SV_Target
            {
                float2 uv=i.uv;
                float2 p=uv-.5;
                float aspect=abs(_MainTex_TexelSize.y/_MainTex_TexelSize.x);
                p.x*=aspect;
                float radius=length(p);
                float edge=smoothstep(.025,.62,radius);
                float t=_Time.y;
                // Rotate successive rings out of phase so walls seem to bend around the reticle.
                float angle=_Strength*edge*(.095*sin(t*1.35)+.075*sin(8*radius-t*1.8));
                float sn,cs;
                sincos(angle,sn,cs);
                float2 warped=float2(cs*p.x-sn*p.y,sn*p.x+cs*p.y);
                warped+=_Strength*edge*.035*float2(sin(9*p.y+t*1.6),cos(7*p.x-t*1.25));
                warped*=1+_Strength*edge*.045*sin(10*radius-t*2);
                warped/=1+.12*_Strength;
                warped.x/=aspect;
                float2 coord=saturate(.5+warped);
                float2 ghost=(_Strength*edge*.009)*float2(cos(t)/aspect,sin(t*.8));
                half4 color=tex2D(_MainTex,coord)*.68;
                color+=tex2D(_MainTex,saturate(coord+ghost))*.20;
                color+=tex2D(_MainTex,saturate(coord-ghost))*.12;
                return color;
            }
            ENDCG
        }
    }
}
