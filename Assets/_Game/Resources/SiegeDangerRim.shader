Shader "PokerDungeon/UI/SiegeDangerRim"
{
    Properties
    {
        [PerRendererData] _MainTex ("Ally strip", 2D) = "white" {}
        _Pulse ("Pulse", Range(0,1)) = 0.5
        _Edge ("Edge", Color) = (1,0.29,0.19,1)
        _Glow ("Glow", Color) = (0.94,0.05,0.17,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            half _Pulse;
            half4 _Edge, _Glow;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings vert(float4 position : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings v;
                v.position = UnityObjectToClipPos(position);
                v.uv = uv;
                v.color = color;
                return v;
            }

            // Each pose occupies one square of a horizontal strip. Never borrow
            // opaque pixels from a neighbouring pose, even at the bottom corners.
            half neighbours(float2 uv, float2 cell, float radius)
            {
                float2 stepUV = _MainTex_TexelSize.xy * radius;
                float border = _MainTex_TexelSize.y * radius;
                half left = tex2D(_MainTex,uv-float2(stepUV.x,0)).a * step(border,cell.x);
                half right = tex2D(_MainTex,uv+float2(stepUV.x,0)).a * step(border,1-cell.x);
                half down = tex2D(_MainTex,uv-float2(0,stepUV.y)).a * step(border,cell.y);
                half up = tex2D(_MainTex,uv+float2(0,stepUV.y)).a * step(border,1-cell.y);
                return max(max(left,right),max(down,up));
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 body = tex2D(_MainTex,i.uv);
                float2 cell = float2(frac(i.uv.x * _MainTex_TexelSize.z * _MainTex_TexelSize.y), i.uv.y);
                half inner = neighbours(i.uv,cell,1);
                half outer = neighbours(i.uv,cell,2);
                half rim = max(inner,outer * lerp(0.42h,0.87h,_Pulse));
                half3 red = lerp(_Glow.rgb,_Edge.rgb,inner * _Pulse);
                half alpha = (1-body.a) * rim * lerp(0.68h,1.0h,_Pulse);
                half total = body.a + alpha;
                return half4((body.rgb * body.a + red * alpha) / max(total,0.001h),total) * i.color;
            }
            ENDCG
        }
    }
}
