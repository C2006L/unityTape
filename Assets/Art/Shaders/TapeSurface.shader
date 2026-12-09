Shader "Tape/TapeSurface"
{
    // 胶布表面：双面可见 + 贴图平铺 + _Color 透明度淡出 + 菲涅尔边缘 + 边缘半透 + 细微噪点 + 微弱高光
    Properties
    {
        _MainTex ("贴图", 2D) = "white" {}
        _Color ("颜色", Color) = (1,1,1,1)

        _FresnelColor ("边缘颜色", Color) = (1,0.95,0.86,1)
        _FresnelPower ("边缘指数", Range(1,8)) = 4
        _FresnelStrength ("边缘强度", Range(0,0.5)) = 0.14
        _EdgeFade ("边缘半透", Range(0,1)) = 0.22
        _EdgeWidth ("边缘宽度", Range(0.005,0.2)) = 0.06
        _NoiseStrength ("噪点起伏", Range(0,0.5)) = 0.10
        _NoiseScale ("噪点密度", Range(20,400)) = 120
        _SpecStrength ("高光强度", Range(0,0.5)) = 0.05
        _SpecPower ("高光锐度", Range(2,64)) = 9

        _EnvTopColor ("环境顶部颜色", Color) = (0.30,0.36,0.46,1)
        _EnvHorizonColor ("环境地平颜色", Color) = (0.62,0.58,0.52,1)
        _EnvReflStrength ("环境反射强度", Range(0,0.5)) = 0.05
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 100
        Cull Back
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;        // 平铺后的 UV（只用来看贴图）
                float2 rawUV : TEXCOORD1;     // 0..1 原始 UV（看边缘，不随平铺变化）
                float3 worldPos : TEXCOORD2;
                float3 worldNormal : TEXCOORD3;
                float3 localPos : TEXCOORD4;  // 物体空间位置：噪点用它，平铺倍率不会把噪点放大
                UNITY_FOG_COORDS(5)
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _FresnelColor;
            float _FresnelPower;
            float _FresnelStrength;
            float _EdgeFade;
            float _EdgeWidth;
            float _NoiseStrength;
            float _NoiseScale;
            float _SpecStrength;
            float _SpecPower;
            fixed4 _EnvTopColor;
            fixed4 _EnvHorizonColor;
            float _EnvReflStrength;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.rawUV = v.uv;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.localPos = v.vertex.xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            // 值噪声：平滑、频率由世界/物体尺度决定，不会在平铺时被拉成一条条
            float hash2 (float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float vnoise (float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash2(i);
                float b = hash2(i + float2(1, 0));
                float c = hash2(i + float2(0, 1));
                float d = hash2(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv) * _Color;
                float3 N = normalize(i.worldNormal);

                // 1) 细微噪点扰动：物体空间采样，幅度只有 ~1°，凑近才看得见
                float2 p1 = i.localPos.xy * _NoiseScale;
                float2 p2 = i.localPos.yz * (_NoiseScale * 1.3);
                float n1 = vnoise(p1) - 0.5;
                float n2 = vnoise(p2) - 0.5;
                N = normalize(N + float3(n1, n2, -n1 - n2) * _NoiseStrength);

                // 2) 方向光 + 环境光：环境光改用球谐探针（跟着天空盒/环境设置走），亮度永远 ≥ 环境光
                //    没有方向光时 _WorldSpaceLightPos0 可能是零向量，这里用长度下限避免 0/0 出 NaN
                float3 Lw = _WorldSpaceLightPos0.xyz;
                float3 L = Lw / max(length(Lw), 1e-5);
                float ndl = saturate(dot(N, L));
                float3 ambient = ShadeSH9(float4(N, 1.0));
                float3 lit = ambient + _LightColor0.rgb * (0.4 + 0.6 * ndl);

                // 3) 微弱宽高光：低强度 Blinn-Phong，塑料/醋酸纤维的湿润感
                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 H = normalize(L + V);
                float spec = pow(saturate(dot(N, H)), _SpecPower) * _SpecStrength;

                float3 col = tex.rgb * lit + _LightColor0.rgb * spec;

                // 4) 菲涅尔：视线越掠射越亮，最多加基色的 14%
                float rim = pow(1.0 - saturate(dot(N, V)), _FresnelPower);
                col += tex.rgb * _FresnelColor.rgb * (rim * _FresnelStrength);

                // 4b) 环境反射：用与渐变天空盒同色系的解析近似，让胶带“有东西可反”，
                //     权重很宽很淡（最多 5%），不会变成镜面
                float3 R = reflect(-V, N);
                float3 envCol = lerp(_EnvHorizonColor.rgb, _EnvTopColor.rgb, pow(saturate(R.y), 0.7));
                col += envCol * (_EnvReflStrength * (0.35 + 0.65 * pow(1.0 - saturate(dot(N, V)), 3.0)));

                UNITY_APPLY_FOG(i.fogCoord, col);

                // 5) 边缘略透：靠原始 UV 判断离边多远；与 _Color.a / 贴图 alpha 相乘，
                //    所以撕下动画的整体淡出仍然有效（淡到 0 时这里也归零）
                float ex = abs(i.rawUV.x - 0.5);
                float ey = abs(i.rawUV.y - 0.5);
                float edge = max(smoothstep(0.5 - _EdgeWidth, 0.5, ex),
                                 smoothstep(0.5 - _EdgeWidth * 0.5, 0.5, ey));
                float alpha = tex.a * (1.0 - _EdgeFade * edge);
                return fixed4(col, alpha);
            }
            ENDCG
        }

        // 额外光源（补光 / 轮廓光）逐盏叠加：加色混合，只加“这一盏灯”的漫反射与高光
        Pass
        {
            Tags { "LightMode"="ForwardAdd" }
            Blend One One
            ZWrite Off
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_fwdadd
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _SpecStrength;
            float _SpecPower;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv) * _Color;
                float3 N = normalize(i.worldNormal);
                float3 Lw = _WorldSpaceLightPos0.xyz;
                float3 L = Lw / max(length(Lw), 1e-5);
                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 H = normalize(L + V);
                float ndl = saturate(dot(N, L));
                float spec = pow(saturate(dot(N, H)), _SpecPower) * _SpecStrength;
                float3 col = tex.rgb * _LightColor0.rgb * ndl + _LightColor0.rgb * spec;
                col *= tex.a;   // 跟着整体淡出走：撕下淡出时这一遍加光也一起消失，不会留“鬼影”
                UNITY_APPLY_FOG_COLOR(i.fogCoord, col, fixed4(0, 0, 0, 0));
                return fixed4(col, 0);   // 加色通道不叠 alpha，避免影响整体淡出
            }
            ENDCG
        }
    }

    Fallback "Unlit/Transparent"
}
