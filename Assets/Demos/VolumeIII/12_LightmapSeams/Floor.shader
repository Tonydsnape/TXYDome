Shader "TXYDome/Volume III/Lightmap seam floor"
{
    Properties { _MainTex ("Linear irradiance atlas", 2D) = "white" {} }
    SubShader
    {
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Input { float4 vertex : POSITION; float2 uv2 : TEXCOORD1; };
            struct Varyings { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; float2 floorXZ : TEXCOORD1; };
            Varyings vert(Input v)
            {
                Varyings o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv2; o.floorXZ = v.vertex.xz;
                return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                // 两个视图共享同一灰色地材，仅更换由真实 UV2 采样的光照图。
                float2 cell = abs(frac(i.floorXZ * float2(1.1, 1.65) + float2(.32, .13)) - .5);
                float grout = smoothstep(.482, .498, max(cell.x, cell.y));
                float3 lit = tex2D(_MainTex, i.uv).rgb * (1.0 - .10*grout);
                #ifdef UNITY_COLORSPACE_GAMMA
                    lit = LinearToGammaSpace(lit);
                #endif
                return float4(lit, 1);
            }
            ENDCG
        }
    }
}
