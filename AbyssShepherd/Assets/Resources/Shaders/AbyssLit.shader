Shader "Abyss/Lit"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Glow ("Emission", Range(0,4)) = 0
        _Smooth ("Smoothness", Range(0,1)) = 0.35
        _Wobble ("Fish wobble", Float) = 0
        _Sway ("Kelp sway", Float) = 0
        _Flap ("Manta flap", Float) = 0
        _Caustic ("Caustics", Float) = 0
        _Rim ("Rim", Float) = 0
        _Spots ("Bio spots", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard vertex:vert addshadow nolightmap
        #pragma multi_compile_instancing
        #pragma instancing_options assumeuniformscaling
        #pragma target 3.5
        fixed4 _Color; half _Glow, _Smooth, _Caustic, _Rim, _Spots; float _Wobble, _Sway, _Flap;
        struct Input { float3 worldPos; float3 viewDir; float4 vcol; float3 opos; };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.opos = v.vertex.xyz;
            o.vcol = v.color;
            float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
            if (_Wobble > 0)
            {
                float tail = saturate(0.45 - v.vertex.z);
                v.vertex.x += sin(_Time.y * 11 + v.vertex.z * 5 + dot(origin, float3(0.7, 0.9, 0.5))) * tail * tail * _Wobble;
            }
            if (_Sway > 0)
            {
                float k = v.color.a * v.color.a;
                float ph = _Time.y * 1.3 + origin.x * 0.2 + origin.z * 0.17 + v.vertex.y * 0.35;
                v.vertex.x += sin(ph) * k * _Sway; v.vertex.z += cos(ph * 0.83) * k * _Sway * 0.7;
            }
            if (_Flap > 0)
            {
                float ax = abs(v.vertex.x);
                v.vertex.y += sin(_Time.y * 3.2 - ax * 1.1) * ax * ax * 0.11 * _Flap;
            }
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
            fixed4 c = _Color; c.rgb *= i.vcol.rgb;
            o.Albedo = c.rgb;
            o.Smoothness = _Smooth; o.Metallic = 0;
            half rim = pow(1 - saturate(abs(dot(normalize(i.viewDir), o.Normal))), 3);
            half3 e = c.rgb * _Glow;
            e += c.rgb * rim * _Rim;
            if (_Spots > 0) e += c.rgb * _Spots * step(0.86, sin(i.opos.z * 26) * 0.5 + 0.5) * step(abs(i.opos.y), 0.022);
            if (_Caustic > 0) e += half3(0.25, 0.75, 0.8) * caustic(i.worldPos.xz, _Time.y * 0.7) * _Caustic * saturate(o.Normal.y + 0.4);
            o.Emission = e;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
