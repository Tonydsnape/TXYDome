Shader "TXYDome/Graphics Exhibit"
{
    Properties
    {
        _Color ("Base", Color) = (1,1,1,1)
        _HighColor ("Summit", Color) = (1,1,1,1)
        _Relief ("Height tint per metre", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color, _HighColor;
            float _Relief;
            struct Varyings { float4 position : SV_POSITION; float3 normal : TEXCOORD0; float height : TEXCOORD1; };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.height = v.vertex.y;
                return o;
            }
            fixed4 frag(Varyings i) : SV_Target
            {
                float light = saturate(dot(normalize(i.normal), normalize(float3(-0.45,0.8,-0.65))));
                return fixed4(lerp(_Color.rgb, _HighColor.rgb, saturate(i.height*_Relief))*(0.47+0.53*light), 1);
            }
            ENDCG
        }
    }
}
