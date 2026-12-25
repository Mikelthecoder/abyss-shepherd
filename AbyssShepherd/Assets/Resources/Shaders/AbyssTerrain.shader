Shader "Abyss/Terrain"
{
    // Неподвижные поверхности: песок (проекция сверху), скалы и кораллы (трипланарная проекция).
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _Tile ("Tiles per metre", Float) = 0.1
        _Bump ("Bump", Range(0,2)) = 1
        _Glow ("Emission", Range(0,4)) = 0
        _Smooth ("Smoothness", Range(0,1)) = 0.2
        _Caustic ("Caustics", Float) = 0
        _Rim ("Rim", Float) = 0
        [Toggle(TRIPLANAR)] _Tri ("Triplanar", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard vertex:vert addshadow nolightmap
        #pragma shader_feature_local TRIPLANAR
        #pragma target 3.5
        fixed4 _Color; sampler2D _MainTex, _BumpMap; half _Glow, _Smooth, _Caustic, _Rim, _Bump; float _Tile;
        struct Input { float3 worldPos; float3 viewDir; float4 vcol; float3 wn; };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.vcol = v.color; o.wn = UnityObjectToWorldNormal(v.normal);
            v.tangent = float4(cross(v.normal, float3(0, 0, 1)) + float3(1e-4, 0, 0), -1); v.tangent.xyz = normalize(v.tangent.xyz);
        }

        float caustic(float2 p, float t)
        {
            float2 q = p * 0.22; float c = 0;
            q += float2(sin(q.y * 1.7 + t), cos(q.x * 1.9 - t * 0.8)) * 0.7;
            c = sin(q.x * 3 + t) * sin(q.y * 3.3 - t * 1.1) + sin((q.x + q.y) * 2.3 - t * 0.7);
            return pow(saturate(1 - abs(c)), 5);
        }

        void surf (Input i, inout SurfaceOutputStandard o)
        {
            float3 p = i.worldPos * _Tile; fixed3 t; half3 n;
        #ifdef TRIPLANAR
            float3 w = pow(abs(i.wn), 4); w /= w.x + w.y + w.z + 1e-4;
            t = tex2D(_MainTex, p.zy).rgb * w.x + tex2D(_MainTex, p.xz).rgb * w.y + tex2D(_MainTex, p.xy).rgb * w.z;
            n = UnpackNormal(tex2D(_BumpMap, p.zy)) * w.x + UnpackNormal(tex2D(_BumpMap, p.xz)) * w.y + UnpackNormal(tex2D(_BumpMap, p.xy)) * w.z;
        #else
            t = tex2D(_MainTex, p.xz).rgb; n = UnpackNormal(tex2D(_BumpMap, p.xz));
        #endif
            n.xy *= _Bump; o.Normal = normalize(half3(n.xy, max(n.z, 0.2)));
            fixed3 c = _Color.rgb * i.vcol.rgb * t * 1.25;
            o.Albedo = c; o.Smoothness = _Smooth; o.Metallic = 0;
            half rim = pow(1 - saturate(abs(dot(normalize(i.viewDir), o.Normal))), 3);
            half3 e = c * _Glow + c * rim * _Rim;
            if (_Caustic > 0) e += half3(0.25, 0.75, 0.8) * t * caustic(i.worldPos.xz, _Time.y * 0.7) * _Caustic * saturate(i.wn.y + 0.4);
            o.Emission = e;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
