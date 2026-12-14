Shader "TXYDome/Volume III/Terrain blend"
{
    Properties
    {
        _Weights ("Full weights", 2D) = "black" {}
        _Pairs ("Pair ID and blend", 2D) = "black" {}
        _Grass ("Grass", 2D) = "white" {}
        _Rock ("Rock", 2D) = "white" {}
        _Mud ("Mud", 2D) = "white" {}
    }
    SubShader
    {
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ PAIR_ID BLEND_ERROR
            #include "UnityCG.cginc"
            sampler2D _Weights, _Pairs, _Grass, _Rock, _Mud;
            float4 _Pairs_TexelSize;
            float2 _WorldSize;
            struct Varyings { float4 pos : SV_POSITION; float2 xz : TEXCOORD0; float3 normal : TEXCOORD1; };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                // 所有块共用同一张控制图，过边时两侧的 UV、纹理导数和光照都来自同一坐标系。
                o.xz = mul(unity_ObjectToWorld, v.vertex).xz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }
            float3 fullWeights(float2 uv)
            {
                float2 w = tex2D(_Weights, uv).rg;
                return float3(w, 1-w.r-w.g);
            }
            float3 decode(float2 pixel)
            {
                float2 uv = (pixel + .5) * _Pairs_TexelSize.xy;
                float code = round(tex2Dlod(_Pairs, float4(uv,0,0)).r * 255);
                float pair = floor(code / 64);
                float t = (code - pair*64) / 63;
                if (pair == 0) return float3(1-t,t,0);
                if (pair == 1) return float3(1-t,0,t);
                return float3(0,1-t,t);
            }
            float3 pairWeights(float2 uv)
            {
                // 离散编号不可线性过滤。逐点解包为同一顺序的草、石、泥权重，再做双线性插值。
                float2 p = uv * _Pairs_TexelSize.zw - .5;
                float2 a = floor(p), f = frac(p);
                return lerp(lerp(decode(a), decode(a+float2(1,0)), f.x),
                            lerp(decode(a+float2(0,1)), decode(a+1), f.x), f.y);
            }
            float4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.xz / _WorldSize;
                #if defined(BLEND_ERROR)
                    float3 d = abs(fullWeights(uv) - pairWeights(uv));
                    float e = saturate(3 * max(d.x,max(d.y,d.z)));
                    return float4(lerp(float3(.047,.097,.126), float3(1,.55,.15),e),1);
                #elif defined(PAIR_ID)
                    float3 w = pairWeights(uv);
                #else
                    float3 w = fullWeights(uv);
                #endif
                #if !defined(BLEND_ERROR)
                    float3 albedo = w.x * tex2D(_Grass, i.xz/2).rgb +
                        w.y * tex2D(_Rock, i.xz/3.6).rgb + w.z * tex2D(_Mud, i.xz/2.7).rgb;
                    float sun = saturate(dot(normalize(i.normal), normalize(float3(-.6,.72,.35))));
                    return float4(albedo * (.42 + .8*sun),1);
                #endif
            }
            ENDCG
        }
    }
}
