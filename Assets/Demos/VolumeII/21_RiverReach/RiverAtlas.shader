Shader "TXYDome/II21/River Atlas"
{
    Properties
    {
        _Water ("Water", Float) = 0
        _Grid ("Triangle overlay", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _Water, _Grid;
            struct Input { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; float2 row : TEXCOORD1; };
            struct Output { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 norm : TEXCOORD1; float4 tint : COLOR; float3 uvRow : TEXCOORD2; };
            Output vert(Input v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex); o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
                o.norm = UnityObjectToWorldNormal(v.normal); o.tint = v.color; o.uvRow = float3(v.uv,v.row.x);
                return o;
            }
            float ink(float distance, float halfWidth)
            {
                return 1-smoothstep(halfWidth,halfWidth+max(.001,fwidth(distance)),distance);
            }
            fixed4 frag(Output i) : SV_Target
            {
                if (_Water > .5)
                {
                    float u = i.uvRow.x, v = i.uvRow.y, t = _Time.y*.37;
                    float shore = min(u,1-u);
                    float3 col = lerp(float3(.31,.78,.72),float3(.055,.43,.52),smoothstep(0,.34,shore));
                    float ripple = sin(6.283*(2*v-t*2+.15*sin(19*u+v)))*sin(6.283*(4*u+.2*v));
                    col += .024*ripple;
                    // 恒定相位随时间向 +V 前进；V 来自累计米数，与每段采样数量无关。
                    float wing = abs(u-.5);
                    float chevron = abs(frac(v-t+.5+wing*1.3)-.5);
                    col = lerp(col,float3(.79,.97,.88),ink(chevron,.034)*(1-smoothstep(.12,.17,wing))*.9);
                    col = lerp(col,float3(.88,.94,.77),ink(shore,.018));
                    if (_Grid > .5)
                    {
                        float f = frac(i.uvRow.z);
                        float grid = min(min(f,1-f),abs(f-u));
                        col = lerp(col,float3(.99,.79,.31),ink(grid,.012)*.86);
                    }
                    return float4(col,1);
                }
                float light = dot(normalize(i.norm),normalize(float3(-.52,1,-.34)));
                float3 col = i.tint.rgb*(.62+.50*light);
                // 测绘式等高线：间距为世界高度而非屏幕距离，保留山坡的起伏线索。
                float h = i.world.y*.8;
                float contour = abs(frac(h+.5)-.5);
                col *= 1-.17*ink(contour,.015);
                return float4(col,1);
            }
            ENDCG
        }
    }
}
