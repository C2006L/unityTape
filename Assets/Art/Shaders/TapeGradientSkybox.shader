Shader "Tape/GradientSkybox"
{
    // 程序化渐变天空盒：顶部冷灰蓝 → 地平暖白 → 底部深灰，另加一点暖色“太阳光晕”。
    // 纯解析计算，不依赖任何贴图/额外包，Built-in 管线直接可用。
    Properties
    {
        _TopColor ("顶部颜色（冷）", Color) = (0.30, 0.36, 0.46, 1)
        _HorizonColor ("地平颜色（暖）", Color) = (0.62, 0.58, 0.52, 1)
        _GroundColor ("底部颜色", Color) = (0.14, 0.13, 0.12, 1)
        _SunColor ("光晕颜色", Color) = (1, 0.9, 0.72, 1)
        _SunDir ("光晕方向（指向太阳）", Vector) = (-0.5, 0.7, 0.5, 0)
        _Glow ("光晕强度", Range(0, 1)) = 0.12
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            fixed4 _TopColor;
            fixed4 _HorizonColor;
            fixed4 _GroundColor;
            fixed4 _SunColor;
            float4 _SunDir;
            float _Glow;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = d.y;

                float3 col = up >= 0.0
                    ? lerp(_HorizonColor.rgb, _TopColor.rgb, pow(saturate(up), 0.6))
                    : lerp(_HorizonColor.rgb, _GroundColor.rgb, pow(saturate(-up), 0.7));

                // 暖色光晕：只在太阳方向附近一层很宽很淡的亮斑（强度默认 0.12）
                float3 sunDir = normalize(_SunDir.xyz + float3(1e-4, 1e-4, 1e-4));
                col += _SunColor.rgb * (pow(saturate(dot(d, sunDir)), 6.0) * _Glow);

                return fixed4(col, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
