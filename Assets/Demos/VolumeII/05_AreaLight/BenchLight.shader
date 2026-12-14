Shader "TXYDome/II05/Finite emitter"
{
    Properties
    {
        _Pigment ("Linear diffuse reflectance", Vector) = (.18,.18,.18,0)
        _Finish ("Blinn exponent, specular weight, indicator", Vector) = (32,.3,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local __ RECT_SOURCE
            #include "UnityCG.cginc"

            float3 _Emitter, _AxisU, _AxisV, _EmitNormal;
            float4 _Pigment, _Finish;
            struct Varyings { float4 clip : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.clip = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            float3 sampleLight(float3 delta, float3 n, float3 v)
            {
                float invR2 = rcp(max(dot(delta,delta),1e-5));
                float3 l = delta * sqrt(invR2);
                // 两个余弦分别属于发光面和受光面。点基线保留前者，等同于把所有面元折叠到灯心。
                float transport = saturate(dot(_EmitNormal,-l)) * saturate(dot(n,l)) * invR2;
                float3 brdf = _Pigment.rgb / UNITY_PI;
                if (_Finish.y > 0)
                {
                    float3 h = normalize(v + l);
                    brdf += (_Finish.x + 8) / (8 * UNITY_PI) * _Finish.y * pow(saturate(dot(n,h)),_Finish.x);
                }
                return transport * brdf;
            }

            float4 frag(Varyings i) : SV_Target
            {
                if (_Finish.z > .5) return float4(.99,.88,.68,1); // 灯具的可见标记，不参加光照计算。
                float3 n = normalize(i.normal);
                float3 v = normalize(UNITY_MATRIX_V[2].xyz); // 固定正交机位下所有观察射线平行。
                float3 center = _Emitter - i.world;
                float3 direct = 0;
                #if defined(RECT_SOURCE)
                    // 辐亮度随面积反比变化，所以 Le * 单元面积 = 固定常数 / 100。
                    [loop] for (int y=0; y<5; ++y)
                        [loop] for (int x=0; x<20; ++x)
                        {
                            float3 d = center + ((x+.5)/20-.5)*_AxisU + ((y+.5)/5-.5)*_AxisV;
                            direct += sampleLight(d,n,v);
                        }
                    direct *= 1.0/100;
                #else
                    direct = sampleLight(center,n,v);
                #endif
                float3 radiance = _Pigment.rgb*.038 + 23*float3(1,.91,.78)*direct;
                float3 mapped = radiance / (1 + radiance); // 固定曝光和色调映射，模式之间绝不自动补光。
                #if defined(UNITY_COLORSPACE_GAMMA)
                    mapped = LinearToGammaSpace(mapped);
                #endif
                return float4(mapped,1);
            }
            ENDCG
        }
    }
}
